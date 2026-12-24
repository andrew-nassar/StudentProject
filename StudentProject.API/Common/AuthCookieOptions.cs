namespace StudentProject.API.Common;

public sealed class AuthCookieOptions
{
    public string CookieName { get; set; } = "sp_session";
    /// <summary>Set false only for local http development. Production must be true with HTTPS.</summary>
    public bool CookieSecure { get; set; } = true;
    public bool RequireHttps { get; set; } = true;
    public bool UseForwardedHeaders { get; set; }
    public string[] AllowedOrigins { get; set; } = { "http://localhost:5173", "http://localhost:3000" };
}
