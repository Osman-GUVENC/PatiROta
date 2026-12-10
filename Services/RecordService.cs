using Microsoft.EntityFrameworkCore;

namespace PatiRota;

public sealed class RecordService(ClinicDb db)
{
    public IQueryable<Pet> Pets(string userId, bool admin, bool vet) => db.Pets.Where(p =>
        admin || (vet
            ? db.Appointments.Any(a => a.PetId == p.Id && a.Veterinarian.UserId == userId &&
                (a.Status == AppointmentStatus.Onaylandı || a.Status == AppointmentStatus.Tamamlandı))
            : p.OwnerId == userId));

    public async Task<List<VaccineDto>> VaccineHistoryAsync(IQueryable<Pet> visible, int petId)
    {
        if (!await visible.AnyAsync(p => p.Id == petId)) throw new RuleException("Evcil hayvan bulunamadı.", 404);
        var today = ClinicClock.Today;
        return await db.Vaccines.Where(v => v.PetId == petId)
            .OrderByDescending(v => v.AppliedOn).ThenBy(v => v.Name)
            .Select(v => new VaccineDto(v.Name, v.AppliedOn, v.NextDoseOn,
                v.NextDoseOn.HasValue && v.NextDoseOn.Value >= today))
            .ToListAsync();
    }

    public async Task<List<VaccineDto>> VaccineHistoryAsync(string userId, string petName)
    {
        if (string.IsNullOrWhiteSpace(petName)) throw new RuleException("Hayvan adını girin.");
        var normalized = petName.Trim().ToUpperInvariant();
        var pets = Pets(userId, false, false);
        var candidates = await pets.Select(p => new { p.Id, p.Name }).ToListAsync();
        var ids = candidates.Where(p => p.Name.ToUpperInvariant() == normalized).Select(p => p.Id).ToList();
        if (ids.Count != 1)
            throw new RuleException(ids.Count == 0 ? "Evcil hayvan bulunamadı." : "Aynı isimde birden fazla hayvan var. Araçta hayvan numarasını kullanın.");
        return await VaccineHistoryAsync(pets, ids[0]);
    }

    public async Task<List<ReportRow>> ReportAsync()
    {
        var rows = await db.Appointments.Where(a => a.Status == AppointmentStatus.Tamamlandı)
            .Select(a => new { a.ClinicServiceId, a.ClinicService.Name, a.Price }).ToListAsync();
        return rows.GroupBy(a => new { a.ClinicServiceId, a.Name })
            .Select(g => new ReportRow(g.Key.Name, g.Count(), g.Sum(a => a.Price)))
            .OrderByDescending(r => r.Revenue).ToList();
    }
}
