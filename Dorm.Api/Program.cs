using System.Text;
using Dorm.Api.Common;
using Dorm.Application.Modules.Access.Services;
using Dorm.Application.Modules.Access.Validators;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Application.Modules.Service.Services;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing;
using Dorm.Infrastructure.Modules.Service;
using Dorm.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Thieu ConnectionStrings:Default (dung user-secrets hoac bien moi truong).");
builder.Services.AddScoped<AuditSaveChangesInterceptor>();
builder.Services.AddDbContext<AppDbContext>((sp, o) =>
    o.UseNpgsql(connectionString)
     .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>()));

builder.Services.AddIdentityCore<AppUser>(o =>
    {
        o.Password.RequiredLength = 8;
        o.User.RequireUniqueEmail = true;
    })
    .AddRoles<AppRole>()
    .AddEntityFrameworkStores<AppDbContext>();

// ---- JWT ----
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.Section));
var jwt = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key thieu hoac duoi 32 ky tu (dung user-secrets hoac bien moi truong).");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = jwt.Issuer,
            ValidateAudience = true, ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",
            RoleClaimType = "role",
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IRepairService, RepairService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<ITariffService, TariffService>();
builder.Services.AddScoped<IBuildingService, BuildingService>();
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddScoped<IBedService, BedService>();
builder.Services.AddScoped<IFurnitureService, FurnitureService>();
builder.Services.AddScoped<IRegistrationService, RegistrationService>();
builder.Services.AddScoped<IResidentService, ResidentService>();
builder.Services.AddScoped<IContractService, ContractService>();
builder.Services.AddScoped<ReadingService>();
builder.Services.AddScoped<IReadingService>(sp => sp.GetRequiredService<ReadingService>());
builder.Services.AddScoped<IReadingImportService, ReadingImportService>();
builder.Services.AddScoped<IReadingExportService, ReadingExportService>();
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
// D-39: XSD nhung trong Dorm.Api; nap ngay luc khoi dong de sai ten resource / XSD loi thi app dung som
using (var xsd = typeof(Program).Assembly.GetManifestResourceStream("Dorm.Api.Schemas.UtilityReadings.xsd")
    ?? throw new InvalidOperationException("Khong tim thay resource Dorm.Api.Schemas.UtilityReadings.xsd."))
{
    builder.Services.AddSingleton(Dorm.Application.Modules.Billing.Xml.ReadingXmlSchema.Load(xsd));
}
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>();

builder.Services.AddControllers();
builder.Services.AddDormSharedKit(builder.Configuration);

var app = builder.Build();

app.UseDormSharedKit();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}
using (var scope = app.Services.CreateScope())
{
    await AccessSeed.SeedAsync(scope.ServiceProvider);
    await HousingSeed.SeedAsync(scope.ServiceProvider);
    await Dorm.Application.Modules.Billing.BillingSeed.SeedAsync(scope.ServiceProvider);
    await ServiceSeed.SeedAsync(scope.ServiceProvider);
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Health check don gian cho Azure/smoke test: 200 neu ket noi duoc DB, 503 neu khong.
app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "Healthy" })
        : Results.Json(new { status = "Unhealthy" }, statusCode: StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous()
    .ExcludeFromDescription();

app.Run();

public partial class Program;
