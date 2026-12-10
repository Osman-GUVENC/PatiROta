using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PatiRota;

public sealed class HomeController(ClinicDb db) : Controller
{
    public async Task<IActionResult> Index() => View(new ClinicHome(await db.Clinic.SingleAsync(),
        await db.Services.Where(s => s.Active).OrderBy(s => s.Name).ToListAsync(),
        await db.Veterinarians.OrderBy(v => v.Name).ToListAsync()));

    [AllowAnonymous, Route("/hata/{status:int?}")]
    [IgnoreAntiforgeryToken]
    public IActionResult ErrorPage(int? status)
    {
        Response.StatusCode = status ?? 500;
        return View("Hata", Response.StatusCode);
    }
}
