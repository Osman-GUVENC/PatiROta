using System.ComponentModel;
using System.Security.Claims;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace PatiRota;

[McpServerToolType]
public static class ClinicTools
{
    [McpServerTool(Name = "uygun_saatler"), Description("İstenen hizmet için uygun hekimleri ve saatleri listeler. Tarih YYYY-MM-DD biçimindedir.")]
    public static async Task<List<SlotDto>> Available(BookingService bookings, int hizmetId, DateOnly tarih)
    {
        try { return await bookings.SlotsAsync(hizmetId, tarih); }
        catch (RuleException error) { throw new McpException(error.Message); }
    }

    [McpServerTool(Name = "asi_takvimi"), Description("Üyeye ait hayvanın aşı geçmişini ve sonraki dozlarını getirir. Hayvan adı veya numarası girilir.")]
    public static async Task<List<VaccineDto>> Vaccines(RecordService records, IHttpContextAccessor context,
        string? hayvanAdi = null, int? hayvanId = null)
    {
        try
        {
            var owner = Owner(context);
            return hayvanId is { } id
                ? await records.VaccineHistoryAsync(records.Pets(owner, false, false), id)
                : await records.VaccineHistoryAsync(owner, hayvanAdi ?? "");
        }
        catch (RuleException error) { throw new McpException(error.Message); }
    }

    [McpServerTool(Name = "randevu_olustur", ReadOnly = false), Description("Üyenin kendi hayvanı için bekleyen randevu oluşturur. Başlangıç Türkiye saati, YYYY-MM-DDTHH:mm:ss biçiminde olmalıdır.")]
    public static async Task<AppointmentDto> Book(BookingService bookings, IHttpContextAccessor context,
        int hayvanId, int hizmetId, int hekimId, DateTime baslangic)
    {
        try
        {
            return await bookings.SaveAsync(Owner(context), new BookingInput
                { PetId = hayvanId, ServiceId = hizmetId, VeterinarianId = hekimId, StartsAt = baslangic });
        }
        catch (RuleException error) { throw new McpException(error.Message); }
    }

    private static string Owner(IHttpContextAccessor context) =>
        context.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new McpException("Oturum gerekli.");
}
