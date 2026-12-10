using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace PatiRota;

public static class ClinicClock
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);
    public static DateOnly Today => DateOnly.FromDateTime(Now);
    public static string DayName(DayOfWeek day) => CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetDayName(day);
}

public sealed class BookingService(ClinicDb db)
{
    private IQueryable<Appointment> Blocking => db.Appointments.Where(a =>
        a.Status != AppointmentStatus.Reddedildi);

    public IQueryable<Appointment> Visible(string userId, bool admin, bool vet) =>
        db.Appointments.Include(a => a.Pet).Include(a => a.Veterinarian).Include(a => a.ClinicService)
            .Where(a => admin || (vet ? a.Veterinarian.UserId == userId : a.Pet.OwnerId == userId));

    public async Task<List<SlotDto>> SlotsAsync(int serviceId, DateOnly date, int? ignoreId = null)
    {
        if (date < ClinicClock.Today || date > ClinicClock.Today.AddDays(60))
            throw new RuleException("Bugünden sonraki 60 gün içinde bir tarih seçin.");
        var service = await db.Services.SingleOrDefaultAsync(s => s.Id == serviceId && s.Active)
            ?? throw new RuleException("Hizmet bulunamadı.", 404);
        var clinic = await db.Clinic.SingleAsync();
        if (date.DayOfWeek == DayOfWeek.Sunday && !clinic.SundayOpen) return [];

        var shifts = await db.Shifts.Include(s => s.Veterinarian)
            .Where(s => s.Day == date.DayOfWeek && s.Veterinarian.Services.Any(v => v.Id == serviceId))
            .ToListAsync();
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        var busy = await Blocking.Where(a => a.Id != ignoreId && a.StartsAt < dayEnd && a.EndsAt > dayStart)
            .Select(a => new { a.VeterinarianId, a.StartsAt, a.EndsAt }).ToListAsync();
        var startsAfter = ClinicClock.Now;
        var slots = new List<SlotDto>();
        foreach (var shift in shifts)
        {
            var opens = date.ToDateTime(shift.From > clinic.Opens ? shift.From : clinic.Opens);
            var closes = date.ToDateTime(shift.Until < clinic.Closes ? shift.Until : clinic.Closes);
            for (var slot = opens; slot.AddMinutes(service.DurationMinutes) <= closes; slot = slot.AddMinutes(15))
            {
                var end = slot.AddMinutes(service.DurationMinutes);
                if (slot > startsAfter && !busy.Any(a => a.VeterinarianId == shift.VeterinarianId &&
                    a.StartsAt < end && a.EndsAt > slot))
                    slots.Add(new(shift.VeterinarianId, shift.Veterinarian.Name, slot, end));
            }
        }
        return slots.Distinct().OrderBy(s => s.StartsAt).ThenBy(s => s.Veterinarian).ToList();
    }

    public async Task<AppointmentDto> SaveAsync(string ownerId, BookingInput input, int? id = null, bool admin = false)
    {
        if (input.StartsAt is not { } starts || starts.Kind != DateTimeKind.Unspecified)
            throw new RuleException("Klinik saatiyle bir randevu zamanı seçin.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        Appointment? appointment = null;
        if (id is { } appointmentId)
        {
            appointment = await Visible(ownerId, admin, false).SingleOrDefaultAsync(a => a.Id == appointmentId)
                ?? throw new RuleException("Randevu bulunamadı.", 404);
            if (appointment.Status != AppointmentStatus.Bekliyor)
                throw new RuleException("Yalnızca bekleyen randevular düzenlenebilir.", 409);
        }
        var petOwner = admin && appointment is not null ? appointment.Pet.OwnerId : ownerId;
        var pet = await db.Pets.SingleOrDefaultAsync(p => p.Id == input.PetId && p.OwnerId == petOwner)
            ?? throw new RuleException("Evcil hayvan bulunamadı.", 404);
        var service = await db.Services.SingleOrDefaultAsync(s => s.Id == input.ServiceId && s.Active)
            ?? throw new RuleException("Hizmet bulunamadı.", 404);
        var available = await SlotsAsync(service.Id, DateOnly.FromDateTime(starts), id);
        var slot = available.SingleOrDefault(s => s.VeterinarianId == input.VeterinarianId && s.StartsAt == starts)
            ?? throw new RuleException("Hekim bu saat için uygun değil. Başka bir saat seçin.", 409);
        if (await Blocking.AnyAsync(a => a.Id != id && a.PetId == pet.Id &&
            a.StartsAt < slot.EndsAt && a.EndsAt > slot.StartsAt))
            throw new RuleException("Bu hayvanın aynı saatlerde başka bir randevusu var.", 409);
        if (appointment is null)
        {
            appointment = new Appointment();
            db.Appointments.Add(appointment);
        }
        appointment.Pet = pet;
        appointment.Veterinarian = await db.Veterinarians.SingleAsync(v => v.Id == slot.VeterinarianId);
        appointment.ClinicService = service;
        appointment.StartsAt = slot.StartsAt;
        appointment.EndsAt = slot.EndsAt;
        appointment.DurationMinutes = service.DurationMinutes;
        appointment.Price = service.Price;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Dto(appointment);
    }

    public async Task UpdateStatusAsync(string userId, bool admin, int id, AppointmentStatus status, string? note)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var appointment = await Visible(userId, admin, true).SingleOrDefaultAsync(a => a.Id == id)
            ?? throw new RuleException("Randevu bulunamadı.", 404);
        if (note?.Length > 2000) throw new RuleException("Muayene notu en fazla 2000 karakter olabilir.");
        switch (appointment.Status, status)
        {
            case (AppointmentStatus.Bekliyor, AppointmentStatus.Onaylandı):
            case (AppointmentStatus.Bekliyor, AppointmentStatus.Reddedildi):
                break;
            case (AppointmentStatus.Onaylandı, AppointmentStatus.Tamamlandı) when appointment.StartsAt <= ClinicClock.Now:
            case (AppointmentStatus.Tamamlandı, AppointmentStatus.Tamamlandı):
                appointment.ExaminationNote = note?.Trim();
                break;
            default:
                throw new RuleException("Bu randevu için seçilen durum değişikliği yapılamaz.", 409);
        }
        appointment.Status = status;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task DeleteAsync(string userId, bool admin, int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var item = await Visible(userId, admin, false).SingleOrDefaultAsync(a => a.Id == id)
            ?? throw new RuleException("Randevu bulunamadı.", 404);
        if (!admin && item.Status is not (AppointmentStatus.Bekliyor or AppointmentStatus.Reddedildi))
            throw new RuleException("Bu randevuyu yalnızca yönetici silebilir.", 409);
        db.Appointments.Remove(item);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public static AppointmentDto Dto(Appointment a) => new(a.Id, a.Pet.Name, a.ClinicService.Name,
        a.Veterinarian.Name, a.StartsAt, a.EndsAt, a.DurationMinutes, a.Price, a.Status.ToString());
}
