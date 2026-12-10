using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PatiRota;

[Authorize(Roles = Roles.Admin), Route("yonetim")]
public sealed class AdminController(ClinicDb db, UserManager<IdentityUser> users)
    : ClinicControllerBase(db)
{
    private const string Root = "/yonetim";
    private const string ServicesPath = Root + "/hizmetler";
    private const string VetsPath = Root + "/hekimler";
    private const string ShiftsPath = Root + "/saatler";

    [HttpGet("")]
    public async Task<IActionResult> Index() => View(new AdminSummary(await Db.Appointments.CountAsync(),
        await Db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Bekliyor),
        await Db.Pets.CountAsync(), await Db.Veterinarians.CountAsync()));

    [HttpGet("rapor")] public IActionResult Report() => View();

    [HttpGet("klinik")]
    public async Task<IActionResult> Clinic() => ClinicForm(await Db.Clinic.SingleAsync());

    [HttpPost("klinik")]
    public async Task<IActionResult> Clinic([Bind("Name,Address,Opens,Closes,SundayOpen")] ClinicSettings input)
    {
        if (input.Opens >= input.Closes) ModelState.AddModelError("", "Kapanış saati açılıştan sonra olmalıdır.");
        if (!ModelState.IsValid) return ClinicForm(input);
        var clinic = await Db.Clinic.SingleAsync();
        clinic.Name = input.Name;
        clinic.Address = input.Address;
        clinic.Opens = input.Opens;
        clinic.Closes = input.Closes;
        clinic.SundayOpen = input.SundayOpen;
        await Db.SaveChangesAsync();
        return Saved(Root);
    }

    private IActionResult ClinicForm(ClinicSettings c) => Form(new("Klinik bilgileri", Root,
    [
        new("Name", "Klinik adı", c.Name, Max: "100"),
        new("Address", "Adres", c.Address, Max: "120"),
        new("Opens", "Açılış", c.Opens.ToString("HH:mm"), "time"),
        new("Closes", "Kapanış", c.Closes.ToString("HH:mm"), "time"),
        new("SundayOpen", "Pazar günü açık", c.SundayOpen.ToString(), "checkbox", false)
    ]));

    [HttpGet("hizmetler")]
    public async Task<IActionResult> Services() => Table(new("Hizmetler", ["Ad", "Süre", "Ücret", "Durum"],
        (await Db.Services.OrderBy(s => s.Name).ToListAsync()).Select(s => new TableRow(
            [s.Name, $"{s.DurationMinutes} dk", $"{s.Price:N2} ₺", s.Active ? "Aktif" : "Kapalı"],
            $"{ServicesPath}/{s.Id}", $"{ServicesPath}/{s.Id}/sil")).ToList(), ServicesPath + "/yeni", "Hizmet ekle", Root));

    [HttpGet("hizmetler/yeni"), HttpGet("hizmetler/{id:int}")]
    public async Task<IActionResult> Service(int? id)
    {
        var item = id is null ? new ClinicService { DurationMinutes = 30 } : await Db.Services.FindAsync(id);
        return item is null ? NotFound() : ServiceForm(item, id);
    }

    [HttpPost("hizmetler/yeni"), HttpPost("hizmetler/{id:int}")]
    public async Task<IActionResult> Service(int? id, [Bind("Name,Description,DurationMinutes,Price,Active")] ClinicService input)
    {
        if (!ModelState.IsValid) return ServiceForm(input, id);
        var item = id is null ? new ClinicService() : await Db.Services.FindAsync(id);
        if (item is null) return NotFound();
        item.Name = input.Name;
        item.Description = input.Description;
        item.DurationMinutes = input.DurationMinutes;
        item.Price = input.Price;
        item.Active = input.Active;
        if (id is null) Db.Add(item);
        await Db.SaveChangesAsync();
        return Saved(ServicesPath);
    }

    [HttpPost("hizmetler/{id:int}/sil")]
    public async Task<IActionResult> DeleteService(int id) =>
        await Db.Services.FindAsync(id) is { } item ? await Remove(item, ServicesPath) : NotFound();

    private IActionResult ServiceForm(ClinicService s, int? id) => Form(new(id.HasValue ? "Hizmeti düzenle" : "Hizmet ekle", ServicesPath,
    [
        new("Name", "Hizmet adı", s.Name, Max: "80"),
        new("Description", "Açıklama", s.Description, "textarea", Max: "300"),
        new("DurationMinutes", "Süre (dk)", s.DurationMinutes.ToString(), "number", Min: "5", Max: "480"),
        new("Price", "Ücret (₺)", s.Price.ToString("0.##"), "decimal", Min: "0", Max: "100000"),
        new("Active", "Randevuya açık", s.Active.ToString(), "checkbox", false)
    ]));

    [HttpGet("hekimler")]
    public async Task<IActionResult> Vets() => Table(new("Veteriner hekimler", ["Ad", "Uzmanlık", "Hizmetler"],
        (await Db.Veterinarians.Include(v => v.Services).OrderBy(v => v.Name).ToListAsync())
            .Select(v => new TableRow([v.Name, v.Specialty, string.Join(", ", v.Services.Select(s => s.Name))],
                $"{VetsPath}/{v.Id}", $"{VetsPath}/{v.Id}/sil")).ToList(), VetsPath + "/yeni", "Hekim ekle", Root));

    [HttpGet("hekimler/yeni"), HttpGet("hekimler/{id:int}")]
    public async Task<IActionResult> VetProfile(int? id)
    {
        if (id is null) return await VetForm(new VetInput(), null);
        var current = await Db.Veterinarians.Include(v => v.Services).Include(v => v.User)
            .SingleOrDefaultAsync(v => v.Id == id);
        return current is null ? NotFound() : await VetForm(new VetInput { Name = current.Name,
            Specialty = current.Specialty, Email = current.User.Email, ServiceIds = current.Services.Select(s => s.Id).ToArray() }, id);
    }

    [HttpPost("hekimler/yeni"), HttpPost("hekimler/{id:int}")]
    public async Task<IActionResult> VetProfile(int? id, VetInput input)
    {
        if (id is null && (string.IsNullOrWhiteSpace(input.Email) || string.IsNullOrWhiteSpace(input.Password)))
            ModelState.AddModelError("", "Yeni hekim için e-posta ve en az 8 karakterli şifre gereklidir.");
        var selected = await Db.Services.Where(s => input.ServiceIds.Contains(s.Id)).ToListAsync();
        if (selected.Count != input.ServiceIds.Distinct().Count()) ModelState.AddModelError("", "Hizmet seçimini kontrol edin.");
        if (!ModelState.IsValid) return await VetForm(input, id);

        await using var transaction = await Db.Database.BeginTransactionAsync();
        var item = id is null ? new Veterinarian() : await Db.Veterinarians.Include(v => v.Services).SingleOrDefaultAsync(v => v.Id == id);
        if (item is null) return NotFound();
        if (id is null)
        {
            var user = new IdentityUser { Email = input.Email, UserName = input.Email };
            var result = await users.CreateAsync(user, input.Password!);
            if (result.Succeeded) result = await users.AddToRoleAsync(user, Roles.Vet);
            if (!result.Succeeded)
            {
                ModelState.AddModelError("", "Hekim hesabı oluşturulamadı. E-posta adresinin kullanımda olup olmadığını kontrol edin.");
                await transaction.RollbackAsync();
                return await VetForm(input, id);
            }
            item.UserId = user.Id;
            Db.Veterinarians.Add(item);
        }
        item.Name = input.Name;
        item.Specialty = input.Specialty;
        item.Services = selected;
        await Db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Saved(VetsPath);
    }

    [HttpPost("hekimler/{id:int}/sil")]
    public async Task<IActionResult> DeleteVet(int id)
    {
        var item = await Db.Veterinarians.Include(v => v.User).SingleOrDefaultAsync(v => v.Id == id);
        if (item is null) return NotFound();
        await using var transaction = await Db.Database.BeginTransactionAsync();
        Db.Veterinarians.Remove(item);
        try
        {
            await Db.SaveChangesAsync();
            ClinicSeed.Check(await users.DeleteAsync(item.User));
            await transaction.CommitAsync();
            return Saved(VetsPath);
        }
        catch (DbUpdateException) { TempData["Error"] = "Randevusu bulunan hekim silinemiyor."; }
        catch (RuleException error) { TempData["Error"] = error.Message; }
        return LocalRedirect(VetsPath);
    }

    private async Task<IActionResult> VetForm(VetInput v, int? id)
    {
        var options = await Db.Services.OrderBy(s => s.Name).ToListAsync();
        var fields = new List<Field> { new("Name", "Adı soyadı", v.Name, Max: "80"),
            new("Specialty", "Uzmanlık", v.Specialty, Max: "180") };
        if (id is null)
        {
            fields.Add(new("Email", "Hekimin giriş e-postası", v.Email ?? "", "email", Max: "150"));
            fields.Add(new("Password", "İlk şifre", Type: "password", Min: "8", Max: "100"));
        }
        fields.Add(new("ServiceIds", "Verebildiği hizmetler", Type: "checklist", Required: false,
            Choices: options.Select(s => new Choice(s.Id.ToString(), s.Name)).ToList(),
            Selected: v.ServiceIds.Select(i => i.ToString()).ToList()));
        return Form(new(id.HasValue ? "Hekimi düzenle" : "Hekim ekle", VetsPath, fields,
            id.HasValue ? $"Giriş e-postası: {v.Email}" : null));
    }

    [HttpGet("saatler")]
    public async Task<IActionResult> Shifts() => Table(new("Hekim müsaitliği", ["Hekim", "Gün", "Başlangıç", "Bitiş"],
        (await Db.Shifts.Include(s => s.Veterinarian).OrderBy(s => s.Veterinarian.Name).ThenBy(s => s.Day)
            .ThenBy(s => s.From).ToListAsync()).Select(s => new TableRow(
                [s.Veterinarian.Name, ClinicClock.DayName(s.Day), s.From.ToString("HH:mm"), s.Until.ToString("HH:mm")],
                $"{ShiftsPath}/{s.Id}", $"{ShiftsPath}/{s.Id}/sil")).ToList(), ShiftsPath + "/yeni", "Saat ekle", Root));

    [HttpGet("saatler/yeni"), HttpGet("saatler/{id:int}")]
    public async Task<IActionResult> Shift(int? id)
    {
        var current = id is null ? new Shift { Day = DayOfWeek.Monday, From = new(9, 0), Until = new(17, 0) }
            : await Db.Shifts.FindAsync(id);
        return current is null ? NotFound() : await ShiftForm(current, id);
    }

    [HttpPost("saatler/yeni"), HttpPost("saatler/{id:int}")]
    public async Task<IActionResult> Shift(int? id, [Bind("VeterinarianId,Day,From,Until")] Shift input)
    {
        if (!Enum.IsDefined(input.Day) || input.From >= input.Until) ModelState.AddModelError("", "Gün ve saat aralığını kontrol edin.");
        await using var transaction = await Db.Database.BeginTransactionAsync();
        if (!await Db.Veterinarians.AnyAsync(v => v.Id == input.VeterinarianId)) ModelState.AddModelError("", "Hekim seçin.");
        if (await Db.Shifts.AnyAsync(s => s.Id != id && s.VeterinarianId == input.VeterinarianId &&
            s.Day == input.Day && s.From < input.Until && s.Until > input.From))
            ModelState.AddModelError("", "Hekimin bu gün için çakışan bir saat aralığı var.");
        if (!ModelState.IsValid) return await ShiftForm(input, id);
        var item = id is null ? new Shift() : await Db.Shifts.FindAsync(id);
        if (item is null) return NotFound();
        item.VeterinarianId = input.VeterinarianId;
        item.Day = input.Day;
        item.From = input.From;
        item.Until = input.Until;
        if (id is null) Db.Add(item);
        await Db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Saved(ShiftsPath);
    }

    [HttpPost("saatler/{id:int}/sil")]
    public async Task<IActionResult> DeleteShift(int id) =>
        await Db.Shifts.FindAsync(id) is { } item ? await Remove(item, ShiftsPath) : NotFound();

    private async Task<IActionResult> ShiftForm(Shift s, int? id) => Form(new(id.HasValue ? "Saati düzenle" : "Saat ekle", ShiftsPath,
    [
        new("VeterinarianId", "Hekim", s.VeterinarianId.ToString(), "select",
            Choices: (await Db.Veterinarians.OrderBy(v => v.Name).ToListAsync()).Select(v => new Choice(v.Id.ToString(), v.Name)).ToList()),
        new("Day", "Gün", ((int)s.Day).ToString(), "select", Choices: Enum.GetValues<DayOfWeek>()
            .OrderBy(day => day == DayOfWeek.Sunday ? 7 : (int)day)
            .Select(day => new Choice(((int)day).ToString(), ClinicClock.DayName(day))).ToList()),
        new("From", "Başlangıç", s.From.ToString("HH:mm"), "time"),
        new("Until", "Bitiş", s.Until.ToString("HH:mm"), "time")
    ]));
}
