using ManuscriptRag.Domain.Interfaces.Skills;
using ManuscriptRag.Skills.Security;
using Microsoft.Extensions.DependencyInjection;

namespace ManuscriptRag.Skills;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the skills.
    /// </summary>
    /// <param name="encryptionKey">
    /// AES key used to decrypt the prompts of the Arabic OCR skills. When it is missing those four
    /// skills are simply not registered: they cannot be constructed without it, and one missing
    /// constructor dependency would make resolving <c>IEnumerable&lt;ISkill&gt;</c> fail entirely
    /// (i.e. <c>GET /api/skills</c> would answer 500 instead of listing what is still usable).
    /// </param>
    public static IServiceCollection AddSkills(this IServiceCollection services, string? encryptionKey)
    {
        services.AddTransient<ISkill, Summarize.SummarizeSkill>();
        services.AddTransient<ISkill, Translate.TranslateSkill>();
        services.AddTransient<ISkill, ExtractEntities.ExtractEntitiesSkill>();
        services.AddTransient<ISkill, Classify.ClassifySkill>();

        if (string.IsNullOrWhiteSpace(encryptionKey))
            return services;

        services.AddSingleton(new SkillCipherKey(encryptionKey));
        services.AddTransient<ISkill, ArabicOcr.FiqaSkill>();
        services.AddTransient<ISkill, ArabicOcr.NormalizeSkill>();
        services.AddTransient<ISkill, ArabicOcr.SanadSkill>();
        services.AddTransient<ISkill, ArabicOcr.QualitySkill>();

        return services;
    }
}
