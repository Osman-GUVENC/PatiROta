using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace PatiRota;

[Authorize, Route("randevular")]
public sealed class BookingsController(ClinicDb db, BookingService bookings) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool IsAdmin => User.IsInRole(Roles.Admin);
    private bool IsVet => User.IsInRole(Roles.Vet);

    [HttpGet("")]
    public async Task<IActionResult> Index(int? id = null)
    {
        var query = bookings.Visible(UserId, IsAdmin, IsVet);
        if (id is { } appointmentId) query = query.Where(a => a.Id == appointmentId);
        var items = await query.OrderByDescending(a => a.StartsAt).ToListAsync();
        return id.HasValue && items.Count == 0 ? NotFound() : View(items);
    }

    [Authorize(Roles = Roles.Member), HttpGet("yeni")]
    public Task<IActionResult> New(int? serviceId) => Form(new BookingInput { ServiceId = serviceId ?? 0 });

    [Authorize(Roles = Roles.Member), HttpPost("yeni")]
    public Task<IActionResult> New(BookingInput input) => Save(input, null);

    [Authorize(Roles = Roles.Admin + "," + Roles.Member), HttpGet("{id:int}/duzenle")]
    public async Task<IActionResult> Edit(int id)
    {
        var appointment = await bookings.Visible(UserId, IsAdmin, false).SingleOrDefaultAsync(a => a.Id == id);
        if (appointment is null) return NotFound();
        if (appointment.Status != AppointmentStatus.Bekliyor) return Conflict();
        return await Form(new BookingInput { PetId = appointment.PetId, ServiceId = appointment.ClinicServiceId,
            VeterinarianId = appointment.VeterinarianId, StartsAt = appointment.StartsAt }, id, appointment.Pet.OwnerId);
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Member), HttpPost("{id:int}/duzenle")]
    public Task<IActionResult> Edit(int id, BookingInput input) => Save(input, id);

    private async Task<IActionResult> Save(BookingInput input, int? id)
    {
        var owner = UserId;
        if (id is { } appointmentId)
        {
            var current = await bookings.Visible(UserId, IsAdmin, false).SingleOrDefaultAsync(a => a.Id == appointmentId);
            if (current is null) return NotFound();
            owner = current.Pet.OwnerId;
        }
        if (ModelState.IsValid)
        {
            try
            {
                await bookings.SaveAsync(UserId, input, id, IsAdmin);
                TempData["Notice"] = id is null ? "Randevu oluşturuldu. Onay bekleniyor." : "Randevu güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (RuleException error) { ModelState.AddModelError("", error.Message); }
        }
        return await Form(input, id, owner);
    }

    private async Task<IActionResult> Form(BookingInput input, int? id = null, string? owner = null)
    {
        ViewBag.Pets = new SelectList(await db.Pets.Where(p => p.OwnerId == (owner ?? UserId)).OrderBy(p => p.Name).ToListAsync(), "Id", "Name");
        ViewBag.Services = new SelectList(await db.Services.Where(s => s.Active).OrderBy(s => s.Name).ToListAsync(), "Id", "Name");
        ViewBag.Id = id;
        return View("Form", input);
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Vet), HttpPost("{id:int}/durum")]
    public async Task<IActionResult> Status(int id, AppointmentStatus status, string? note)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(status)) return BadRequest();
        try { await bookings.UpdateStatusAsync(UserId, IsAdmin, id, status, note); }
        catch (RuleException error)
        {
            if (error.Status == 404) return NotFound();
            TempData["Error"] = error.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Member), HttpPost("{id:int}/sil")]
    public async Task<IActionResult> Delete(int id)
    {
        try { await bookings.DeleteAsync(UserId, IsAdmin, id); }
        catch (RuleException error)
        {
            if (error.Status == 404) return NotFound();
            TempData["Error"] = error.Message;
        }
        return RedirectToAction(nameof(Index));
    }
}
