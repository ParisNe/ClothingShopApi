using ClothingShopApi.Data;
using ClothingShopApi.Endpoints;
using ClothingShopApi.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Предотвращаем зацикливание JSON при наличии связанных сущностей.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});

builder.Services.AddDbContext<ShopDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Shop")
        ?? throw new InvalidOperationException("Не задана строка подключения Shop")));
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

// В разработке ключ создаётся на время работы приложения.
// В контейнере/Production обязательно задаётся секрет через JWT__Key.
string? secret = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(secret))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Задайте секрет JWT__Key.");
    secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
if (Encoding.UTF8.GetByteCount(secret) < 32)
    throw new InvalidOperationException("JWT__Key должен содержать не менее 32 байт.");

var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
var tokenOptions = new JwtSettings(signingKey, "ClothingShopApi", "ClothingShopClient");
builder.Services.AddSingleton(tokenOptions);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = tokenOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = tokenOptions.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = tokenOptions.Key,
            NameClaimType = "name",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.Zero
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => Results.Ok(new { message = "API магазина одежды работает" }));
app.MapAuthEndpoints();
app.MapClothingEndpoints();
app.MapOrderEndpoints();

await SeedData.InitializeAsync(app);
app.Run();

public record JwtSettings(SymmetricSecurityKey Key, string Issuer, string Audience);
