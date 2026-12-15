using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PromptSpark.Domain.Data;
using WebSpark.Portal.Areas.PromptSpark.Controllers;

namespace PromptSparkResponseController.Tests;

internal static class Program
{
    private static int _checks;

    private static async Task<int> Main()
    {
        VerifyControllerAuthorization();
        VerifyPostAndAntiforgeryMetadata();
        VerifyBindWhitelist();
        await VerifyValidCreateCallsServiceOnce();
        await VerifyInvalidIdsDoNotPersist();
        await VerifyInvalidEnumDoesNotPersist();
        await VerifyRealPersistence();

        Console.WriteLine($"PASS: {_checks} response controller and SQLite persistence checks.");
        return 0;
    }

    private static void VerifyControllerAuthorization()
    {
        Check(typeof(ResponsesController).GetCustomAttribute<AuthorizeAttribute>() is not null,
            "ResponsesController retains its authorization attribute.");
    }

    private static void VerifyPostAndAntiforgeryMetadata()
    {
        var method = CreatePostMethod();
        Check(method.GetCustomAttribute<HttpPostAttribute>() is not null,
            "Create is an HTTP POST action.");
        Check(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "Create retains antiforgery validation.");
    }

    private static void VerifyBindWhitelist()
    {
        var parameter = CreatePostMethod().GetParameters().Single();
        var bind = parameter.GetCustomAttribute<BindAttribute>();
        Check(bind is not null, "Create retains an explicit model-binding whitelist.");
        var names = (bind!.Include ?? [])
            .ToHashSet(StringComparer.Ordinal);
        Check(names.SetEquals(["DefinitionId", "UserPromptId", "SystemResponse", "OutputType"]),
            "Create binds only DefinitionId, UserPromptId, SystemResponse, and OutputType.");
    }

    private static async Task VerifyValidCreateCallsServiceOnce()
    {
        var service = new RecordingResponseService();
        var controller = new ResponsesController(service);
        var dto = ValidDto();
        var result = await controller.Create(dto);

        Check(service.Added.Count == 1, "A valid Create calls AddResponseAsync exactly once.");
        Check(ReferenceEquals(service.Added.Single(), dto), "The real DTO instance reaches the service.");
        Check(dto.DefinitionId == 21 && dto.UserPromptId == 34 &&
              dto.SystemResponse == "Validated response payload." && dto.OutputType == OutputType.HTML,
            "The whitelisted real DTO fields are preserved through Create.");
        Check(result is RedirectToActionResult { ActionName: "Index" },
            "A valid Create redirects to Index after persistence.");
    }

    private static async Task VerifyInvalidIdsDoNotPersist()
    {
        foreach (var invalidId in new[] { 0, -1 })
        {
            var invalidDefinition = ValidDto();
            invalidDefinition.DefinitionId = invalidId;
            await AssertRejected(invalidDefinition, $"DefinitionId={invalidId}");

            var invalidPrompt = ValidDto();
            invalidPrompt.UserPromptId = invalidId;
            await AssertRejected(invalidPrompt, $"UserPromptId={invalidId}");
        }
    }

    private static async Task VerifyInvalidEnumDoesNotPersist()
    {
        var invalidOutput = ValidDto();
        invalidOutput.OutputType = (OutputType)999;
        await AssertRejected(invalidOutput, "undefined OutputType");
    }

    private static async Task AssertRejected(DefinitionResponseDto dto, string scenario)
    {
        var service = new RecordingResponseService();
        var controller = new ResponsesController(service);
        var result = await controller.Create(dto);

        Check(service.Added.Count == 0, $"Invalid {scenario} never calls AddResponseAsync.");
        Check(result is ViewResult { Model: DefinitionResponseDto },
            $"Invalid {scenario} returns the populated form view.");
    }

    private static MethodInfo CreatePostMethod() =>
        typeof(ResponsesController).GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Single(method => method.Name == nameof(ResponsesController.Create) &&
                              method.GetParameters().Length == 1 &&
                              method.GetParameters()[0].ParameterType == typeof(DefinitionResponseDto));

    private static DefinitionResponseDto ValidDto() => new()
    {
        DefinitionId = 21,
        UserPromptId = 34,
        SystemResponse = "Validated response payload.",
        OutputType = OutputType.HTML
    };

