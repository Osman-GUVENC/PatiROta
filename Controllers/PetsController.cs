using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PatiRota;

[Authorize, Route("hayvanlar")]
public sealed class PetsController(ClinicDb db, RecordService records, BookingService bookings, UserManager<IdentityUser> users) : ClinicControllerBase(db)
{
    private const string Root = "/hayvanlar";
    private IQueryable<Pet> Visible => records.Pets(UserId, Admin, Vet);

    [HttpGet("")]
    public async Task<IActionResult> Index() => View(await Visible.Include(p => p.Owner).OrderBy(p => p.Name).ToListAsync());

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var pet = await Visible.SingleOrDefaultAsync(p => p.Id == id);
        if (pet is null) return NotFound();
        return View(new PetDetail(pet, await Db.Vaccines.Where(v => v.PetId == id).OrderByDescending(v => v.AppliedOn).ToListAsync(),
            await bookings.Visible(UserId, Admin, Vet).Where(a => a.PetId == id).OrderByDescending(a => a.StartsAt).ToListAsync(),
            Admin || Vet));
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Member)]
    [HttpGet("yeni"), HttpGet("{id:int}/duzenle")]
    public async Task<IActionResult> Edit(int? id)
    {
        var pet = id is null ? new Pet { BirthDate = ClinicClock.Today } : await Visible.SingleOrDefaultAsync(p => p.Id == id);
        return pet is null ? NotFound() : await PetForm(pet, id);
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Member)]
    [HttpPost("yeni"), HttpPost("{id:int}/duzenle")]
    public async Task<IActionResult> Edit(int? id, [Bind("OwnerId,Name,Species,Breed,BirthDate,WeightKg")] Pet input)
    {
        if (input.BirthDate < new DateOnly(1900, 1, 1) || input.BirthDate > ClinicClock.Today)
            ModelState.AddModelError("", "Geçerli bir doğum tarihi girin.");
        var pet = id is null ? new Pet { OwnerId = UserId } : await Visible.SingleOrDefaultAsync(p => p.Id == id);
        if (pet is null) return NotFound();
        if (id is null && Admin)
        {
            var owner = string.IsNullOrWhiteSpace(input.OwnerId) ? null : await users.FindByIdAsync(input.OwnerId);
            if (owner is null || !await users.IsInRoleAsync(owner, Roles.Member))
                ModelState.AddModelError("", "Bir hayvan sahibi seçin.");
            else pet.OwnerId = owner.Id;
        }
        if (!ModelState.IsValid) return await PetForm(input, id);
        pet.Name = input.Name;
        pet.Species = input.Species;
        pet.Breed = input.Breed;
        pet.BirthDate = input.BirthDate;
        pet.WeightKg = input.WeightKg;
        if (id is null) Db.Add(pet);
        await Db.SaveChangesAsync();
        return Saved($"{Root}/{pet.Id}");
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Member), HttpPost("{id:int}/sil")]
    public async Task<IActionResult> Delete(int id) =>
        await Visible.SingleOrDefaultAsync(p => p.Id == id) is { } item ? await Remove(item, Root) : NotFound();

    private async Task<IActionResult> PetForm(Pet p, int? id)
    {
        var fields = new List<Field>();
        if (Admin && id is null)
        {
            var owners = await users.GetUsersInRoleAsync(Roles.Member);
            fields.Add(new("OwnerId", "Hayvan sahibi", p.OwnerId, "select",
                Choices: owners.OrderBy(u => u.Email).Select(u => new Choice(u.Id, u.Email ?? u.Id)).ToList()));
        }
        fields.AddRange([
            new("Name", "Adı", p.Name, Max: "60"),
            new("Species", "Türü", p.Species, Max: "40"),
            new("Breed", "Irkı", p.Breed, Max: "60"),
            new("BirthDate", "Doğum tarihi", p.BirthDate.ToString("yyyy-MM-dd"), "date",
                Min: "1900-01-01", Max: ClinicClock.Today.ToString("yyyy-MM-dd")),
            new("WeightKg", "Kilo (kg)", p.WeightKg.ToString("0.##"), "decimal", Min: "0.01", Max: "1000")
        ]);
        return Form(new(id.HasValue ? "Evcil hayvanı düzenle" : "Evcil hayvan ekle",
            id is null ? Root : $"{Root}/{id}", fields));
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Vet)]
    [HttpGet("{petId:int}/asilar/yeni"), HttpGet("{petId:int}/asilar/{id:int}")]
    public async Task<IActionResult> Vaccine(int petId, int? id)
    {
        if (!await Visible.AnyAsync(p => p.Id == petId)) return NotFound();
        var item = id is null ? new Vaccine { AppliedOn = ClinicClock.Today } :
            await Db.Vaccines.SingleOrDefaultAsync(v => v.Id == id && v.PetId == petId);
        return item is null ? NotFound() : VaccineForm(item, petId, id);
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Vet)]
    [HttpPost("{petId:int}/asilar/yeni"), HttpPost("{petId:int}/asilar/{id:int}")]
    public async Task<IActionResult> Vaccine(int petId, int? id, [Bind("Name,AppliedOn,NextDoseOn")] Vaccine input)
    {
        if (!await Visible.AnyAsync(p => p.Id == petId)) return NotFound();
        if (input.AppliedOn < new DateOnly(1900, 1, 1) || input.AppliedOn > ClinicClock.Today || input.NextDoseOn <= input.AppliedOn)
            ModelState.AddModelError("", "Uygulama tarihi bugün veya öncesi, sonraki doz uygulamadan sonra olmalıdır.");
        if (!ModelState.IsValid) return VaccineForm(input, petId, id);
        var item = id is null ? new Vaccine { PetId = petId } :
            await Db.Vaccines.SingleOrDefaultAsync(v => v.Id == id && v.PetId == petId);
        if (item is null) return NotFound();
        item.Name = input.Name;
        item.AppliedOn = input.AppliedOn;
        item.NextDoseOn = input.NextDoseOn;
        if (id is null) Db.Add(item);
        await Db.SaveChangesAsync();
        return Saved($"{Root}/{petId}");
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Vet), HttpPost("{petId:int}/asilar/{id:int}/sil")]
    public async Task<IActionResult> DeleteVaccine(int petId, int id)
    {
        if (!await Visible.AnyAsync(p => p.Id == petId)) return NotFound();
        var item = await Db.Vaccines.SingleOrDefaultAsync(v => v.PetId == petId && v.Id == id);
        return item is null ? NotFound() : await Remove(item, $"{Root}/{petId}");
    }

    private IActionResult VaccineForm(Vaccine v, int petId, int? id) => Form(new(
        id.HasValue ? "Aşı kaydını düzenle" : "Aşı kaydı ekle", $"{Root}/{petId}",
        [
            new("Name", "Aşı adı", v.Name, Max: "80"),
            new("AppliedOn", "Uygulandığı tarih", v.AppliedOn.ToString("yyyy-MM-dd"), "date",
                Min: "1900-01-01", Max: ClinicClock.Today.ToString("yyyy-MM-dd")),
            new("NextDoseOn", "Sonraki doz", v.NextDoseOn?.ToString("yyyy-MM-dd") ?? "", "date", false)
        ]));
}
