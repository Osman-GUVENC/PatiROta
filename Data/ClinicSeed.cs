using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace PatiRota;

public static class ClinicSeed
{
    public static async Task Run(IServiceProvider services, IConfiguration config, bool development)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        var db = services.GetRequiredService<ClinicDb>();
        foreach (var name in new[] { Roles.Admin, Roles.Vet, Roles.Member })
            if (!await roles.RoleExistsAsync(name)) Check(await roles.CreateAsync(new IdentityRole(name)));

        var adminEmail = config["Admin:Email"];
        var adminPassword = config["Admin:Password"];
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
            await Account(adminEmail, adminPassword, Roles.Admin);

        var demo = config["Demo:Password"];
        if (!development || string.IsNullOrWhiteSpace(demo)) return;
        const string demoVetName = "Prof. Dr. Osman GÜVENÇ";
        var vet = await Account("hekim@patirota.test", demo, Roles.Vet);
        var member = await Account("uye@patirota.test", demo, Roles.Member);

        if (!await db.Services.AnyAsync())
        {
            db.Services.AddRange(
                new ClinicService { Name = "Genel muayene", Description = "Rutin sağlık kontrolü ve fiziksel muayene.", DurationMinutes = 30, Price = 700 },
                new ClinicService { Name = "Aşı uygulaması", Description = "Planlı aşı dozu ve aşı geçmişinin güncellenmesi.", DurationMinutes = 15, Price = 550 },
                new ClinicService { Name = "Diş kontrolü", Description = "Ağız ve diş sağlığının değerlendirilmesi.", DurationMinutes = 45, Price = 900 });
            await db.SaveChangesAsync();
        }
        var existingVet = await db.Veterinarians.SingleOrDefaultAsync(v => v.UserId == vet.Id);
        if (existingVet is null)
        {
            var physician = new Veterinarian { UserId = vet.Id, Name = demoVetName,
                Specialty = "Küçük hayvan sağlığı", Services = await db.Services.ToListAsync() };
            db.Veterinarians.Add(physician);
            foreach (var day in Enum.GetValues<DayOfWeek>().Where(d => d != DayOfWeek.Sunday))
                db.Shifts.Add(new Shift { Veterinarian = physician, Day = day, From = new(9, 0), Until = new(17, 0) });
        }
        else if (existingVet.Name == "Dr. Deniz Aras")
        {
            existingVet.Name = demoVetName;
        }
        if (!await db.Pets.AnyAsync(p => p.OwnerId == member.Id))
        {
            var pet = new Pet { OwnerId = member.Id, Name = "Pamuk", Species = "Kedi", Breed = "Tekir",
                BirthDate = ClinicClock.Today.AddYears(-2), WeightKg = 4.2m };
            db.Pets.Add(pet);
            db.Vaccines.Add(new Vaccine { Pet = pet, Name = "Karma aşı", AppliedOn = ClinicClock.Today.AddMonths(-11),
                NextDoseOn = ClinicClock.Today.AddDays(21) });
        }
        await db.SaveChangesAsync();

        async Task<IdentityUser> Account(string email, string password, string role)
        {
            var user = await users.FindByEmailAsync(email);
            if (user is not null)
            {
                if (!await users.IsInRoleAsync(user, role))
                    throw new InvalidOperationException($"Önceden kayıtlı {email} hesabının rolünü kontrol edin.");
                return user;
            }
            user = new IdentityUser { Email = email, UserName = email, EmailConfirmed = true, LockoutEnabled = true };
            Check(await users.CreateAsync(user, password));
            Check(await users.AddToRoleAsync(user, role));
            return user;
        }
    }

    public static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new RuleException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
