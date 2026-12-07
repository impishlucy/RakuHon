using System.Net;
using Microsoft.AspNetCore.Mvc;

namespace RakuHon.Server;

/// <summary>
/// Defines the HTTP API endpoint mappings for the server application.
/// </summary>
public static class Endpoints
{
    /// <summary>
    /// Registers all application HTTP endpoints on the specified web application, including authentication, account deletion, library, and manga routes.
    /// </summary>
    /// <param name="app">The web application to which the endpoints are mapped.</param>
    public static void MapEndpoints(this WebApplication app)
    {
        // Health endpoint
        app.MapGet("/health", () => Results.Ok("Server is running."));
        
        // Auth endpoints
        app.MapGet("/auth/check", async () =>
        {
            var canRegister = await Database.CanUserRegisterAsync();
            
            if (canRegister == -1)
            {
                return Results.Forbid();
            }
            
            return Results.Ok(canRegister);
        });
        
        app.MapPost("/auth/register", async (RegisterRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("Username and password are required")));
            }
            
            var existingUser = await Database.GetUserByUsernameAsync(request.Username);
            if (existingUser != null)
            {
                return Results.Conflict(new ApiResult<LoginResponse>(default,
                    new ApiError("Username already exists")));
            }
            
            if (request.Username.Length < 3 || request.Username.Length > 16)
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("Username must be 3-16 characters")));
            }

            if (request.Password.Length < 8 || request.Password.Length > 128)
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("Password must be 8-128 characters")));
            }
            
            if (request.Password.Any(char.IsWhiteSpace))
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("Password cannot contain whitespace")));
            }
            
            bool hasSpecialChar = request.Password.Any(c => !char.IsLetterOrDigit(c));
            if (!hasSpecialChar)
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("Password must contain at least one special character")));
            }

            var canRegister = await Database.CanUserRegisterAsync();
            
            if (canRegister == -1)
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("Registration is currently not allowed")));
            }
            
            var passwordHash = PasswordHasher.HashPassword(request.Password);
            
            if (string.IsNullOrEmpty(passwordHash))
            {
                return Results.InternalServerError(new ApiResult<LoginResponse>(default,
                    new ApiError("Failed to secure password, please try again (maybe with another password).")));
            }
            
            var userId = await Database.CreateUserAsync(request.Username, passwordHash, request.InviteCode);
            
            if (userId == -1)
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("Failed to register, invalid Invite code.")));
            }
            
            if (userId == -2)
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("That invite code has expired, ask for a new one.")));
            }
            
            var token = JwtTokenGenerator.GenerateToken(userId, request.Username);
            
            if (token == null)
            {
                return Results.InternalServerError(new ApiResult<LoginResponse>(default,
                    new ApiError("Failed to generate JWT token")));
            }

            return Results.Ok(new ApiResult<LoginResponse>(new LoginResponse(token, "", 3600)));
        });

        app.MapPost("/auth/login", async (LoginRequest request) =>
        {
            var user = await Database.GetUserByUsernameAsync(request.Username);
            if (user == null)
            {
                return Results.NotFound();
            }

            if (!PasswordHasher.VerifyPassword(request.Password, user.PasswordHash))
            {
                return Results.Json(new ApiResult<LoginResponse>(default,
                    new ApiError("Invalid password")));
            }

            await Database.UpdateLastLoginAsync(user.Id);
            var token = JwtTokenGenerator.GenerateToken(user.Id, user.Username);
            if (token == null)
            {
                return Results.InternalServerError(new ApiResult<LoginResponse>(default,
                    new ApiError("Failed to generate JWT token")));
            }

            return Results.Ok(new ApiResult<LoginResponse>(new LoginResponse(token, "", 3600)));
        });
        
        // Account Endpoints
        app.MapPatch("/account/update", async (HttpContext context, string password) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (!userId.HasValue)
                return Results.Unauthorized();
            
            if (password.Length < 8 || password.Length > 128)
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("Password must be 8-128 characters")));
            }
            
            if (password.Any(char.IsWhiteSpace))
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("Password cannot contain whitespace")));
            }
            
            bool hasSpecialChar = password.Any(c => !char.IsLetterOrDigit(c));
            if (!hasSpecialChar)
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError("Password must contain at least one special character")));
            }
            
            var passwordHash = PasswordHasher.HashPassword(password);
            
            if (string.IsNullOrEmpty(passwordHash))
            {
                return Results.InternalServerError(new ApiResult<LoginResponse>(default,
                    new ApiError("Failed to secure password, please try again (maybe with another password).")));
            }
            
            await Database.UpdatePasswordAsync(userId.Value, passwordHash);
            
            return Results.Ok();
        }).RequireAuthorization();
        
        app.MapDelete("/account/delete{id:int}", async (HttpContext context, int id) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null && id != 1) //Only Self or Admin
                return Results.Unauthorized();
            
            await Database.RemoveUserAsync(id);
            return Results.Ok();
        }).RequireAuthorization();

        app.MapPut("/account/invite", async (HttpContext context) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (!userId.HasValue || userId.Value != 1) // Only allow admin to create invites
                return Results.Unauthorized();

            return Results.Ok(await Database.CreateNewInviteCodeAsync());
        }).RequireAuthorization();
        
        app.MapGet("/account/invites", async (HttpContext context) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (!userId.HasValue || userId.Value != 1) // Only allow admin to handle invites
                return Results.Unauthorized();

            return Results.Ok(await Database.GetAllInvitesAsync());
        }).RequireAuthorization();

        // Library endpoints
        var library = app.MapGroup("/library").RequireAuthorization();
        
        library.MapGet("", async (HttpContext context) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Unauthorized();

            var entries = await Database.GetAllMangaAsync();
            return Results.Ok(new ApiResult<List<Manga>>(entries));
        });
        
        library.MapGet("/entries", async (HttpContext context) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Unauthorized();

            var entries = await Database.GetLibraryEntriesByUserIdAsync(userId.Value);
            return Results.Ok(new ApiResult<List<LibraryEntry>>(entries));
        });
        
        library.MapPatch("/rescan", async (HttpContext context) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId is not 1)
                return Results.Unauthorized();

            await AniListService.RescanMangaMetadata();
            
            return Results.Ok();
        });
        
        // Manga endpoints

        var manga = app.MapGroup("/manga").RequireAuthorization();
        
        manga.MapPatch("/progress/{mangaId:int}", async (HttpContext context, int mangaId, [FromBody] LibraryEntryRequest request) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Unauthorized();
            
            await Database.UpdateProgressAsync(
                userId.Value, 
                mangaId, 
                request.CurrentChapter, 
                request.CurrentPage, 
                request.Status, 
                request.Score
            );

            return Results.Ok(new ApiResult<MessageResponse>(new MessageResponse("Progress updated")));
        });

        manga.MapGet("/{id:int}", async (HttpContext context, int id) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Unauthorized();
            
            var mangaResult = await Database.GetMangaByIdAsync(id);
            if (mangaResult == null)
                return Results.NotFound();

            return Results.Ok(new ApiResult<Manga>(mangaResult));
        });

        manga.MapGet("/{id:int}/file/{chapter:int}", async (HttpContext context, int id, int chapter) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Unauthorized();
            
            var file = await Database.GetFileByMangaAndChapterAsync(id, chapter);
            if (file == null)
            {
                return Results.NotFound(new ApiResult<string>(default,
                    new ApiError("Chapter not found")));
            }

            if (!File.Exists(file.FilePath))
            {
                return Results.NotFound(new ApiResult<string>(default,
                    new ApiError("File not found on disk")));
            }

            // Results.File handles the streams, headers, and range processing automatically
            return Results.File(
                file.FilePath, 
                contentType: "application/vnd.comicbook+zip", 
                fileDownloadName: Path.GetFileName(file.FilePath), 
                enableRangeProcessing: true
            );
        });
    }
}