    private static void Check(bool condition, string description)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"FAIL: {description}");
        }

        _checks++;
    }

    private static async Task VerifyRealPersistence()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<GPTDbContext>().UseSqlite(connection).Options;
        await using var context = new GPTDbContext(options);
        await context.Database.EnsureCreatedAsync();
        var definition = new GPTDefinition { DefinitionId = 21, GPTName = "Fixture", Model = "fixture-model" };
        var collisionPrompt = new GPTUserPrompt { Id = 34, UserPrompt = "Unrelated prompt" };
        var linkedPrompt = new GPTUserPrompt { Id = 35, UserPrompt = "Linked prompt" };
        context.AddRange(definition, collisionPrompt, linkedPrompt);
        context.DefinitionResponses.AddRange(
            new GPTDefinitionResponse(definition, linkedPrompt) { Id = 34, SystemResponse = "Target" },
            new GPTDefinitionResponse(definition, linkedPrompt) { Id = 40, SystemResponse = "Sibling" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var service = new ResponseService(context);
        var dto = ValidDto();
        var controller = new ResponsesController(service);
        Check(await controller.Create(dto) is RedirectToActionResult { ActionName: "Index" },
            "Real EF-backed Create redirects after saving.");
        context.ChangeTracker.Clear();
        var created = await context.DefinitionResponses.SingleAsync(r => r.SystemResponse == dto.SystemResponse);
        Check(created.DefinitionId == 21 && created.ResponseId == 34, "Creation maps both real foreign keys.");
        Check(created.Model == "fixture-model" && created.GPTName == "Fixture" &&
              created.UserPrompt == "Unrelated prompt" && created.OutputType == OutputType.HTML,
            "Creation preserves definition/prompt metadata and selected output format.");
        Check(await context.Definitions.CountAsync() == 1 && await context.Chats.CountAsync() == 2,
            "Creation does not insert placeholder definitions or prompts.");

        foreach (var field in new[] { nameof(dto.DefinitionId), nameof(dto.UserPromptId) })
        {
            var invalid = ValidDto();
            if (field == nameof(dto.DefinitionId)) invalid.DefinitionId = 999;
            else invalid.UserPromptId = 999;
            var invalidController = new ResponsesController(service);
            Check(await invalidController.Create(invalid) is ViewResult, "Missing reference redisplays the form.");
            Check(invalidController.ModelState[field]?.Errors.Count > 0, "Missing reference has a field error.");
        }
        Check(await context.DefinitionResponses.CountAsync() == 3, "Invalid references never persist a response.");

        var target = await service.GetResponseByIdAsync(34);
        Check(target is { ResponseId: 34, UserPromptId: 35 }, "Response ID and prompt ID stay distinct.");
        Check(service.ResponseExists(40) && !service.ResponseExists(35), "Existence checks use response IDs.");
        await service.UpdateResponseAsync(new DefinitionResponseDto
        {
            ResponseId = 40, SystemResponse = "Edited sibling", OutputType = OutputType.HTML,
            DefinitionId = 999, UserPromptId = 999, Model = "tampered"
        });
        context.ChangeTracker.Clear();
        var edited = await context.DefinitionResponses.SingleAsync(r => r.Id == 40);
        Check(edited.SystemResponse == "Edited sibling" && edited.OutputType == OutputType.HTML,
            "Real EF-backed edit saves editable response fields.");
        Check(edited.DefinitionId == 21 && edited.ResponseId == 35 && edited.Model == "fixture-model",
            "Edit preserves keys and generation metadata despite DTO tampering.");
        var editController = new ResponsesController(service);
        Check(await editController.Edit(40, new DefinitionResponseDto { ResponseId = 41 }) is NotFoundResult,
            "Mismatched edit route and form IDs are rejected.");
        var invalidEdit = new ResponsesController(service);
        Check(await invalidEdit.Edit(40, new DefinitionResponseDto
        {
            ResponseId = 40, OutputType = (OutputType)999
        }) is ViewResult, "Invalid edit output format redisplays the form.");

        var deleteController = new ResponsesController(service);
        Check(await deleteController.DeleteConfirmed(34) is RedirectToActionResult,
            "Deleting the selected response completes.");
        context.ChangeTracker.Clear();
        Check(!await context.DefinitionResponses.AnyAsync(r => r.Id == 34), "Only the selected response is removed.");
        Check(await context.Chats.CountAsync() == 2 && await context.Chats.AnyAsync(p => p.Id == 34),
            "The colliding user prompt and linked prompt both survive deletion.");
        Check(await context.DefinitionResponses.AnyAsync(r => r.Id == 40) &&
              await context.DefinitionResponses.AnyAsync(r => r.Id == created.Id),
            "Sibling and unrelated responses survive deletion.");
        Check(await service.GetResponseByIdAsync(999) is null, "Missing response lookup returns null.");
        Check(await deleteController.DeleteConfirmed(999) is NotFoundResult, "Missing delete returns 404.");
        Check(await deleteController.Delete(999) is NotFoundResult &&
              await deleteController.Details(999) is NotFoundResult &&
              await deleteController.Edit(999) is NotFoundResult, "Missing GET routes return 404.");
        try
        {
            await service.UpdateResponseAsync(new DefinitionResponseDto { ResponseId = 999 });
            Check(false, "Missing edit must report concurrency failure.");
        }
        catch (DbUpdateConcurrencyException)
        {
            Check(true, "Missing edit reports concurrency failure.");
        }
    }

    private sealed class RecordingResponseService : IResponseService
    {
        public List<DefinitionResponseDto> Added { get; } = [];

        public Task AddResponseAsync(DefinitionResponseDto gPTResponse)
        {
            Added.Add(gPTResponse);
            return Task.CompletedTask;
        }

        public Task<List<DefinitionResponseDto>> GetAllResponsesAsync() =>
            Task.FromResult(new List<DefinitionResponseDto>());

        public Task<DefinitionResponseDto?> GetResponseByIdAsync(int? id) =>
            Task.FromResult<DefinitionResponseDto?>(new DefinitionResponseDto());

        public Task UpdateResponseAsync(DefinitionResponseDto gPTResponse) => Task.CompletedTask;
        public Task DeleteResponseAsync(int id) => Task.CompletedTask;
        public bool ResponseExists(int id) => false;
    }
}
