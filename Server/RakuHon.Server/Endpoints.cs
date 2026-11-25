using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace RakuHon;

public static class Endpoints
{
    private record AuthRequest(string username, string password);
    
    private static readonly HttpClient _httpClient = new();
    
    private static readonly JsonSerializerOptions _jsonOptions = new() 
    { 
        PropertyNameCaseInsensitive = true 
    };

    public static void MapEndpoints(this WebApplication app, string jwtKey, string jwtIssuer, string jwtAudience)
    {
        var api = app.MapGroup("");
        
        // Documentation for Developemt reminders:
        // POST (MapPost) = Parameters are only json from the Body
        // GET (MapGet) = Parameters can be from the url e.g. /meow/{id} or/and from the Query e.g. ?token=xyz
        // PATCH (MapPatch) = Parameters can be from the url e.g. /meow/{id} or/and json from the Body
        // DELETE (MapDelete) = Parameters are only from the url e.g. /meow/{id}
        
        api.MapPost("/login", async (HttpContext ctx, AuthRequest authRequest) =>
        {
            // Check if there is one user in the db and if not, send a error like "not ready".
            
            if (string.IsNullOrEmpty(authRequest.username) || string.IsNullOrEmpty(authRequest.password))
            {
                return Results.StatusCode(412);
            }
            
            // Hash and compare against hashed pw in db here.
            
            var jwtToken = GenerateJwtToken(authRequest.username, jwtKey, jwtIssuer, jwtAudience);
            var refreshToken = GenerateRefreshToken();
            
            return Results.Ok(new LoginResponse(jwtToken, refreshToken, 3600));
        });
        
        api.MapPost("/register", async (HttpContext ctx, AuthRequest authRequest) =>
        {
            
            if (string.IsNullOrEmpty(authRequest.username) || string.IsNullOrEmpty(authRequest.password))
            {
                return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
            }
            
            // DB check here if one account exists, if not skip other checks.
            
            // Otherwise check if server settings are set to enable registrations.

            if (authRequest.username.Length < 24)
            {
                return Results.StatusCode(StatusCodes.Status406NotAcceptable);
            }
            
            
            
            // Hash and save hashed pw in db here.
            
            var jwtToken = GenerateJwtToken(authRequest.username, jwtKey, jwtIssuer, jwtAudience);
            var refreshToken = GenerateRefreshToken();
            
            return Results.Ok(new LoginResponse(jwtToken, refreshToken, 3600));
        });
        
        api.AddEndpointFilter(async (ctx, next) =>
        {
            var path = ctx.HttpContext.Request.Path.Value;
            if (path != null && path.EndsWith("/login"))
            {
                return await next(ctx);
            }

            var authHeader = ctx.HttpContext.Request.Headers["Authorization"].ToString();
            
            if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
            {
                return Results.Unauthorized();
            }
            
            var token = authHeader.Substring("Bearer ".Length).Trim();
            
            // ONLY catch JWT validation errors here. 
            // DO NOT wrap 'await next(ctx)' in this try/catch, or endpoint crashes will be masked as 401s!
            ClaimsPrincipal? principal = null;
            try
            {
                principal = ValidateJwtToken(token, jwtKey, jwtIssuer, jwtAudience);
            }
            catch
            {
                return Results.Unauthorized();
            }

            if (principal == null) return Results.Unauthorized();

            ctx.HttpContext.Items["User"] = principal;
            
            var userId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var newToken = userId != null ? GenerateJwtToken(userId, jwtKey, jwtIssuer, jwtAudience) : null;
            
            // Execute the endpoint logic safely
            var result = await next(ctx);
            
            if (newToken != null && result is IResult)
            {
                ctx.HttpContext.Response.Headers["X-New-Token"] = newToken;
            }
            
            return result;
        });
        
        api.MapGet("/test/{id}", async (Database db, int id, string token) =>
        {
            try
            {
                // var data = await Database.Result
                return Results.Ok();
            }
            catch (Exception ex)
            {
                return Results.Json(new ErrorResponse($"Database error: {ex.Message}"), statusCode: 500);
            }
        });

        api.MapPut("/update/test", (HttpContext ctx, Database db) =>
        {
            
        });
        
    }
    
    private static string? GetUserId(HttpContext ctx) =>
        (ctx.Items["User"] as ClaimsPrincipal)?.FindFirst(ClaimTypes.NameIdentifier)?.Value; 
        
    private static async Task<IResult> HandleUpdate<T>(HttpContext ctx, Database db, Func<Database, T, Task<bool>> update)
    {
        if (GetUserId(ctx) == null) return Results.Unauthorized();
        using var reader = new StreamReader(ctx.Request.Body);
        var body = await reader.ReadToEndAsync();
        
        
        T? payload;
        try
        {
            payload = JsonSerializer.Deserialize<T>(body, _jsonOptions);
        }
        catch (Exception ex)
        {
            // If JSON parsing fails, return a 400 Bad Request with the exact reason 
            // so you can see it in the browser network tab instead of a 500/401.
            return Results.BadRequest(new ErrorResponse($"JSON Deserialization failed: {ex.Message}"));
        }

        if (payload == null) return Results.BadRequest(new ErrorResponse("Invalid request body"));
        
        var success = await update(db, payload);
        return success
            ? Results.Ok(new MessageResponse("Updated successfully"))
            : Results.Json(new ErrorResponse("Update failed"), statusCode: 500);
    }
    
    private static string GenerateJwtToken(string userId, string key, string issuer, string audience)
    {
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(JwtRegisteredClaimNames.Iat, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new Claim(JwtRegisteredClaimNames.Exp, DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };
        var token = new JwtSecurityToken(issuer, audience, claims, null, DateTime.UtcNow.AddHours(1), credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
    
    private static string GenerateRefreshToken()
    {
        return Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));
    }
    
    private static ClaimsPrincipal? ValidateJwtToken(string token, string key, string issuer, string audience)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
        try
        {
            var principal = tokenHandler.ValidateToken(token, validationParameters, out _);
            return principal;
        }
        catch
        {
            return null;
        }
    }
}