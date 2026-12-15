using Microsoft.EntityFrameworkCore;
using PromptSpark.Domain.Data;
using PromptSpark.Domain.Models;

namespace PromptSpark.Domain.Service
{
    public class ResponseService(GPTDbContext context) : IResponseService
    {
        public async Task<List<DefinitionResponseDto>> GetAllResponsesAsync()
        {
            var list = await context.DefinitionResponses.AsNoTracking().ToListAsync();
            return [.. list.Select(s => s.ToDto())];
        }

        public async Task<DefinitionResponseDto?> GetResponseByIdAsync(int? id)
        {
            var item = await context.DefinitionResponses.AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id);
            return item?.ToDto();
        }

        public async Task AddResponseAsync(DefinitionResponseDto gPTResponse)
        {
            if (!Enum.IsDefined(gPTResponse.OutputType))
                throw new ArgumentException("Choose a valid output type.", nameof(gPTResponse.OutputType));
            var definition = await context.Definitions.FindAsync(gPTResponse.DefinitionId)
                ?? throw new ArgumentException("Choose an existing Spark variant.", nameof(gPTResponse.DefinitionId));
            var prompt = await context.Chats.FindAsync(gPTResponse.UserPromptId)
                ?? throw new ArgumentException("Choose an existing user prompt.", nameof(gPTResponse.UserPromptId));
            var entity = new GPTDefinitionResponse(definition, prompt)
            {
                SystemResponse = gPTResponse.SystemResponse,
                OutputType = gPTResponse.OutputType
            };
            context.DefinitionResponses.Add(entity);
            await context.SaveChangesAsync();
        }

        public async Task UpdateResponseAsync(DefinitionResponseDto gPTResponse)
        {
            if (!Enum.IsDefined(gPTResponse.OutputType))
                throw new ArgumentException("Choose a valid output type.", nameof(gPTResponse.OutputType));
            var entity = await context.DefinitionResponses.FindAsync(gPTResponse.ResponseId)
                ?? throw new DbUpdateConcurrencyException("The response no longer exists.");
            // Only manual response content is editable; preserve foreign keys and generation metadata.
            entity.SystemResponse = gPTResponse.SystemResponse;
            entity.OutputType = gPTResponse.OutputType;
            entity.Updated = DateTime.Now;
            await context.SaveChangesAsync();
        }

        public async Task DeleteResponseAsync(int id)
        {
            var gPTResponse = await context.DefinitionResponses.FindAsync(id);
            if (gPTResponse != null)
            {
                context.DefinitionResponses.Remove(gPTResponse);
                await context.SaveChangesAsync();
            }
        }

        public bool ResponseExists(int id)
        {
            return context.DefinitionResponses.Any(e => e.Id == id);
        }
    }
}
