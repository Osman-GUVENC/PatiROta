using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PatiRota;

[Route("hesap")]
public sealed class AccountController(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn, ClinicDb db) : Controller
{
    [HttpGet("giris")]
    public IActionResult Login(string? returnUrl) => View(new LoginInput { ReturnUrl = returnUrl });

    [HttpPost("giris")]
    public async Task<IActionResult> Login(LoginInput input)
    {
        if (!ModelState.IsValid) return View(input);
        var result = await signIn.PasswordSignInAsync(input.Email.Trim(), input.Password, false, lockoutOnFailure: true);
        if (result.Succeeded)
            return Url.IsLocalUrl(input.ReturnUrl) ? LocalRedirect(input.ReturnUrl!) : RedirectToAction("Index", "Home");
        ModelState.AddModelError("", result.IsLockedOut ? "Çok fazla deneme yapıldı. Bir süre sonra tekrar deneyin." : "E-posta veya şifre hatalı.");
        return View(input);
    }

    [HttpGet("kayit")]
    public IActionResult Register() => View(new RegisterInput());

    [HttpPost("kayit")]
    public async Task<IActionResult> Register(RegisterInput input)
    {
        if (!ModelState.IsValid) return View(input);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var email = input.Email.Trim();
        var user = new IdentityUser { Email = email, UserName = email };
        var result = await users.CreateAsync(user, input.Password);
        if (result.Succeeded) result = await users.AddToRoleAsync(user, Roles.Member);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "Hesap oluşturulamadı. E-posta adresini kontrol edin.");
            return View(input);
        }
        await transaction.CommitAsync();
        await signIn.SignInAsync(user, false);
        return RedirectToAction("Index", "Pets");
    }

    [Authorize, HttpPost("cikis")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet("yasak")]
    public IActionResult Denied() => StatusCode(403);

    [Authorize(Roles = Roles.Member), HttpGet("mcp")]
    public async Task<IActionResult> Token()
    {
        var owner = users.GetUserId(User)!;
        ViewBag.Expires = (await db.AccessTokens.FindAsync(owner))?.ExpiresUtc;
        return View();
    }

    [Authorize(Roles = Roles.Member), HttpPost("mcp")]
    public async Task<IActionResult> IssueToken()
    {
        var owner = users.GetUserId(User)!;
        var raw = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var entry = await db.AccessTokens.FindAsync(owner);
        if (entry is null)
        {
            entry = new AccessToken { UserId = owner };
            db.AccessTokens.Add(entry);
        }
        entry.Hash = ClinicTokenHandler.Hash(raw);
        entry.ExpiresUtc = DateTime.UtcNow.AddHours(8);
        await db.SaveChangesAsync();
        Response.Headers.CacheControl = "no-store";
        ViewBag.Expires = entry.ExpiresUtc;
        ViewBag.Secret = raw;
        return View("Token");
    }

    [Authorize(Roles = Roles.Member), HttpPost("mcp/iptal")]
    public async Task<IActionResult> RevokeToken()
    {
        var owner = users.GetUserId(User)!;
        await db.AccessTokens.Where(t => t.UserId == owner).ExecuteDeleteAsync();
        TempData["Notice"] = "MCP anahtarı iptal edildi.";
        return RedirectToAction(nameof(Token));
    }
}
