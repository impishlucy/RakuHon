using System;
using SQLite;
// ReSharper disable All

namespace RakuHon;

/// <summary>
/// Represents an application user persisted in the Users table.
/// </summary>
[Table("Users")]
public class User
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [MaxLength(255)]
    public string PasswordHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    public DateTime LastLoginAt { get; set; }
}

/// <summary>
/// Represents a manga title persisted in the Manga table with its metadata, status, storage details, and update information.
/// </summary>
[Table("Manga")]
public class Manga
{
    [PrimaryKey]
    public int Id { get; set; }

    [MaxLength(200)]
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
/// Represents a persisted manga library entry for a user, including reading progress, status, score, and activity timestamps.
/// </summary>
[Table("LibraryEntries")]
public class LibraryEntry
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int UserId { get; set; }

    [Indexed]
    public int MangaId { get; set; }

    public float CurrentChapter { get; set; }
    public float CurrentPage { get; set; }

    public float Score { get; set; } = 0;

    public AniObject.MediaEntryStatus Status { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime LastReadAt { get; set; }
}

/// <summary>
/// Represents a stored manga chapter file entry persisted in the MangaFiles table.
/// </summary>
[Table("MangaFiles")]
public class MangaFile
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int MangaId { get; set; }

    public float ChapterNumber { get; set; }

    [MaxLength(500)]
    public string FilePath { get; set; } = string.Empty;

    public DateTime LastModified { get; set; }
}

/// <summary>
/// Represents the Database Table for InviteCodes
/// </summary>
public class RegisterCode
{
    public int Id { get; set; }

    [MaxLength(8)]
    public string Code { get; set; } = string.Empty;
    
    public DateTime ExpiresAt { get; set; }
}

// --- API REQUESTS & RESPONSES ---

public record LoginResponse(string AccessToken, string RefreshToken, int ExpiresIn);
public record RegisterRequest(string Username, string Password, string InviteCode);
public record LoginRequest(string Username, string Password);
public record LibraryEntryRequest(int CurrentChapter, int CurrentPage, AniObject.MediaEntryStatus Status, int? Score);

public record ErrorRetryResponse(string Error, int RetryAfter);
public record MessageResponse(string Message);

// --- CLIENT RESULT WRAPPER ---

public record ApiError(string Message);
public record ApiResult<T>(T? Value, ApiError? Error = null);