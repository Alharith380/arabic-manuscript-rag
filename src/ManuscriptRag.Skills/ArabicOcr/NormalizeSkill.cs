using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Skills.Security;

namespace ManuscriptRag.Skills.ArabicOcr;

public class NormalizeSkill(IChatService chatService, SkillCipherKey cipherKey)
    : ArabicOcrSkillBase(chatService, cipherKey)
{
    public override string Name => "arabic-normalize";
    public override string Description => "توحيد الرسم الإملائي للنص العربي (همزات، ياءات، أرقام، تشكيل)";

    protected override string EncryptedPromptResource => "ManuscriptRag.Skills.ArabicOcr.normalize.cipher.txt";

    public override async Task<string> ExecuteAsync(
        string input,
        Dictionary<string, object>? parameters = null,
        CancellationToken ct = default)
    {
        var latinNumerals = GetBool(parameters, "latinNumerals");
        var arabicNumerals = GetBool(parameters, "arabicNumerals");
        var normalizeHamza = GetBool(parameters, "normalizeHamza");
        var normalizeYaa = GetBool(parameters, "normalizeYaa");
        var removeDiacritics = GetBool(parameters, "removeDiacritics");

        var applied = new List<string>();
        if (normalizeHamza) applied.Add("normalizeHamza=true");
        if (normalizeYaa) applied.Add("normalizeYaa=true");
        if (latinNumerals) applied.Add("latinNumerals=true");
        if (arabicNumerals) applied.Add("arabicNumerals=true");
        if (removeDiacritics) applied.Add("removeDiacritics=true");

        var directive = applied.Count == 0
            ? "normalizeHamza=true; latinNumerals=true"
            : string.Join("; ", applied);

        var composed = $"""
            [توجيهات التوحيد] {directive}

            [النص] 
            {input}
            """;
        return await RunPromptAsync(composed, parameters, ct);
    }
}