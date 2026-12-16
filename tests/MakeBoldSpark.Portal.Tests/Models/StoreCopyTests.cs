using MakeBoldSpark.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PromptSpark.Domain.Data;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.Portal.Areas.RecipeSpark.Data.Entities;
using WebSpark.UserIdentity.Data;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public sealed class StoreCopyTests
{
    [TestMethod]
    public async Task PreparedCopy_PreservesAccountRolePromptAndSessionOwnership()
    {
        var directory = Path.Combine(Path.GetTempPath(), "webspark-copy-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(directory, "source"); var target = Path.Combine(directory, "copy");
        DbContextOptions<T> Options<T>(string root, string file) where T : DbContext =>
            new DbContextOptionsBuilder<T>().UseSqlite($"Data Source={Path.Combine(root, file)}").Options;
        try
        {
            await WebSparkDataPreparation.PrepareAsync(source);
            using (var identity = new WebSparkUserContext(Options<WebSparkUserContext>(source, "identity.db")))
            {
                identity.Users.Add(new WebSparkUser { Id = "retained-user", UserName = "owner@example.test", Email = "owner@example.test", SecurityStamp = "retained-stamp" });
                identity.Roles.Add(new IdentityRole { Id = "retained-role", Name = "Admin", NormalizedName = "ADMIN" });
                identity.UserRoles.Add(new IdentityUserRole<string> { UserId = "retained-user", RoleId = "retained-role" });
                await identity.SaveChangesAsync();
            }
            using (var prompts = new GPTDbContext(Options<GPTDbContext>(source, "prompts.db")))
            {
                prompts.Add(new GPTDefinition { DefinitionId = 61, GPTName = "Retained definition", Prompt = "Synthetic prompt" });
                await prompts.SaveChangesAsync();
            }
            using (var sessions = new RecipeChatContext(Options<RecipeChatContext>(source, "recipe-chat.db")))
            {
                sessions.ChatSessions.Add(new ChatSessionEntity { SessionId = "synthetic-session", SessionToken = "synthetic-owner-token", RecipeId = 31,
                    RecipeName = "Synthetic recipe", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddHours(1) });
                await sessions.SaveChangesAsync();
            }
            SqliteConnection.ClearAllPools(); Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(source, "*.db")) File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            (await WebSparkDataPreparation.PrepareAsync(target)).Should().OnlyContain(store => store.Existing);
            using var copiedIdentity = new WebSparkUserContext(Options<WebSparkUserContext>(target, "identity.db"));
            (await copiedIdentity.Users.SingleAsync()).SecurityStamp.Should().Be("retained-stamp");
            (await copiedIdentity.UserRoles.SingleAsync()).RoleId.Should().Be("retained-role");
            using var copiedPrompts = new GPTDbContext(Options<GPTDbContext>(target, "prompts.db"));
            (await copiedPrompts.Set<GPTDefinition>().SingleAsync()).DefinitionId.Should().Be(61);
            using var copiedSessions = new RecipeChatContext(Options<RecipeChatContext>(target, "recipe-chat.db"));
            (await copiedSessions.ChatSessions.SingleAsync()).SessionToken.Should().Be("synthetic-owner-token");
        }
        finally { SqliteConnection.ClearAllPools(); if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }
    }
}
