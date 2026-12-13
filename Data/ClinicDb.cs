using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace PatiRota;

public sealed class ClinicDb(DbContextOptions<ClinicDb> options) : IdentityDbContext(options)
{
    public DbSet<ClinicSettings> Clinic => Set<ClinicSettings>();
    public DbSet<ClinicService> Services => Set<ClinicService>();
    public DbSet<Veterinarian> Veterinarians => Set<Veterinarian>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<Vaccine> Vaccines => Set<Vaccine>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<AccessToken> AccessTokens => Set<AccessToken>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<ClinicSettings>().HasData(new ClinicSettings());
        model.Entity<Veterinarian>().HasMany(v => v.Services).WithMany();
        model.Entity<Veterinarian>().HasIndex(v => v.UserId).IsUnique();
        model.Entity<Veterinarian>().HasOne(v => v.User).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<Pet>().HasOne(p => p.Owner).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<Vaccine>().HasOne(v => v.Pet).WithMany().OnDelete(DeleteBehavior.Cascade);
        model.Entity<Appointment>().HasOne(a => a.Pet).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<Appointment>().HasOne(a => a.Veterinarian).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<Appointment>().HasOne(a => a.ClinicService).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<Appointment>().HasIndex(a => new { a.VeterinarianId, a.StartsAt });
        model.Entity<Appointment>().HasIndex(a => new { a.PetId, a.StartsAt });
        model.Entity<AccessToken>().HasKey(t => t.UserId);
        model.Entity<AccessToken>().HasOne(t => t.User).WithOne().HasForeignKey<AccessToken>(t => t.UserId);
        model.Entity<AccessToken>().HasIndex(t => t.Hash).IsUnique();
    }
}
