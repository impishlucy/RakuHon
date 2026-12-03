using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace RakuHon.Server;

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
    
    public ICollection<LibraryEntry>? LibraryEntries { get; set; }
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
    
    public User? User { get; set; }
    public Manga? Manga { get; set; }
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
    
    public long FileSizeBytes { get; set; }
    
    public DateTime LastModified { get; set; }
    
    public Manga? Manga { get; set; }
}

// DTOs for API responses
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

public record AuthResponse(string Token, int UserId, string Username);
public record RegisterRequest(string Username, string Password);
public record LoginRequest(string Username, string Password);
public record ProgressRequest(int Chapter, int Page);