using ManuscriptRag.Domain.Interfaces.Skills;
using Microsoft.AspNetCore.Mvc;

namespace ManuscriptRag.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SkillsController : ControllerBase
{
    [HttpGet]
    public IActionResult GetAll([FromServices] IEnumerable<ISkill> skills)
    {
        var result = skills.Select(s => new
        {
            name = s.Name,
            description = s.Description
        });
        return Ok(result);
    }

    [HttpPost("{name}/execute")]
    public async Task<IActionResult> Execute(
        string name,
        [FromBody] ExecuteSkillRequest request,
        [FromServices] IEnumerable<ISkill> skills,
        CancellationToken ct)
    {
        var skill = skills.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (skill is null)
            return NotFound(new { error = $"Skill '{name}' not found." });

        var result = await skill.ExecuteAsync(request.Input, request.Parameters, ct);
        return Ok(new { skill = name, result });
    }
}

public class ExecuteSkillRequest
{
    public string Input { get; set; } = string.Empty;
    public Dictionary<string, object>? Parameters { get; set; }
}
