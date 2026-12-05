using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace RakuHon.Server;

public static class JwtTokenGenerator
{
    
    public static string? GenerateToken(int userId, string username)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[JwtTokenGenerator] Generating Jwt token for user: {username}");
        
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Globals.JwtSecret));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);
        
        var claims = new[]
        {
            new Claim("userId", userId.ToString()),
            new Claim("username", username),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        try
        {
            var token = new JwtSecurityToken(
                issuer: "RakuHon",
                audience: "RakuHon",
                claims: claims,
                expires: DateTime.UtcNow.AddDays(7),
                signingCredentials: credentials);
            
            if (Globals.IsDebug)
                Console.WriteLine($"[JwtTokenGenerator] Generated Jwt token for user: {username}");
        
            return new JwtSecurityTokenHandler().WriteToken(token);
        }
        catch (Exception ex)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[JwtTokenGenerator] Error generating Jwt token: {ex.Message}");
            
            return null;
        }
    }
    
    public static ClaimsPrincipal ValidateToken(string token)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[JwtTokenGenerator] Validating Jwt token");
        
        var tokenHandler = new JwtSecurityTokenHandler();
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Globals.JwtSecret));
        
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = securityKey,
            ValidateIssuer = true,
            ValidIssuer = "RakuHon",
            ValidateAudience = true,
            ValidAudience = "RakuHon",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
        
        if (Globals.IsDebug)
            Console.WriteLine($"[JwtTokenGenerator] Validated Jwt token");
        
        return tokenHandler.ValidateToken(token, validationParameters, out _);
    }
}