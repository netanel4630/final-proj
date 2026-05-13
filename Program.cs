using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// ── Middleware pipeline ───────────────────────────────────────────────────────
app.UseMiddleware<ErrorHandlingMiddleware>();   // 1. catch all unhandled exceptions
app.UseMiddleware<TokenValidationMiddleware>(); // 2. validate JWT on protected routes
app.UseMiddleware<LoggingMiddleware>();         // 3. log every request / response

// ── Login — issues a JWT token (public, no token required) ───────────────────
app.MapPost("/api/auth/login", (LoginRequest request, IConfiguration config) =>
{
    if (request.Username != "admin" || request.Password != "password123")
        return Results.Unauthorized();

    var key = config["Jwt:Key"]!;
    var tokenHandler = new JwtSecurityTokenHandler();

    var token = tokenHandler.CreateToken(new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, request.Username),
            new Claim(ClaimTypes.Role, "Admin")
        ]),
        Expires = DateTime.UtcNow.AddHours(1),
        SigningCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256Signature)
    });

    return Results.Ok(new
    {
        token = tokenHandler.WriteToken(token),
        expiresIn = 3600
    });
});

// ── Test endpoint — triggers a deliberate exception to verify error handling ───
app.MapGet("/api/test/exception", () =>
{
    throw new InvalidOperationException("This is a deliberate test exception.");
});

// ── User data ─────────────────────────────────────────────────────────────────
var users = new List<User>
{
    new() { Id = 1, Name = "John Doe",   Email = "john@example.com", Age = 30 },
    new() { Id = 2, Name = "Jane Smith", Email = "jane@example.com", Age = 28 }
};

// ── CRUD endpoints (protected by TokenValidationMiddleware) ───────────────────

app.MapGet("/api/users", () => Results.Ok(users));

app.MapGet("/api/users/{id}", (int id) =>
{
    if (id <= 0)
        return Results.BadRequest(new { message = "ID must be a positive number" });

    var user = users.FirstOrDefault(u => u.Id == id);
    return user is null
        ? Results.NotFound(new { message = $"User with ID {id} was not found" })
        : Results.Ok(user);
});

app.MapPost("/api/users", (User newUser) =>
{
    var errors = Validate(newUser, users);
    if (errors.Count > 0)
        return Results.BadRequest(new { errors });

    newUser.Id = users.Count > 0 ? users.Max(u => u.Id) + 1 : 1;
    users.Add(newUser);
    return Results.Created($"/api/users/{newUser.Id}", newUser);
});

app.MapPut("/api/users/{id}", (int id, User updated) =>
{
    if (id <= 0)
        return Results.BadRequest(new { message = "ID must be a positive number" });

    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null)
        return Results.NotFound(new { message = $"User with ID {id} was not found" });

    var errors = Validate(updated, users, excludeId: id);
    if (errors.Count > 0)
        return Results.BadRequest(new { errors });

    user.Name  = updated.Name;
    user.Email = updated.Email;
    user.Age   = updated.Age;
    return Results.Ok(user);
});

app.MapDelete("/api/users/{id}", (int id) =>
{
    if (id <= 0)
        return Results.BadRequest(new { message = "ID must be a positive number" });

    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null)
        return Results.NotFound(new { message = $"User with ID {id} was not found" });

    users.Remove(user);
    return Results.NoContent();
});

app.Run();

// ── Shared validation ─────────────────────────────────────────────────────────
static List<string> Validate(User u, List<User> users, int excludeId = -1)
{
    var errors = new List<string>();

    if (string.IsNullOrWhiteSpace(u.Name))
        errors.Add("Name is required");

    if (string.IsNullOrWhiteSpace(u.Email))
        errors.Add("Email is required");
    else if (!u.Email.Contains('@'))
        errors.Add("Email is not valid");

    if (u.Age < 0 || u.Age > 120)
        errors.Add("Age must be between 0 and 120");

    if (users.Any(x => x.Id != excludeId &&
                       x.Email.Equals(u.Email, StringComparison.OrdinalIgnoreCase)))
        errors.Add("A user with this email already exists");

    return errors;
}

// ── Models ────────────────────────────────────────────────────────────────────
public class User
{
    public int    Id    { get; set; }
    public string Name  { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int    Age   { get; set; }
}

public class LoginRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
