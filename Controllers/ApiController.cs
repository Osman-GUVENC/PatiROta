using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PatiRota;

[ApiController, Route("api")]
public sealed class ApiController(ClinicDb db, BookingService bookings, RecordService records) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool IsAdmin => User.IsInRole(Roles.Admin);
    private bool IsVet => User.IsInRole(Roles.Vet);

    [HttpGet("veterinerler")]
    public async Task<IActionResult> Veterinarians([FromQuery] int? hizmetId) =>
        Ok(await db.Veterinarians.Where(v => !hizmetId.HasValue || v.Services.Any(s => s.Active && s.Id == hizmetId))
            .OrderBy(v => v.Name).Select(v => new { v.Id, Ad = v.Name, Uzmanlik = v.Specialty }).ToListAsync());

    [HttpGet("uygun-saatler")]
    public async Task<IActionResult> Slots([FromQuery] int hizmetId, [FromQuery] DateOnly tarih, [FromQuery] int? randevuId)
    {
        try
        {
            if (randevuId is { } id && !(User.Identity?.IsAuthenticated == true &&
                await bookings.Visible(UserId, IsAdmin, IsVet)
                    .AnyAsync(a => a.Id == id && a.Status == AppointmentStatus.Bekliyor)))
                return NotFound();
            return Ok(await bookings.SlotsAsync(hizmetId, tarih, randevuId));
        }
        catch (RuleException error) { return Problem(detail: error.Message, statusCode: error.Status); }
    }

    [Authorize, HttpGet("hayvanlar/{id:int}/asilar")]
    public async Task<IActionResult> Vaccines(int id)
    {
        try { return Ok(await records.VaccineHistoryAsync(records.Pets(UserId, IsAdmin, IsVet), id)); }
        catch (RuleException error) { return Problem(detail: error.Message, statusCode: error.Status); }
    }

    [Authorize, HttpGet("randevular/{id:int}", Name = "ApiAppointment")]
    public async Task<IActionResult> Appointment(int id)
    {
        var item = await bookings.Visible(UserId, IsAdmin, IsVet).SingleOrDefaultAsync(a => a.Id == id);
        return item is null ? NotFound() : Ok(BookingService.Dto(item));
    }

    [Authorize(Roles = Roles.Member), HttpPost("randevular")]
    public async Task<IActionResult> Book(BookingInput input)
    {
        try
        {
            var item = await bookings.SaveAsync(UserId, input);
            return CreatedAtRoute("ApiAppointment", new { id = item.Id }, item);
        }
        catch (RuleException error) { return Problem(detail: error.Message, statusCode: error.Status); }
    }

    [Authorize(Roles = Roles.Admin), HttpGet("raporlar/hizmetler")]
    public async Task<IActionResult> Report() => Ok(await records.ReportAsync());
}
