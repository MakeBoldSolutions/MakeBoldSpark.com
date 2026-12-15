using Microsoft.AspNetCore.Mvc;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Areas.PromptSpark.Controllers;

[Area("PromptSpark")]
[Route("PromptSpark/Diagnostics")]
public class DiagnosticsController(
    IGPTDefinitionService definitionService,
    ILogger<DiagnosticsController> logger) : PromptSparkBaseController
{
    [HttpGet("definitions")]
    public async Task<IActionResult> ListDefinitions()
    {
        try
        {
            var definitions = await definitionService.GetDefinitionsAsync();
            
            var result = definitions.Select(d => new
            {
                d.DefinitionId,
                d.Name,
                d.Slug,
                d.DefinitionType,
                d.Description,
                d.Created,
                d.Model,
                d.Temperature
            }).ToList();
            
            logger.LogInformation("Found {Count} definitions", result.Count);
            
            return Json(new 
            { 
                success = true, 
                count = result.Count, 
                definitions = result 
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error retrieving definitions");
            return Json(new { success = false, error = ex.Message });
        }
    }
    
    [HttpGet("definition/{id}")]
    public async Task<IActionResult> GetDefinition(int id)
    {
        try
        {
            var definition = await definitionService.GetDefinitionDtoAsync(id);
            
            if (definition == null || definition.DefinitionId == 0)
            {
                logger.LogWarning("Definition not found for ID: {Id}", id);
                return Json(new { success = false, error = $"Definition with ID {id} not found" });
            }
            
            var result = new
            {
                definition.DefinitionId,
                definition.Name,
                definition.Slug,
                definition.DefinitionType,
                definition.Description,
                definition.Created,
                definition.Model,
                definition.Temperature,
                definition.Prompt,
                definition.OutputType,
                definition.Role
            };
            
            logger.LogInformation("Found definition: {Name} (ID: {Id})", definition.Name, definition.DefinitionId);
            
            return Json(new { success = true, definition = result });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error retrieving definition with ID: {Id}", id);
            return Json(new { success = false, error = ex.Message });
        }
    }
    
    [HttpGet("test-url/{id}/{slug}")]
    public async Task<IActionResult> TestUrl(int id, string slug)
    {
        try
        {
            logger.LogInformation("Testing URL with ID: {Id}, Slug: {Slug}", id, slug);
            
            var definition = await definitionService.GetDefinitionDtoAsync(id);
            
            if (definition == null || definition.DefinitionId == 0)
            {
                return Json(new 
                { 
                    success = false, 
                    error = $"Definition with ID {id} not found",
                    providedId = id,
                    providedSlug = slug
                });
            }
            
            var slugMatches = string.Equals(definition.Slug, slug, StringComparison.OrdinalIgnoreCase);
            var chatUrl = $"/PromptSpark/chatcompletion/{definition.DefinitionId}/{definition.Slug}";
            
            return Json(new 
            { 
                success = true,
                providedId = id,
                providedSlug = slug,
                foundDefinition = new
                {
                    definition.DefinitionId,
                    definition.Name,
                    definition.Slug,
                    definition.DefinitionType
                },
                slugMatches = slugMatches,
                correctUrl = chatUrl,
                message = slugMatches ? "URL parameters are correct" : $"Slug mismatch. Expected: '{definition.Slug}', Got: '{slug}'"
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error testing URL with ID: {Id}, Slug: {Slug}", id, slug);
            return Json(new { success = false, error = ex.Message, providedId = id, providedSlug = slug });
        }
    }
}