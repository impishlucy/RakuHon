namespace RakuHon.Server;

public static class AuthMiddleware
{
    public static Task<int?> GetUserId(HttpContext context)
    {
        try
        {
            var authHeader = context.Request.Headers.Authorization.ToString();
        
            if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Bearer "))
            {
                return Task.FromResult<int?>(null);
            }
        
            var token = authHeader.Substring("Bearer ".Length);
        
            try
            {
                var principal = JwtTokenGenerator.ValidateToken(token);
                var userIdClaim = principal.FindFirst("userId");
            
                if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out var userId))
                {
                    return Task.FromResult<int?>(null);
                }
            
                return Task.FromResult<int?>(userId);
            }
            catch
            {
                return Task.FromResult<int?>(null);
            }
        }
        catch (Exception exception)
        {
            return Task.FromException<int?>(exception);
        }
    }
}