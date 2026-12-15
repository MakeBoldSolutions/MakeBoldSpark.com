using PromptSpark.Domain.Data;
using PromptSpark.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace WebSpark.Portal.Services;

/// <summary>
/// Service for seeding PromptSpark database with sample data
/// </summary>
public class PromptSparkSeedService
{
    private readonly GPTDbContext _context;
    private readonly ILogger<PromptSparkSeedService> _logger;

    public PromptSparkSeedService(GPTDbContext context, ILogger<PromptSparkSeedService> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Seeds the database with sample PromptSpark data if no data exists
    /// </summary>
    public async Task SeedAsync()
    {
        try
        {
            // Ensure database is created
            await _context.Database.EnsureCreatedAsync();

            // Check if we already have definition types
            if (await _context.DefinitionTypes.AnyAsync())
            {
                _logger.LogInformation("PromptSpark database already contains data, skipping seed.");
                return;
            }

            _logger.LogInformation("Seeding PromptSpark database with sample data...");

            // Create sample definition types
            var definitionTypes = new List<GPTDefinitionType>
            {
                new()
                {
                    DefinitionType = "Wichita",
                    Description = "Local expert system providing information about Wichita, Kansas with multiple personality variants for different conversational styles and use cases.",
                    OutputType = OutputType.Markdown,
                    Created = DateTime.Now.AddDays(-30),
                    Updated = DateTime.Now.AddDays(-5)
                },
                new()
                {
                    DefinitionType = "Recipe",
                    Description = "Culinary assistant for creating, modifying, and improving recipes with dietary considerations, nutritional analysis, and cooking techniques.",
                    OutputType = OutputType.Markdown,
                    Created = DateTime.Now.AddDays(-25),
                    Updated = DateTime.Now.AddDays(-3)
                },
                new()
                {
                    DefinitionType = "DevOps",
                    Description = "Technical assistant for DevOps practices, CI/CD pipelines, infrastructure management, and cloud deployment strategies.",
                    OutputType = OutputType.JSON,
                    Created = DateTime.Now.AddDays(-20),
                    Updated = DateTime.Now.AddDays(-2)
                },
                new()
                {
                    DefinitionType = "Marketing",
                    Description = "Creative marketing assistant for campaigns, content creation, social media strategy, and brand development initiatives.",
                    OutputType = OutputType.HTML,
                    Created = DateTime.Now.AddDays(-18),
                    Updated = DateTime.Now.AddDays(-1)
                },
                new()
                {
                    DefinitionType = "Legal",
                    Description = "Legal document assistant for contracts, compliance research, legal terminology, and regulatory guidance.",
                    OutputType = OutputType.Text,
                    Created = DateTime.Now.AddDays(-15),
                    Updated = DateTime.Now.AddHours(-6)
                },
                new()
                {
                    DefinitionType = "Education",
                    Description = "Educational content creator for lesson plans, curriculum development, student assessments, and learning materials.",
                    OutputType = OutputType.Markdown,
                    Created = DateTime.Now.AddDays(-12),
                    Updated = DateTime.Now.AddHours(-4)
                },
                new()
                {
                    DefinitionType = "Healthcare",
                    Description = "Medical information assistant for patient education, clinical documentation, and healthcare administration support.",
                    OutputType = OutputType.JSON,
                    Created = DateTime.Now.AddDays(-10),
                    Updated = DateTime.Now.AddHours(-2)
                },
                new()
                {
                    DefinitionType = "Finance",
                    Description = "Financial analysis and planning assistant for budgeting, investment strategies, and economic forecasting.",
                    OutputType = OutputType.JSON,
                    Created = DateTime.Now.AddDays(-8),
                    Updated = DateTime.Now.AddMinutes(-30)
                }
            };

            await _context.DefinitionTypes.AddRangeAsync(definitionTypes);
            await _context.SaveChangesAsync();

            // Create sample definitions for each type
            var definitions = new List<GPTDefinition>();
            var random = new Random();

            foreach (var defType in definitionTypes)
            {
                // Create 2-3 definition variants per type
                var variantCount = random.Next(2, 4);
                for (int i = 1; i <= variantCount; i++)
                {
                    definitions.Add(new GPTDefinition
                    {
                        DefinitionType = defType.DefinitionType,
                        GPTName = $"{defType.DefinitionType}-Variant-{i}",
                        Description = $"Variant {i} of {defType.DefinitionType} with specialized focus and capabilities",
                        Prompt = $"You are a specialized {defType.DefinitionType.ToLower()} assistant (Variant {i}). " +
                                $"Your role is to provide expert guidance in {defType.DefinitionType.ToLower()}-related topics. " +
                                $"Always be helpful, accurate, and professional in your responses.",
                        Temperature = string.Empty,
                        Model = string.Empty,
                        OutputType = defType.OutputType,
                        Role = GptRole.system,
                        Created = defType.Created.AddHours(i),
                        Updated = defType.Updated.AddMinutes(i * 10)
                    });
                }
            }

            await _context.Definitions.AddRangeAsync(definitions);
            await _context.SaveChangesAsync();

            // Create sample user prompts and responses
            var userPrompts = new List<GPTUserPrompt>();
            var samplePrompts = new[]
            {
                "What are the best practices for implementing this solution?",
                "Can you provide a comprehensive overview of the current trends?",
                "How would you approach solving this specific challenge?",
                "What are the key considerations when planning this type of project?",
                "Can you break down the steps needed to achieve this goal?",
                "What potential risks should be considered and how can they be mitigated?",
                "How does this compare to alternative approaches?",
                "What tools and resources would you recommend for this task?"
            };

            foreach (var defType in definitionTypes)
            {
                // Create 3-5 user prompts per definition type
                var promptCount = random.Next(3, 6);
                for (int i = 0; i < promptCount; i++)
                {
                    var prompt = samplePrompts[random.Next(samplePrompts.Length)];
                    var userPrompt = new GPTUserPrompt
                    {
                        DefinitionType = defType.DefinitionType,
                        UserPrompt = $"{prompt} (Context: {defType.DefinitionType})",
                        UserExpectedResponse = $"Expected a detailed {defType.DefinitionType.ToLower()}-focused response with practical guidance",
                        Created = defType.Created.AddDays(random.Next(1, 15)),
                        Updated = DateTime.Now.AddHours(-random.Next(1, 72))
                    };

                    userPrompts.Add(userPrompt);
                }
            }

            await _context.Chats.AddRangeAsync(userPrompts);
            await _context.SaveChangesAsync();

            // Create sample responses for some user prompts
            var responses = new List<GPTDefinitionResponse>();
            var savedPrompts = await _context.Chats.ToListAsync();
            var savedDefinitions = await _context.Definitions.ToListAsync();

            foreach (var userPrompt in savedPrompts.Take(15)) // Create responses for first 15 prompts
            {
                var relevantDefinitions = savedDefinitions.Where(d => d.DefinitionType == userPrompt.DefinitionType).ToList();
                
                foreach (var definition in relevantDefinitions.Take(2)) // 2 responses per prompt
                {
                    responses.Add(new GPTDefinitionResponse
                    {
                        ResponseId = userPrompt.Id,
                        DefinitionId = definition.DefinitionId,
                        GPTName = definition.GPTName,
                        GPTDescription = definition.Description,
                        DefinitionType = definition.DefinitionType,
                        OutputType = definition.OutputType,
                        Model = definition.Model,
                        Temperature = definition.Temperature,
                        SystemPrompt = definition.Prompt,
                        UserPrompt = userPrompt.UserPrompt,
                        UserExpectedResponse = userPrompt.UserExpectedResponse,
                        SystemResponse = GenerateSampleResponse(userPrompt.UserPrompt, definition.DefinitionType),
                        TotalTokens = random.Next(150, 800),
                        PromptTokens = random.Next(50, 200),
                        CompletionTokens = random.Next(100, 600),
                        ElapsedMilliseconds = random.Next(500, 3000),
                        Created = userPrompt.Created.AddMinutes(random.Next(5, 30)),
                        Updated = userPrompt.Updated.AddMinutes(random.Next(1, 10))
                    });
                }
            }

            await _context.DefinitionResponses.AddRangeAsync(responses);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Successfully seeded PromptSpark database with {DefinitionTypes} definition types, {Definitions} definitions, {UserPrompts} user prompts, and {Responses} responses.",
                definitionTypes.Count, definitions.Count, userPrompts.Count, responses.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while seeding PromptSpark database");
            throw;
        }
    }

    private string GenerateSampleResponse(string userPrompt, string definitionType)
    {
        return $@"# {definitionType} Response

Thank you for your question regarding: ""{userPrompt}""

## Analysis

Based on your request, here are the key considerations for {definitionType.ToLower()}-related scenarios:

### Primary Recommendations

1. **Best Practice Approach**: Follow industry standards and established methodologies
2. **Risk Assessment**: Consider potential challenges and mitigation strategies  
3. **Implementation Strategy**: Develop a phased approach with clear milestones
4. **Quality Assurance**: Implement robust testing and validation processes

### Next Steps

- Review the recommendations above
- Assess your specific requirements and constraints
- Develop an implementation timeline
- Consider consulting with domain experts as needed

### Additional Resources

For more detailed guidance specific to {definitionType.ToLower()}, consider exploring:
- Industry best practices documentation
- Professional development resources
- Community forums and expert networks

---
*This response was generated by the {definitionType} PromptSpark variant.*";
    }
}
