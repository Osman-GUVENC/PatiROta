using System.ComponentModel.DataAnnotations;

namespace PatiRota;

public sealed class LoginInput
{
    [Required, EmailAddress, Display(Name = "E-posta")] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), Display(Name = "Şifre")] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public sealed class RegisterInput
{
    [Required, EmailAddress, StringLength(150), Display(Name = "E-posta")] public string Email { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password), Display(Name = "Şifre")] public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), DataType(DataType.Password), Display(Name = "Şifre tekrar")] public string ConfirmPassword { get; set; } = "";
}

public sealed class BookingInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Hayvan seçin.")] public int PetId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçin.")] public int ServiceId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Hekim ve saat seçin.")] public int VeterinarianId { get; set; }
    [Required(ErrorMessage = "Hekim ve saat seçin.")] public DateTime? StartsAt { get; set; }
}

public sealed record SlotDto(int VeterinarianId, string Veterinarian, DateTime StartsAt, DateTime EndsAt);
public sealed record VeterinarianDto(int Id, string Ad, string Uzmanlik);
public sealed record VaccineDto(string Name, DateOnly AppliedOn, DateOnly? NextDoseOn, bool Upcoming);
public sealed record AppointmentDto(int Id, string Pet, string Service, string Veterinarian, DateTime StartsAt, DateTime EndsAt, int DurationMinutes, decimal Price, string Status);
public sealed record ReportRow(string Name, int Count, decimal Revenue);
public sealed record ClinicHome(ClinicSettings Clinic, List<ClinicService> Services, List<Veterinarian> Veterinarians);
public sealed class RuleException(string message, int status = 400) : Exception(message)
{
    public int Status { get; } = status;
}
