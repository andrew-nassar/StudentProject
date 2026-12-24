using System.Security.Cryptography;
using StudentProject.Application.Common.Interfaces;

namespace StudentProject.Infrastructure.Security;

/// <summary>
/// PBKDF2-HMAC-SHA256 password hashing (RFC 2898). Format: v1.{iterations}.{salt}.{hash}
/// OWASP recommends 600,000 iterations for PBKDF2-HMAC-SHA256.
/// </summary>
public sealed class PasswordHasher : IPasswordHasher
{
    public const int DefaultIterations = 600_000;
    private const int SaltSizeBytes = 16;
    private const int HashSizeBytes = 32;

    private readonly int _iterations;

    public PasswordHasher(int iterations = DefaultIterations)
    {
        _iterations = iterations;
    }

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, _iterations, HashAlgorithmName.SHA256, HashSizeBytes);
        return $"v1.{_iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string passwordHash)
    {
        try
        {
            var parts = passwordHash.Split('.');
            if (parts.Length != 4 || parts[0] != "v1") return false;
            if (!int.TryParse(parts[1], out var iterations) || iterations < 1) return false;
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }
}
