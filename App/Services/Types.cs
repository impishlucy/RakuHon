using SQLite;

namespace RakuHon;

// --- CLASSES ---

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

[Table("Manga")]
public class Manga
{
    [PrimaryKey]
    public int Id { get; set; }

    [MaxLength(200)]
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

[Table("LibraryEntries")]
public class LibraryEntry
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int UserId { get; set; }

    [Indexed]
    public int MangaId { get; set; }

    public int CurrentChapter { get; set; }
    public int CurrentPage { get; set; }

    public int? Score { get; set; }

    public AniObject.MediaEntryStatus Status { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime LastReadAt { get; set; }
}

[Table("MangaFiles")]
public class MangaFile
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int MangaId { get; set; }

    public int ChapterNumber { get; set; }

    [MaxLength(500)]
    public string FilePath { get; set; } = string.Empty;

    public DateTime LastModified { get; set; }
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