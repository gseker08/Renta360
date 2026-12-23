using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Renta360.Api.Infrastructure;
using Renta360.Core.Data;
using Renta360.Core.Domain;
using Renta360.Core.Services;

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---- Veritabanı ----
var provider = config["DatabaseProvider"] ?? "Sqlite";
if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddDbContext<AppDbContext, SqlServerAppDbContext>(o => o.UseSqlServer(config.GetConnectionString("SqlServer")));
else
    builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(config.GetConnectionString("Sqlite")));

// ---- Ayarlar ----
var jwt = config.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
{
    if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
        throw new InvalidOperationException("Jwt:SigningKey en az 32 karakter olmalı (ortam değişkeni Jwt__SigningKey).");
    jwt.SigningKey = "renta360-development-only-signing-key-change-me";
}
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton(config.GetSection("Company").Get<CompanyOptions>() ?? new CompanyOptions());
builder.Services.AddSingleton(config.GetSection("Rental").Get<RentalOptions>() ?? new RentalOptions());
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IFileStorage>(sp =>
    new LocalFileStorage(Path.Combine(builder.Environment.ContentRootPath, config["Storage:Root"] ?? "storage")));
builder.Services.AddSingleton(sp => new FileUrlSigner(Encoding.UTF8.GetBytes(jwt.SigningKey + ":files"), sp.GetRequiredService<TimeProvider>()));
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<ContractPdfGenerator>();
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<CompanySettingsService>();
builder.Services.AddScoped<RentalPdfArchive>();
builder.Services.AddScoped<RentalService>();
builder.Services.AddScoped<InspectionService>();
builder.Services.AddScoped<DashboardService>();

// ---- Kimlik doğrulama ----
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
        // Pasife alınan, rolü veya şifresi değişen kullanıcının eski token'ı süresi dolmadan geçersiz olur.
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var users = context.HttpContext.RequestServices.GetRequiredService<UserService>();
                if (!await users.IsSessionValidAsync(context.Principal!)) context.Fail("Oturum geçersiz.");
            },
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Renta360 API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
        Description = "POST /api/auth/login ile alınan token",
    });
    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    DatabaseInitializer.Migrate(db);
    var isDev = app.Environment.IsDevelopment();
    if (isDev || config.GetValue<bool>("SeedSampleData")) SeedData.Initialize(db);
    UserSeeder.EnsureAdmin(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>(), config, isDev);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

app.Run();

public partial class Program { }
