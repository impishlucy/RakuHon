using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Net;
using System.Text.Json.Serialization;

namespace RakuHon.Server;

// --- CLASSES ---

/// <summary>
/// Represents a registered user account in the application.
/// </summary>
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

/// <summary>
/// Represents a manga title tracked by the server, including its catalog metadata, storage location, update state, and content rating.
/// </summary>
public class Manga
{
    [Required, Key]
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Author { get; set; } = string.Empty;

    public float TotalChapters { get; set; }

    [MaxLength(1000)]
    public string CoverImageUrl { get; set; } = string.Empty;
    
    [MaxLength(1000)]
    public string BannerImageUrl { get; set; } = string.Empty;

    [MaxLength(5000)]
    public string Description { get; set; } = string.Empty;

    public AniObject.MediaStatus Status { get; set; }

    [MaxLength(500)]
    public string StoragePath { get; set; } = string.Empty;

    public DateTime LastUpdated { get; set; }
    
    public bool IsAdult { get; set; }
}

/// <summary>
/// Represents a user's saved library entry for a manga, tracking reading progress, status, score, and activity timestamps.
/// </summary>
public class LibraryEntry
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int UserId { get; set; }

    [Required]
    public int MangaId { get; set; }

    public float CurrentChapter { get; set; }
    public int CurrentPage { get; set; }

    public float Score { get; set; }

    public AniObject.MediaEntryStatus Status { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime LastReadAt { get; set; }
}

/// <summary>
/// Represents a manga chapter file tracked by the application storage and database.
/// </summary>
public class MangaFile
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int MangaId { get; set; }

    public float ChapterNumber { get; set; }

    [Required, MaxLength(500)]
    public string FilePath { get; set; } = string.Empty;
    
    [Required]
    public DateTime LastModified { get; set; }
}

/// <summary>
/// Represents the Database Table for InviteCodes
/// </summary>
public class RegisterCode
{
    [Key]
    public int Id { get; set; }

    [Required, MaxLength(8)]
    public string Code { get; set; } = string.Empty;
    
    [Required]
    public DateTime ExpiresAt { get; set; }
}

// --- API REQUESTS & RESPONSES ---

public record LoginResponse(int id, string AccessToken, string RefreshToken, int ExpiresIn);
public record RegisterRequest(string Username, string Password, string InviteCode);
public record LoginRequest(string Username, string Password);
public record LibraryEntryRequest(int CurrentChapter, int CurrentPage, AniObject.MediaEntryStatus Status, int? Score);

public record ErrorRetryResponse(string Error, int RetryAfter);
public record MessageResponse(string Message);

// --- CLIENT RESULT WRAPPER ---

public record ApiError(string Message);
public record ApiResult<T>(T? Value, ApiError? Error = null);