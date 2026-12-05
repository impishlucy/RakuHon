namespace RakuHon.Server;

public static class AuthMiddleware
{
    public static Task<int?> GetUserId(HttpContext context)
    {
        try
        {
            if (Globals.IsDebug)
                Console.WriteLine("[AuthMiddleware] Getting user from request");
            
            var authHeader = context.Request.Headers.Authorization.ToString();
        
            if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Bearer "))
            {
                if (Globals.IsDebug)
                    Console.WriteLine("[WARN] [AuthMiddleware] Blocked Unauthenticated request");
                
                return Task.FromResult<int?>(null);
            }
        
            var token = authHeader.Substring("Bearer ".Length);
        
            try
            {
                if (Globals.IsDebug)
                    Console.WriteLine("[AuthMiddleware] Validating token");
                
                var principal = JwtTokenGenerator.ValidateToken(token);
                
                var userIdClaim = principal.FindFirst("userId");
            
                if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out var userId))
                {
                    if (Globals.IsDebug)
                        Console.WriteLine("[WARN] [AuthMiddleware] Couldn't find an User for passed token.");
                    
                    return Task.FromResult<int?>(null);
                }
            
                return Task.FromResult<int?>(userId);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] [AuthMiddleware] Couldn't validate token: {ex.Message}");
                
                return Task.FromResult<int?>(null);
            }
        }
        catch (Exception exception)
        {
            return Task.FromException<int?>(exception);
        }
    }
}