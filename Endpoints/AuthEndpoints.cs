using ClothingShopApi.Data;
using ClothingShopApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace ClothingShopApi.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth");
        group.MapPost("/register", Register);
        group.MapPost("/login", Login);
    }

    private static async Task<IResult> Register(RegisterRequest request,
        ShopDbContext db, IPasswordHasher<User> hasher)
    {
        string login = (request.Login ?? "").Trim().ToLowerInvariant();

        if (login.Length < 3 || login.Length > 50 ||
            string.IsNullOrWhiteSpace(request.Password) ||
            request.Password.Length < 8 || request.Password.Length > 128 ||
            string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length > 30 ||
            string.IsNullOrWhiteSpace(request.Address) || request.Address.Length > 300)
            return Results.BadRequest(new { message =
                "Укажите логин (3–50), пароль (8–128), телефон и адрес." });

        if (await db.Users.AnyAsync(x => x.Login == login))
            return Results.Conflict(new { message = "Логин уже занят." });

        // Роль поступает только от сервера — менеджером нельзя зарегистрироваться.
        var user = new User
        {
            Login = login,
            Phone = request.Phone.Trim(),
            Address = request.Address.Trim(),
            Role = Roles.User
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { message = "Не удалось создать пользователя." });
        }

        return Results.Json(new { user.Id, user.Login, user.Role }, statusCode: 201);
    }

    private static async Task<IResult> Login(LoginRequest request,
        ShopDbContext db, IPasswordHasher<User> hasher, JwtSettings settings)
    {
        string login = (request.Login ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(request.Password) ||
            login.Length > 50 || request.Password.Length > 128)
            return Results.Unauthorized();

        var user = await db.Users.FirstOrDefaultAsync(x => x.Login == login);
        if (user == null)
            return Results.Unauthorized();

        var verification = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
            return Results.Unauthorized();

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = hasher.HashPassword(user, request.Password);
            await db.SaveChangesAsync();
        }

        // Токен содержит ID владельца и его роль, действует два часа.
        var expires = DateTime.UtcNow.AddHours(2);
        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim("name", user.Login),
                new Claim("role", user.Role)
            ],
            expires: expires,
            signingCredentials: new SigningCredentials(settings.Key, SecurityAlgorithms.HmacSha256)
        );

        return Results.Ok(new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token),
            userId = user.Id,
            user.Role,
            expiresAt = expires
        });
    }
}
