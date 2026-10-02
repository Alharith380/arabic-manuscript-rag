using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Skills.Security;

namespace ManuscriptRag.Skills.ArabicOcr;

public class SanadSkill(IChatService chatService, SkillCipherKey cipherKey)
    : ArabicOcrSkillBase(chatService, cipherKey)
{
    public override string Name => "arabic-sanad";
    public override string Description => "استخراج الأسانيد والتواريخ والأماكن والكتب من نص المخطوط";

    protected override string EncryptedPromptResource => "ManuscriptRag.Skills.ArabicOcr.sanad.cipher.txt";

    public override async Task<string> ExecuteAsync(
        string input,
        Dictionary<string, object>? parameters = null,
        CancellationToken ct = default)
    {
        return await RunPromptAsync(input, parameters, ct);
    }

    
}