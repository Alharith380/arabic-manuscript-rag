using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Domain.Interfaces.Skills;
using ManuscriptRag.Skills.Security;

namespace ManuscriptRag.Skills.ArabicOcr;

public abstract class ArabicOcrSkillBase : ISkill
{
    private readonly IChatService _chatService;
    private readonly SkillCipherKey _cipherKey;
    private string? _prompt;

    protected ArabicOcrSkillBase(IChatService chatService, SkillCipherKey cipherKey)
    {
        _chatService = chatService;
        _cipherKey = cipherKey;
    }

    public abstract string Name { get; }
    public abstract string Description { get; }

    public abstract Task<string> ExecuteAsync(
        string input,
        Dictionary<string, object>? parameters = null,
        CancellationToken ct = default);

    protected abstract string EncryptedPromptResource { get; }

    protected async Task<string> RunPromptAsync(
        string input,
        Dictionary<string, object>? parameters = null,
        CancellationToken ct = default)
    {
        var prompt = _prompt ??= DecryptPrompt();
        return await _chatService.ChatAsync(prompt, new(), input, ct);
    }

    private string DecryptPrompt()
    {
        using var stream = GetType().Assembly.GetManifestResourceStream(EncryptedPromptResource)
            ?? throw new InvalidOperationException($"Missing encrypted prompt resource: {EncryptedPromptResource}");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        return AesGcmCipher.DecryptString(_cipherKey.Value, reader.ReadToEnd().Trim());
    }

    protected static bool GetBool(Dictionary<string, object>? parameters, string key, bool fallback = false)
    {
        if (parameters is null || !parameters.TryGetValue(key, out var raw))
            return fallback;
        return bool.TryParse(raw?.ToString(), out var value) ? value : fallback;
    }

    protected static string GetString(Dictionary<string, object>? parameters, string key, string fallback = "")
    {
        if (parameters is null || !parameters.TryGetValue(key, out var raw))
            return fallback;
        return raw?.ToString() ?? fallback;
    }
}