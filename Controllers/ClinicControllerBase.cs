using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PatiRota;

public abstract class ClinicControllerBase(ClinicDb db) : Controller
{
    protected ClinicDb Db => db;
    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    protected bool Admin => User.IsInRole(Roles.Admin);
    protected bool Vet => User.IsInRole(Roles.Vet);

    protected IActionResult Form(EditPage model) => View("~/Views/Shared/EditPage.cshtml", model);
    protected IActionResult Table(TablePage model) => View("~/Views/Shared/TablePage.cshtml", model);

    protected async Task<IActionResult> Remove(object entity, string back)
    {
        db.Remove(entity);
        try
        {
            await db.SaveChangesAsync();
            TempData["Notice"] = "Kayıt silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Bu kayıt başka kayıtlarda kullanıldığı için silinemiyor.";
        }
        return LocalRedirect(back);
    }

    protected IActionResult Saved(string back)
    {
        TempData["Notice"] = "Değişiklikler kaydedildi.";
        return LocalRedirect(back);
    }
}
