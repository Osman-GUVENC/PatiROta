using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace PatiRota;

public sealed class ClinicTokenHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, ClinicDb db, UserManager<IdentityUser> users,
    IUserClaimsPrincipalFactory<IdentityUser> claims)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return AuthenticateResult.NoResult();
        var raw = header[7..].Trim();
        if (raw.Length != 64 || !raw.All(char.IsAsciiHexDigit)) return AuthenticateResult.Fail("Geçersiz erişim anahtarı.");
        var hash = Hash(raw);
        var now = DateTime.UtcNow;
        var token = await db.AccessTokens.Include(t => t.User)
            .SingleOrDefaultAsync(t => t.Hash == hash && t.ExpiresUtc > now);
        if (token is null || await users.IsLockedOutAsync(token.User))
            return AuthenticateResult.Fail("Geçersiz erişim anahtarı.");
        return AuthenticateResult.Success(new AuthenticationTicket(await claims.CreateAsync(token.User), Scheme.Name));
    }
}
