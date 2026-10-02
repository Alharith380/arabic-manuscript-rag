using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Skills.Security;

namespace ManuscriptRag.Skills.ArabicOcr;

public class QualitySkill(IChatService chatService, SkillCipherKey cipherKey)
    : ArabicOcrSkillBase(chatService, cipherKey)
{
    public override string Name => "arabic-ocr-quality";
    public override string Description => "تقييم جودة قراءة الـ OCR للنص العربي وتشخيص المناطق المشكوك فيها";

    protected override string EncryptedPromptResource => "ManuscriptRag.Skills.ArabicOcr.quality.cipher.txt";

    public override async Task<string> ExecuteAsync(
        string input,
        Dictionary<string, object>? parameters = null,
        CancellationToken ct = default)
    {
        return await RunPromptAsync(input, parameters, ct);
    }
}