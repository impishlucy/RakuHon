using Microsoft.AspNetCore.Mvc;

namespace RakuHon.Server;

public static class Endpoints
{
    public static void MapEndpoints(this WebApplication app)
    {
        // Authentication endpoints
        app.MapPost("/auth/register", async (RegisterRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError(400, "Username and password are required")));
            }
            
            var existingUser = await Database.GetUserByUsernameAsync(request.Username);
            if (existingUser != null)
            {
                return Results.Conflict(new ApiResult<LoginResponse>(default,
                    new ApiError(409, "Username already exists")));
            }

            if (request.Password.Length < 8 || request.Password.Length > 128)
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError(400, "Password must be 8-128 characters")));
            }
            
            if (request.Password.Any(char.IsWhiteSpace))
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError(400, "Password cannot contain whitespace")));
            }
            
            bool hasSpecialChar = request.Password.Any(c => !char.IsLetterOrDigit(c));
            if (!hasSpecialChar)
            {
                return Results.BadRequest(new ApiResult<LoginResponse>(default,
                    new ApiError(400, "Password must contain at least one special character")));
            }

            var passwordHash = PasswordHasher.HashPassword(request.Password);
            var userId = await Database.CreateUserAsync(request.Username, passwordHash);
            var token = JwtTokenGenerator.GenerateToken(userId, request.Username);

            return Results.Ok(new ApiResult<LoginResponse>(new LoginResponse(token, "", 3600)));
        });

        app.MapPost("/auth/login", async (LoginRequest request) =>
        {
            var user = await Database.GetUserByUsernameAsync(request.Username);
            if (user == null)
            {
                return Results.Json(new ApiResult<LoginResponse>(default,
                    new ApiError(401, "Invalid username or password")), statusCode: 401);
            }

            if (!PasswordHasher.VerifyPassword(request.Password, user.PasswordHash))
            {
                return Results.Json(new ApiResult<LoginResponse>(default,
                    new ApiError(401, "Invalid username or password")), statusCode: 401);
            }

            await Database.UpdateLastLoginAsync(user.Id);
            var token = JwtTokenGenerator.GenerateToken(user.Id, user.Username);

            return Results.Ok(new ApiResult<LoginResponse>(new LoginResponse(token, "", 3600)));
        });

        // Library endpoints (protected)
        var library = app.MapGroup("/library").RequireAuthorization();

        library.MapGet("/", async (HttpContext context) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Json(new ApiResult<IEnumerable<Manga>>(default,
                    new ApiError(401, "Unauthorized")), statusCode: 401);

            var entries = await Database.GetAllMangaAsync();
            return Results.Ok(new ApiResult<IEnumerable<Manga>>(entries));
        });
        

        library.MapPatch("/{mangaId:int}/progress", async (HttpContext context, int mangaId, [FromBody] LibraryEntryRequest request) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Json(new ApiResult<MessageResponse>(default,
                    new ApiError(401, "Unauthorized")), statusCode: 401);
            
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
        
        // Manga endpoints (protected)

        var manga = app.MapGroup("/manga").RequireAuthorization();
        
        manga.MapGet("/", async (HttpContext context) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Json(new ApiResult<IEnumerable<MangaDto>>(default,
                    new ApiError(401, "Unauthorized")), statusCode: 401);
            
            var mangaResult = await Database.GetAllMangaAsync();
            return Results.Ok(new ApiResult<IEnumerable<MangaDto>>(mangaResult.Select(m => new MangaDto
            {
                Id = m.Id,
                Title = m.Title,
                Author = m.Author,
                TotalChapters = m.TotalChapters,
                CoverImageUrl = m.CoverImageUrl,
                Description = m.Description,
                Status = m.Status
            })));
        });

        manga.MapGet("/{id:int}", async (HttpContext context, int id) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Json(new ApiResult<MangaDto>(default,
                    new ApiError(401, "Unauthorized")), statusCode: 401);
            
            var mangaResult = await Database.GetMangaByIdAsync(id);
            if (mangaResult == null)
                return Results.NotFound(new ApiResult<MangaDto>(default,
                    new ApiError(404, "Manga not found")));

            return Results.Ok(new ApiResult<MangaDto>(new MangaDto
            {
                Id = mangaResult.Id,
                Title = mangaResult.Title,
                Author = mangaResult.Author,
                TotalChapters = mangaResult.TotalChapters,
                CoverImageUrl = mangaResult.CoverImageUrl,
                Description = mangaResult.Description,
                Status = mangaResult.Status
            }));
        });

        manga.MapGet("/{id:int}/chapters", async (HttpContext context, int id) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Json(new ApiResult<IEnumerable<ChapterDto>>(default,
                    new ApiError(401, "Unauthorized")), statusCode: 401);
            
            var files = await Database.GetFilesByMangaIdAsync(id);
            return Results.Ok(new ApiResult<IEnumerable<ChapterDto>>(files.Select(f => new ChapterDto
            {
                ChapterNumber = f.ChapterNumber
            })));
        });

        manga.MapGet("/{id:int}/file/{chapter:int}", async (HttpContext context, int id, int chapter) =>
        {
            var userId = await AuthMiddleware.GetUserId(context);
            if (userId == null)
                return Results.Json(new ApiResult<string>(default,
                    new ApiError(401, "Unauthorized")), statusCode: 401);
            
            var file = await Database.GetFileByMangaAndChapterAsync(id, chapter);
            if (file == null)
            {
                return Results.NotFound(new ApiResult<string>(default,
                    new ApiError(404, "Chapter not found")));
            }

            if (!File.Exists(file.FilePath))
            {
                return Results.NotFound(new ApiResult<string>(default,
                    new ApiError(404, "File not found on disk")));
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