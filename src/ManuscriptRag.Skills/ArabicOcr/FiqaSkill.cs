using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Skills.Security;

namespace ManuscriptRag.Skills.ArabicOcr;

public class FiqaSkill(IChatService chatService, SkillCipherKey cipherKey)
    : ArabicOcrSkillBase(chatService, cipherKey)
{
    public override string Name => "arabic-fiqa";
    public override string Description => "تصحيح أخطاء القراءة في النص العربي المستخرج بالـ OCR";

    protected override string EncryptedPromptResource => "ManuscriptRag.Skills.ArabicOcr.fiqa.cipher.txt";

    public override async Task<string> ExecuteAsync(
        string input,
        Dictionary<string, object>? parameters = null,
        CancellationToken ct = default)
    {
        return await RunPromptAsync(input, parameters, ct);
    }
}