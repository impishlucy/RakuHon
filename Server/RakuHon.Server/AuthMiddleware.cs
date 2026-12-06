namespace RakuHon.Server;

/// <summary>
/// Provides authentication helpers for extracting and validating the current user from an HTTP request.
/// </summary>
public static class AuthMiddleware
{
    /// <summary>
    /// Extracts and validates the bearer token from the specified HTTP context and returns the authenticated user's identifier.
    /// </summary>
    /// <param name="context">The HTTP context containing the request authorization header.</param>
    /// <return>A task that resolves to the authenticated user identifier, or null if the request is unauthenticated or the token is invalid.</return>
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