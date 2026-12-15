using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using PatiRota;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders().AddConsole();
builder.Services.AddControllersWithViews(options => { options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true; options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()); });
builder.Services.AddDbContext<ClinicDb>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Clinic")));
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 3;
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
}).AddEntityFrameworkStores<ClinicDb>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/hesap/giris";
    options.AccessDeniedPath = "/hesap/yasak";
});
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, ClinicTokenHandler>("ClinicToken", null);
builder.Services.AddAuthorization(options => options.AddPolicy("McpMember", policy =>
    policy.AddAuthenticationSchemes("ClinicToken").RequireRole(Roles.Member)));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<RecordService>();
builder.Services.AddMcpServer(options =>
    options.ServerInfo = new() { Name = "PatiROta", Version = "1.0.0" })
    .WithHttpTransport(options => options.Stateless = true)
    .WithToolsFromAssembly();

var app = builder.Build();
var tr = CultureInfo.GetCultureInfo("tr-TR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new(tr),
    SupportedCultures = [tr],
    SupportedUICultures = [tr]
});
if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/hata");
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api") && !context.Request.Path.StartsWithSegments("/mcp"),
    branch => branch.UseStatusCodePagesWithReExecute("/hata/{0}"));
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapMcp("/mcp").RequireAuthorization("McpMember");
app.MapControllers();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<ClinicDb>().Database.MigrateAsync();
    await ClinicSeed.Run(scope.ServiceProvider, app.Configuration, app.Environment.IsDevelopment());
}
await app.RunAsync();
