# PatiROta | Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- Öğrenci numarası: B241210018
- Adı soyadı: Osman GÜVENÇ
- Ders grubu: 1A
- GitHub bağlantısı: <https://github.com/Osman-GUVENC/PatiROta>

PatiROta, tek bir veteriner kliniğinde randevu, muayene ve aşı kayıtlarını yönetir. Hayvan sahibi uygun saatleri görüp randevu alır ve sağlık geçmişini inceler. Veteriner kendi randevularını yönetir, muayene notu ve aşı kaydı girer. Yönetici klinik bilgilerini, hekimleri, hizmetleri, müsaitlik saatlerini, randevuları ve raporları yönetir.

## Çalıştırma

1. [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) kurun ve terminali `PatiRota.csproj` dosyasının bulunduğu klasörde açın.
2. Aşağıdaki komutlarla ödevde istenen yerel yönetici hesabını yapılandırıp uygulamayı başlatın. Hesap için bu projeyi teslim eden öğrencinin yukarıda belirtilen numarasından oluşturulan okul e-postası kullanılır.
3. [localhost:5096](http://localhost:5096) adresini açın. Yönetim panelini incelemek için **Giriş yap** ekranında aşağıda ayarlanan e-posta ve şifreyi kullanın. Hayvan sahipleri kendi e-postalarıyla **Kayıt ol** ekranında üye olabilir.

```powershell
$projeOgrenciNumarasi = "B241210018"
dotnet user-secrets set "Admin:Email" "$projeOgrenciNumarasi@sakarya.edu.tr"
dotnet user-secrets set "Admin:Password" "sau"
dotnet run
```

Bu hesap ve şifre yerel gösterim içindir. İlk çalıştırmada EF Core migration uygulanır, `patirota.db` veritabanı ve yönetici hesabı oluşturulur. Windows'ta sonraki açılışlar için `Baslat.cmd` kullanılabilir.

İsteğe bağlı demo için ilk çalıştırmadan önce `dotnet user-secrets set "Demo:Password" "SizinBelirlediginizSifre"` komutunu çalıştırın. Uygulama geliştirme ortamında `uye@patirota.test` ve `hekim@patirota.test` hesaplarını, Pamuk adlı hayvanı, bir aşı kaydını, üç hizmeti ve müsaitlik aralıklarını ekler. İki demo hesabı da sizin belirlediğiniz parolayı kullanır. Boş veritabanıyla başlamak için `Demo:Password` ayarını atlayın ve yönetim panelinden hizmet, hekim ve müsaitlik ekleyin.

## Ekran görüntüleri

| Ana sayfa | Yönetim |
| --- | --- |
| ![PatiROta ana sayfası](docs/screenshots/ana-sayfa.png) | ![Klinik yönetim paneli](docs/screenshots/yonetim.png) |

![Randevu oluşturma ekranı](docs/screenshots/randevu.png)

## Veritabanı ve iş kuralları

```mermaid
erDiagram
    CLINIC_SETTINGS {
        int Id PK
        string Name
        string Address
        time Opens
        time Closes
        bool SundayOpen
    }
    IDENTITY_USER ||--o{ PET : sahip
    IDENTITY_USER ||--o| VETERINARIAN : hekim_hesabi
    IDENTITY_USER ||--o| ACCESS_TOKEN : MCP_anahtari
    VETERINARIAN }o--o{ CLINIC_SERVICE : verebilir
    VETERINARIAN ||--o{ SHIFT : calisir
    VETERINARIAN ||--o{ APPOINTMENT : alir
    PET ||--o{ VACCINE : asi_kaydi
    PET ||--o{ APPOINTMENT : randevusu
    CLINIC_SERVICE ||--o{ APPOINTMENT : secilen_hizmet
```

Tek klinik bilgisi ayrı bir sabit kayıttır. Identity, kullanıcı ve rol tablosunu yönetir. Hekim ve hizmet arasındaki çoktan çoğa ilişki EF Core ara tablosunda tutulur. Randevu süresi ve ücreti oluşturulduğu andaki değerleriyle saklanır.

Sistem, klinik ve hekim çalışma saatlerinin kesişiminde 15 dakikalık başlangıç seçenekleri sunar. Hizmetin bitiş saati de kontrol edilir. Bekleyen ve onaylı randevular, aynı hekim veya hayvan için çakışan bir kaydı engeller. Randevu kaydedilirken kontrol aynı veritabanı işlemi içinde tekrar yapılır. Üyeler yalnızca kendi hayvanlarına ve randevularına erişir. Veteriner, kendi randevularını ve onayladığı ya da tamamladığı muayenelerdeki hastaları görür.

## REST API

| Yöntem ve uç | Erişim | Sonuç |
| --- | --- | --- |
| `GET /api/veterinerler?hizmetId=1` | Herkese açık | Hekim listesi ve LINQ hizmet filtresi |
| `GET /api/uygun-saatler?hizmetId=1&tarih=YYYY-MM-DD` | Herkese açık | Uygun saatler |
| `GET /api/hayvanlar/1/asilar` | Kayıt üzerinde yetkili hesap | Aşı geçmişi ve sonraki dozlar |
| `GET /api/randevular/1` | Kayıt üzerinde yetkili hesap | Randevu ayrıntıları |
| `POST /api/randevular` | Üye | Bekleyen randevu; HTTP 201 ve `Location` başlığı |
| `GET /api/raporlar/hizmetler` | Yönetici | Tamamlanan randevu sayısı ve ciro |

```http
GET /api/veterinerler?hizmetId=1 HTTP/1.1
Host: localhost:5096
Accept: application/json
```

Demo verisiyle örnek HTTP 200 yanıtı:

```json
[
  { "id": 1, "ad": "Prof. Dr. Osman GÜVENÇ", "uzmanlik": "Küçük hayvan sağlığı" }
]
```

REST ve MVC aynı oturumu kullanır. JSON ile randevu oluştururken üye oturum çerezlerinin yanında randevu formundaki `__RequestVerificationToken` değerini `RequestVerificationToken` başlığı olarak gönderin. JSON alanları `petId`, `serviceId`, `veterinarianId` ve `startsAt` şeklindedir. Verilerin bulunması ve sahipliği kontrol edilir. Başarısız doğrulama HTTP 400, erişilemeyen kayıt HTTP 404, saat çakışması HTTP 409 döndürür.

## MCP

| Araç | Girdi | İşlem |
| --- | --- | --- |
| `uygun_saatler` | `hizmetId`, `tarih` | Saatleri ve uygun hekimleri listeler |
| `asi_takvimi` | `hayvanAdi` veya `hayvanId` | Üyeye ait hayvanın aşı takvimini getirir |
| `randevu_olustur` | `hayvanId`, `hizmetId`, `hekimId`, `baslangic` | Bekleyen randevu yazar |

1. Üye ile giriş yapın ve **MCP** sayfasından bir anahtar oluşturun. Anahtar sekiz saat geçerlidir. Yeni anahtar oluşturmak önceki anahtarı geçersiz kılar.
2. [MCP Inspector](https://github.com/modelcontextprotocol/inspector) gibi bir istemcide **Streamable HTTP** ve `http://localhost:5096/mcp` adresini seçin.
3. `Authorization: Bearer ANAHTAR` başlığını ekleyin. **Tools** listesinden `asi_takvimi` aracını `{"hayvanAdi":"Pamuk"}` ile çağırabilirsiniz. Randevu saatini `2027-01-04T10:15:00` biçiminde, saat dilimi takısı olmadan girin ve önce uygun saatleri sorgulayın.

MCP, MVC ve REST aynı randevu ve aşı servislerini kullanır. MCP anahtarı veritabanında özetlenerek saklanır. Uç, üye rolünü ve her kişisel kaydın sahibini doğrular.

![Yerel MCP istemcisinden alınan araç listesi ve gerçek araç çağrıları](docs/screenshots/mcp-istemci.png)

## Proje yapısı

- `Models` ve `Data` veri modeli ve Code First migration dosyalarını içerir.
- `Services` ortak iş kurallarını, MCP araçlarını ve erişim anahtarı doğrulamasını içerir.
- `Controllers` MVC ve REST giriş noktalarını içerir. `Views` Razor ekranlarını, `wwwroot` ise Bootstrap 5, jQuery ve arayüz dosyalarını içerir.
- `docs` ekran görüntülerini ve [SABİS metin şablonunu](docs/SABIS-ornek.txt) içerir.

## Teslim

README başındaki öğrenci bilgilerini ve herkese açık GitHub depo adresini doldurun. İlk commit proje açıklamasını, izleyen commit’ler gerçek geliştirme adımlarını içermelidir. Ödev bireysel teslimde 10 farklı güne yayılmış en az 10 commit istiyor. İki kişilik projede toplam 20 commit ve dengeli katkı gerekiyor. İki kişilik teslimde her öğrenci kendi SABİS dosyasını yükler. SABİS metin şablonuna öğrenci numarası, ad soyad ve GitHub adresini üç ayrı satırda yazın. Son teslim tarihini SABİS ödev ekranından kontrol edin.
