using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using StudentProject.Application.Common.Interfaces;

namespace StudentProject.Infrastructure.Security;

/// <summary>
/// AES-256-GCM encryption for secrets at rest (YouTube refresh tokens, upload URLs).
/// Key comes from configuration (YouTube:TokenEncryptionKey, base64, 32 bytes).
/// Ciphertext format: v1.{nonceB64}.{cipherB64}.{tagB64}
/// </summary>
public sealed class SecretProtector : ISecretProtector
{
    private readonly byte[] _key;

    public SecretProtector(IOptions<YouTubeOptions> options)
    {
        var keyBase64 = options.Value.TokenEncryptionKey;
        _key = string.IsNullOrWhiteSpace(keyBase64)
            ? Array.Empty<byte>()
            : Convert.FromBase64String(keyBase64);
        if (_key.Length is not 0 and not 32)
            throw new InvalidOperationException("YouTube:TokenEncryptionKey must decode to exactly 32 bytes (AES-256).");
    }

    /// <summary>For tests / explicit key injection.</summary>
    public SecretProtector(byte[] key)
    {
        if (key.Length != 32) throw new ArgumentException("Key must be 32 bytes.", nameof(key));
        _key = key;
    }

    public bool IsConfigured => _key.Length == 32;

    public string Protect(string plaintext)
    {
        EnsureKey();
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plainBytes = System.Text.Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(nonce, plainBytes, cipher, tag);
        return $"v1.{Convert.ToBase64String(nonce)}.{Convert.ToBase64String(cipher)}.{Convert.ToBase64String(tag)}";
    }

    public string Unprotect(string protectedText)
    {
        EnsureKey();
        var parts = protectedText.Split('.');
        if (parts.Length != 4 || parts[0] != "v1")
            throw new InvalidOperationException("Unsupported protected value format.");
        var nonce = Convert.FromBase64String(parts[1]);
        var cipher = Convert.FromBase64String(parts[2]);
        var tag = Convert.FromBase64String(parts[3]);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(_key, 16);
        aes.Decrypt(nonce, cipher, tag, plain);
        return System.Text.Encoding.UTF8.GetString(plain);
    }

    private void EnsureKey()
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Secret encryption key is not configured (YouTube:TokenEncryptionKey).");
    }
}
