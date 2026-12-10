using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace PatiRota;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Vet = "Veteriner";
    public const string Member = "Üye";
}

public enum AppointmentStatus { Bekliyor, Onaylandı, Reddedildi, Tamamlandı }

public class ClinicSettings
{
    public int Id { get; set; } = 1;
    [Required, StringLength(100)] public string Name { get; set; } = "PatiRota Veteriner Kliniği";
    [Required, StringLength(120)] public string Address { get; set; } = "Sakarya";
    public TimeOnly Opens { get; set; } = new(9, 0);
    public TimeOnly Closes { get; set; } = new(18, 0);
    public bool SundayOpen { get; set; }
}

public class ClinicService
{
    public int Id { get; set; }
    [Required, StringLength(80)] public string Name { get; set; } = "";
    [Required, StringLength(300)] public string Description { get; set; } = "";
    [Range(5, 480)] public int DurationMinutes { get; set; }
    [Range(0, 100000)] public decimal Price { get; set; }
    public bool Active { get; set; } = true;
}

public class Veterinarian
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public IdentityUser User { get; set; } = null!;
    [Required, StringLength(80)] public string Name { get; set; } = "";
    [Required, StringLength(180)] public string Specialty { get; set; } = "";
    public List<ClinicService> Services { get; set; } = [];
}

public class Shift
{
    public int Id { get; set; }
    public int VeterinarianId { get; set; }
    public Veterinarian Veterinarian { get; set; } = null!;
    public DayOfWeek Day { get; set; }
    public TimeOnly From { get; set; }
    public TimeOnly Until { get; set; }
}

public class Pet
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public IdentityUser Owner { get; set; } = null!;
    [Required, StringLength(60)] public string Name { get; set; } = "";
    [Required, StringLength(40)] public string Species { get; set; } = "";
    [Required, StringLength(60)] public string Breed { get; set; } = "";
    public DateOnly BirthDate { get; set; }
    [Range(0.01, 1000)] public decimal WeightKg { get; set; }
}

public class Vaccine
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public Pet Pet { get; set; } = null!;
    [Required, StringLength(80)] public string Name { get; set; } = "";
    public DateOnly AppliedOn { get; set; }
    public DateOnly? NextDoseOn { get; set; }
}

public class Appointment
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public Pet Pet { get; set; } = null!;
    public int VeterinarianId { get; set; }
    public Veterinarian Veterinarian { get; set; } = null!;
    public int ClinicServiceId { get; set; }
    public ClinicService ClinicService { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public AppointmentStatus Status { get; set; }
    [StringLength(2000)] public string? ExaminationNote { get; set; }
}

public class AccessToken
{
    public string UserId { get; set; } = "";
    public IdentityUser User { get; set; } = null!;
    public string Hash { get; set; } = "";
    public DateTime ExpiresUtc { get; set; }
}
