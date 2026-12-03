namespace RakuHon.Server;

public static class AuthMiddleware
{
    public static async Task<int?> GetUserIdAsync(HttpContext context)
    {
        var authHeader = context.Request.Headers.Authorization.ToString();
        
        if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Bearer "))
        {
            return null;
        }
        
        var token = authHeader.Substring("Bearer ".Length);
        
        try
        {
            var principal = JwtTokenGenerator.ValidateToken(token);
            var userIdClaim = principal.FindFirst("userId");
            
            if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out var userId))
            {
                return null;
            }
            
            return userId;
        }
        catch
        {
            return null;
        }
    }
}