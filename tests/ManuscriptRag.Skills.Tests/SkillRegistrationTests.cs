using System.Runtime.CompilerServices;
using FluentAssertions;
using ManuscriptRag.Domain.Entities;
using ManuscriptRag.Domain.Interfaces.Services;
using ManuscriptRag.Domain.Interfaces.Skills;
using ManuscriptRag.Skills.Security;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ManuscriptRag.Skills.Tests;

/// <summary>
/// The skill registry must degrade instead of failing: the Arabic OCR skills carry encrypted
/// prompts, so without the AES key they cannot be constructed, and registering them anyway would
/// make <c>GET /api/skills</c> answer 500 for <em>every</em> skill rather than only dropping the
/// four that are unusable.
/// </summary>
public class SkillRegistrationTests
{
    private static readonly string[] PlainSkillNames =
    {
        "summarize", "translate", "extract-entities", "classify"
    };

    private static readonly string[] ArabicSkillNames =
    {
        "arabic-fiqa", "arabic-normalize", "arabic-sanad", "arabic-ocr-quality"
    };

    private static ServiceProvider BuildProvider(string? encryptionKey)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IChatService, StubChatService>();
        services.AddSkills(encryptionKey);

        return services.BuildServiceProvider();
    }

    private static IReadOnlyList<string> ResolveSkillNames(IServiceProvider provider) =>
        provider.GetServices<ISkill>().Select(skill => skill.Name).ToList();

    [Fact]
    public void WithoutAnEncryptionKey_ThePlainSkillsAreStillRegistered()
    {
        using var provider = BuildProvider(null);

        ResolveSkillNames(provider).Should().BeEquivalentTo(PlainSkillNames);
    }

    [Fact]
    public void WithoutAnEncryptionKey_TheSkillCatalogStillResolves()
    {
        using var provider = BuildProvider(string.Empty);

        var act = () => ResolveSkillNames(provider);

        act.Should().NotThrow("the catalog endpoint must not fail for every skill");
        provider.GetService<SkillCipherKey>().Should().BeNull();
    }

    [Fact]
    public void WithAnEncryptionKey_AllSkillsAreRegistered()
    {
        using var provider = BuildProvider(NewKey());

        ResolveSkillNames(provider).Should().BeEquivalentTo(PlainSkillNames.Concat(ArabicSkillNames));
    }

    [Fact]
    public void WithAnEncryptionKey_TheKeyIsRegisteredForTheArabicSkills()
    {
        var key = NewKey();

        using var provider = BuildProvider(key);

        provider.GetRequiredService<SkillCipherKey>().Value.Should().Be(key);
    }

    private static string NewKey() => Convert.ToBase64String(Guid.NewGuid().ToByteArray());

    /// <summary>Every skill takes an <see cref="IChatService"/>, so the container needs one to resolve them.</summary>
    private sealed class StubChatService : IChatService
    {
        public Task<string> ChatAsync(
            string systemPrompt,
            List<ChatMessage> history,
            string userMessage,
            CancellationToken ct = default) => Task.FromResult("stub");

        public async IAsyncEnumerable<string> ChatStreamAsync(
            string systemPrompt,
            List<ChatMessage> history,
            string userMessage,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.Yield();
            yield return "stub";
        }
    }
}
