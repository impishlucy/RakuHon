using SQLite;

namespace RakuHon;

[Table("users")]
public class User
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;
    
    public DateTime CreatedAt { get; set; }
    public DateTime LastLoginAt { get; set; }
}

[Table("manga")]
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
    
    public DateTime LastUpdated { get; set; }
}

[Table("library_entries")]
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

[Table("manga_files")]
public class MangaFile
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    
    [Indexed]
    public int MangaId { get; set; }
    
    public int ChapterNumber { get; set; }
    
    [MaxLength(500)]
    public string LocalPath { get; set; } = string.Empty;
    
    public long FileSizeBytes { get; set; }
    
    public DateTime DownloadedAt { get; set; }
}

[Table("settings")]
public class Setting
{
    [PrimaryKey]
    public string Key { get; set; } = string.Empty;
    
    public string Value { get; set; } = string.Empty;
}

// DTOs (shared with server)
public class MangaDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Author { get; set; }
    public int? TotalChapters { get; set; }
    public string? CoverImageUrl { get; set; }
    public string? Description { get; set; }
    public AniObject.MediaStatus Status { get; set; }
}

public class LibraryEntryDto
{
    public int MangaId { get; set; }
    public string MangaTitle { get; set; } = string.Empty;
    public int CurrentChapter { get; set; }
    public int CurrentPage { get; set; }
    public int? Score { get; set; }
    public AniObject.MediaEntryStatus Status { get; set; }
    public DateTime LastReadAt { get; set; }
}

public class ChapterDto
{
    public int ChapterNumber { get; set; }
    public long FileSizeBytes { get; set; }
    public DateTime LastModified { get; set; }
}

public class AuthResponse
{
    public string Token { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
}