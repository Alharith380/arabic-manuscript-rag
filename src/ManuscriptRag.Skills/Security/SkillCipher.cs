using System.Security.Cryptography;
using System.Text;

namespace ManuscriptRag.Skills.Security;

public sealed class SkillCipherKey
{
    public string Value { get; }

    public SkillCipherKey(string value)
    {
        Value = value;
    }
}

internal static class AesGcmCipher
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public static string DecryptString(string base64Key, string base64Payload)
    {
        var key = Convert.FromBase64String(base64Key);
        var payload = Convert.FromBase64String(base64Payload);

        var plainSize = payload.Length - NonceSize - TagSize;
        if (plainSize < 0)
            throw new InvalidOperationException("حمولة مشفرة غير صالحة.");

        var nonce = payload[..NonceSize];
        var cipher = payload[NonceSize..(NonceSize + plainSize)];
        var tag = payload[(NonceSize + plainSize)..];

        var plain = new byte[plainSize];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }
}