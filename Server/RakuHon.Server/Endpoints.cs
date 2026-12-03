using Microsoft.AspNetCore.Mvc;

namespace RakuHon.Server;

public static class Endpoints
{
    public static void MapEndpoints(this WebApplication app)
    {
        // Authentication endpoints
        app.MapPost("/api/auth/register", async (RegisterRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return Results.BadRequest("Username and password are required");
            }
            
            if (request.Password.Length < 8)
            {
                return Results.BadRequest("Password must be at least 8 characters");
            }
            
            var existingUser = await Database.GetUserByUsernameAsync(request.Username);
            if (existingUser != null)
            {
                return Results.Conflict("Username already exists");
            }
            
            var passwordHash = PasswordHasher.HashPassword(request.Password);
            var userId = await Database.CreateUserAsync(request.Username, passwordHash);
            
            var token = JwtTokenGenerator.GenerateToken(userId, request.Username);
            
            return Results.Ok(new AuthResponse(token, userId, request.Username));
        });
        
        app.MapPost("/api/auth/login", async (LoginRequest request) =>
        {
            var user = await Database.GetUserByUsernameAsync(request.Username);
            if (user == null)
            {
                return Results.Unauthorized();
            }
            
            if (!PasswordHasher.VerifyPassword(request.Password, user.PasswordHash))
            {
                return Results.Unauthorized();
            }
            
            await Database.UpdateLastLoginAsync(user.Id);
            
            var token = JwtTokenGenerator.GenerateToken(user.Id, user.Username);
            
            return Results.Ok(new AuthResponse(token, user.Id, user.Username));
        });
        
        // Library endpoints (protected)
        var library = app.MapGroup("/api/library").RequireAuthorization();
        
        library.MapGet("/", async (HttpContext context) =>
        {
            var userId = await AuthMiddleware.GetUserIdAsync(context);
            if (userId == null)
            {
                return Results.Unauthorized();
            }
            
            var entries = await Database.GetLibraryByUserIdAsync(userId.Value);
            return Results.Ok(entries);
        });
        
        library.MapPost("/", async (HttpContext context, [FromBody] LibraryEntryRequest request) =>
        {
            var userId = await AuthMiddleware.GetUserIdAsync(context);
            if (userId == null)
            {
                return Results.Unauthorized();
            }
            
            var manga = await Database.GetMangaByIdAsync(request.MangaId);
            if (manga == null)
            {
                return Results.NotFound("Manga not found");
            }
            
            await Database.UpsertLibraryEntryAsync(
                userId.Value, 
                request.MangaId, 
                request.CurrentChapter, 
                request.CurrentPage, 
                request.Status, 
                request.Score);
            
            return Results.Ok();
        });
        
        library.MapPatch("/{mangaId:int}/progress", async (HttpContext context, int mangaId, [FromBody] ProgressRequest request) =>
        {
            var userId = await AuthMiddleware.GetUserIdAsync(context);
            if (userId == null)
            {
                return Results.Unauthorized();
            }
            
            var entry = (await Database.GetLibraryByUserIdAsync(userId.Value))
                .FirstOrDefault(e => e.MangaId == mangaId);
            
            if (entry == null)
            {
                return Results.NotFound("Library entry not found");
            }
            
            await Database.UpdateProgressAsync(userId.Value, mangaId, request.Chapter, request.Page);
            
            return Results.Ok();
        });
        
        library.MapDelete("/{mangaId:int}", async (HttpContext context, int mangaId) =>
        {
            var userId = await AuthMiddleware.GetUserIdAsync(context);
            if (userId == null)
            {
                return Results.Unauthorized();
            }
            
            // Implementation would delete the library entry
            return Results.Ok();
        });
        
        // Manga endpoints (public)
        app.MapGet("/api/manga", async () =>
        {
            var manga = await Database.GetAllMangaAsync();
            return Results.Ok(manga.Select(m => new MangaDto
            {
                Id = m.Id,
                Title = m.Title,
                Author = m.Author,
                TotalChapters = m.TotalChapters,
                CoverImageUrl = m.CoverImageUrl,
                Description = m.Description,
                Status = m.Status
            }));
        });
        
        app.MapGet("/api/manga/{id:int}", async (int id) =>
        {
            var manga = await Database.GetMangaByIdAsync(id);
            if (manga == null)
            {
                return Results.NotFound();
            }
            
            return Results.Ok(new MangaDto
            {
                Id = manga.Id,
                Title = manga.Title,
                Author = manga.Author,
                TotalChapters = manga.TotalChapters,
                CoverImageUrl = manga.CoverImageUrl,
                Description = manga.Description,
                Status = manga.Status
            });
        });
        
        app.MapGet("/api/manga/{id:int}/chapters", async (int id) =>
        {
            var files = await Database.GetFilesByMangaIdAsync(id);
            return Results.Ok(files.Select(f => new ChapterDto
            {
                ChapterNumber = f.ChapterNumber,
                FileSizeBytes = f.FileSizeBytes,
                LastModified = f.LastModified
            }));
        });
        
        app.MapGet("/api/manga/{id:int}/chapters/{chapter:int}", async (HttpContext context, int id, int chapter) =>
        {
            var file = await Database.GetFileByMangaAndChapterAsync(id, chapter);
            if (file == null)
            {
                return Results.NotFound("Chapter not found");
            }
            
            if (!File.Exists(file.FilePath))
            {
                return Results.NotFound("File not found on disk");
            }
            
            var fileInfo = new FileInfo(file.FilePath);
            
            context.Response.ContentType = "application/vnd.comicbook+zip";
            context.Response.ContentLength = fileInfo.Length;
            context.Response.Headers.ContentDisposition = $"attachment; filename=\"{Path.GetFileName(file.FilePath)}\"";
            context.Response.Headers.AcceptRanges = "bytes";
            
            using var fileStream = fileInfo.OpenRead();
            await fileStream.CopyToAsync(context.Response.Body);
            
            return Results.Empty;
        });
    }
}

public record LibraryEntryRequest(int MangaId, int CurrentChapter, int CurrentPage, AniObject.MediaEntryStatus Status, int? Score);