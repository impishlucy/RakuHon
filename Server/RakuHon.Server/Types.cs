using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Net;
using System.Text.Json.Serialization;

namespace RakuHon.Server;

// --- CLASSES ---

public class User
{
    [Key]
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required, MaxLength(255)]
    public string PasswordHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    public DateTime LastLoginAt { get; set; }
}

public class Manga
{
    [Key]
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Author { get; set; }

    public int? TotalChapters { get; set; }

    [MaxLength(1000)]
    public string? CoverImageUrl { get; set; }

    [MaxLength(5000)]
    public string? Description { get; set; }

    public AniObject.MediaStatus Status { get; set; }

    [MaxLength(500)]
    public string? StoragePath { get; set; }

    public DateTime LastUpdated { get; set; }
    
    public bool IsAdult { get; set; }
}

public class LibraryEntry
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int UserId { get; set; }

    [Required]
    public int MangaId { get; set; }

    public int CurrentChapter { get; set; }
    public int CurrentPage { get; set; }

    public int? Score { get; set; }

    public AniObject.MediaEntryStatus Status { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime LastReadAt { get; set; }
}

public class MangaFile
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int MangaId { get; set; }

    public int ChapterNumber { get; set; }

    [Required, MaxLength(500)]
    public string FilePath { get; set; } = string.Empty;

    public DateTime LastModified { get; set; }
}

// --- DTOs ---

public class MangaDto
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Author { get; init; }
    public int? TotalChapters { get; init; }
    public string? CoverImageUrl { get; init; }
    public string? Description { get; init; }
    public AniObject.MediaStatus Status { get; init; }
}

public class ChapterDto
{
    public int ChapterNumber { get; init; }
}

// --- API REQUESTS & RESPONSES ---

public record LoginResponse(string AccessToken, string RefreshToken, int ExpiresIn);
public record RegisterRequest(string Username, string Password);
public record LoginRequest(string Username, string Password);
public record LibraryEntryRequest(int CurrentChapter, int CurrentPage, AniObject.MediaEntryStatus Status, int? Score);

public record ErrorRetryResponse(string Error, int RetryAfter);
public record MessageResponse(string Message);

// --- CLIENT RESULT WRAPPER ---

public record ApiError(string Message);
public record ApiResult<T>(T? Value, ApiError? Error = null);