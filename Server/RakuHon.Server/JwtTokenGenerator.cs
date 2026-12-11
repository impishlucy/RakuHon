using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace RakuHon.Server;

/// <summary>
/// Provides helper methods for creating and validating JSON Web Tokens used by the server authentication flow.
/// </summary>
public static class JwtTokenGenerator
{
    /// <summary>
    /// Generates a signed JSON Web Token for the specified user.
    /// </summary>
    /// <param name="userId">The unique identifier of the user to include in the token claims.</param>
    /// <param name="username">The username to include in the token claims.</param>
    /// <return>The generated JWT string, or <c>null</c> if token generation fails.</return>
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
                issuer: Globals.JwtIssuer,
                audience: Globals.JwtAudience,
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
}