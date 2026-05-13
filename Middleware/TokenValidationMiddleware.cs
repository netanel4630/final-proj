using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Text;

public class TokenValidationMiddleware(
    RequestDelegate next,
    IConfiguration config,
    ILogger<TokenValidationMiddleware> logger)
{
    // Paths that don't require a token
    private static readonly string[] PublicPaths =
        ["/api/auth/login", "/openapi"];

    public async Task InvokeAsync(HttpContext ctx)
    {
        // Skip validation for public endpoints
        if (PublicPaths.Any(p => ctx.Request.Path.StartsWithSegments(p)))
        {
            await next(ctx);
            return;
        }

        // Check for Authorization header
        var authHeader = ctx.Request.Headers.Authorization.ToString();

        if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Bearer "))
        {
            logger.LogWarning("Missing or malformed token on {Path}", ctx.Request.Path);
            await WriteUnauthorized(ctx, "Unauthorized. Token is missing.");
            return;
        }

        var token = authHeader["Bearer ".Length..].Trim();

        try
        {
            ValidateToken(token);
        }
        catch (SecurityTokenExpiredException)
        {
            logger.LogWarning("Expired token on {Path}", ctx.Request.Path);
            await WriteUnauthorized(ctx, "Unauthorized. Token has expired.");
            return;
        }
        catch (Exception)
        {
            logger.LogWarning("Invalid token on {Path}", ctx.Request.Path);
            await WriteUnauthorized(ctx, "Unauthorized. Token is invalid.");
            return;
        }

        await next(ctx);
    }

    private void ValidateToken(string token)
    {
        var key = config["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key is not configured.");

        new JwtSecurityTokenHandler().ValidateToken(token, new TokenValidationParameters
        {
            ValidateIssuer           = false,
            ValidateAudience         = false,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            ClockSkew                = TimeSpan.Zero
        }, out _);
    }

    private static async Task WriteUnauthorized(HttpContext ctx, string message)
    {
        ctx.Response.StatusCode  = StatusCodes.Status401Unauthorized;
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsJsonAsync(new { error = message });
    }
}
