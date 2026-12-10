namespace PatiRota;

public sealed record Choice(string Value, string Label);
public sealed record Field(string Name, string Label, string Value = "", string Type = "text",
    bool Required = true, string? Min = null, string? Max = null, IReadOnlyList<Choice>? Choices = null,
    IReadOnlyList<string>? Selected = null);
public sealed record EditPage(string Title, string BackUrl, IReadOnlyList<Field> Fields, string? Hint = null);
public sealed record TableRow(string[] Cells, string? EditUrl, string? DeleteUrl);
public sealed record TablePage(string Title, string[] Columns, IReadOnlyList<TableRow> Rows,
    string? AddUrl = null, string? AddText = null, string? BackUrl = null, string? Hint = null);
public sealed record AdminSummary(int Appointments, int Waiting, int Pets, int Vets);
public sealed record PetDetail(Pet Pet, List<Vaccine> Vaccines, List<Appointment> Appointments, bool CanManageVaccines);

public sealed class VetInput
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(80)]
    public string Name { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(180)]
    public string Specialty { get; set; } = "";
    [System.ComponentModel.DataAnnotations.EmailAddress, System.ComponentModel.DataAnnotations.StringLength(150)]
    public string? Email { get; set; }
    [System.ComponentModel.DataAnnotations.StringLength(100, MinimumLength = 8)]
    public string? Password { get; set; }
    public int[] ServiceIds { get; set; } = [];
}
