namespace ManuscriptRag.Domain.Interfaces.Skills;

public interface ISkill
{
    string Name { get; }
    string Description { get; }
    Task<string> ExecuteAsync(string input, Dictionary<string, object>? parameters = null, CancellationToken ct = default);
}
