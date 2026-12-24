using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StudentProject.Domain.ValueObjects;
using StudentProject.Infrastructure.Persistence;
using StudentProject.Infrastructure.Security;
using Xunit;

namespace StudentProject.Infrastructure.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_ThenVerify_Succeeds()
    {
        var hasher = new PasswordHasher(iterations: 1_000);
        var hash = hasher.Hash("correct horse battery staple");
        Assert.True(hasher.Verify("correct horse battery staple", hash));
    }

    [Fact]
    public void Verify_WrongPassword_Fails()
    {
        var hasher = new PasswordHasher(iterations: 1_000);
        var hash = hasher.Hash("right-password");
        Assert.False(hasher.Verify("wrong-password", hash));
    }

    [Fact]
    public void Hash_UsesRandomSalt()
    {
        var hasher = new PasswordHasher(iterations: 1_000);
        Assert.NotEqual(hasher.Hash("same-password"), hasher.Hash("same-password"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("v2.1000.abc.def")]
    public void Verify_MalformedHash_Fails(string hash)
    {
        var hasher = new PasswordHasher(iterations: 1_000);
        Assert.False(hasher.Verify("anything", hash));
    }
}

public class SecretProtectorTests
{
    private static SecretProtector Make(byte fill) => new(new byte[32].Select(_ => fill).ToArray());

    [Fact]
    public void ProtectUnprotect_RoundTrips()
    {
        var protector = Make(7);
        var cipher = protector.Protect("refresh-token-value");
        Assert.DoesNotContain("refresh-token-value", cipher);
        Assert.Equal("refresh-token-value", protector.Unprotect(cipher));
    }

    [Fact]
    public void Unprotect_WithWrongKey_Fails()
    {
        var cipher = Make(1).Protect("secret");
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() => Make(2).Unprotect(cipher));
    }

    [Fact]
    public void Unprotect_TamperedCiphertext_Fails()
    {
        var protector = Make(3);
        var parts = protector.Protect("secret").Split('.');
        parts[2] = Convert.ToBase64String(new byte[3]);
        Assert.ThrowsAny<Exception>(() => protector.Unprotect(string.Join(".", parts)));
    }
}

public class DbInitializerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly StudentProjectDbContext _db;
    private readonly PasswordHasher _hasher = new(1_000);

    public DbInitializerTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<StudentProjectDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new StudentProjectDbContext(options);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private DbInitializer MakeInitializer() =>
        new(_db, _hasher, NullLogger<DbInitializer>.Instance);

    [Fact]
    public async Task Initialize_SeedsExactlyThe12Grades()
    {
        await MakeInitializer().InitializeAsync(null, null, null);
        var names = await _db.Grades.Select(g => g.Name).ToListAsync();
        Assert.Equal(GradeCatalog.All.OrderBy(x => x), names.OrderBy(x => x));
    }

    [Fact]
    public async Task Initialize_BootstrapsSingleAdmin_Idempotent()
    {
        var initializer = MakeInitializer();
        await initializer.InitializeAsync("root", "admin-pass-123", "Root");
        await initializer.InitializeAsync("root", "admin-pass-123", "Root");
        await initializer.InitializeAsync("another-admin", "other-pass-123", "Other");

        var admins = await _db.Admins.ToListAsync();
        Assert.Single(admins);
        Assert.Equal("root", admins[0].Username);
        Assert.True(_hasher.Verify("admin-pass-123", admins[0].PasswordHash));
    }
}
