using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Kavita.AniListNet.Objects;

namespace RakuHon;

[Table("Users")]
public class User
{
    [Key]
    public int Id { get; set; }

    [MaxLength(255)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(255)]
    [JsonIgnore]
    public string PasswordHash { get; set; } = string.Empty;

    [JsonIgnore]
    public List<MangaListEntry> Library { get; set; } = new();
}

[Table("Manga")]
public class Manga
{
    [Key]
    public int Id { get; set; }

    [MaxLength(500)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Status { get; set; } = MediaStatus.NotYetReleased.ToString();

    public string Description { get; set; } = string.Empty;

    public int? Chapters { get; set; }
    public int? Volumes { get; set; }

    [MaxLength(500)]
    public string CoverUrl { get; set; } = string.Empty;

    [Column("Genres")]
    public string GenresJson { get; set; } = "[]";

    [MaxLength(1000)]
    public string StoragePath { get; set; } = string.Empty;

    [NotMapped]
    public List<string> Genres
    {
        get => System.Text.Json.JsonSerializer.Deserialize<List<string>>(GenresJson) ?? new();
        set => GenresJson = System.Text.Json.JsonSerializer.Serialize(value);
    }
}

[Table("MangaList")]
public class MangaListEntry
{
    [Key]
    public int Id { get; set; }

    public int UserId { get; set; }
    public int MangaId { get; set; }

    [MaxLength(50)]
    public string Status { get; set; } = MediaEntryStatus.Current.ToString();

    public float Score { get; set; }

    [MaxLength(50)]
    public string ScoreFormat { get; set; } = UserScoreFormat.Point10.ToString();

    public int Progress { get; set; }

    [JsonIgnore]
    public User? User { get; set; }

    [JsonIgnore]
    public Manga? Manga { get; set; }
}

[Table("MangaFiles")]
public class MangaFile
{
    [Key]
    public int Id { get; set; }

    public int MangaId { get; set; }

    public int Chapter { get; set; }

    [MaxLength(1000)]
    public string FilePath { get; set; } = string.Empty;

    [JsonIgnore]
    public Manga? Manga { get; set; }
}

public static class EnumExtensions
{
    public static string ToDbString(this Enum value) => value.ToString();
    public static T ToEnum<T>(this string? value) where T : struct, Enum
        => Enum.TryParse<T>(value, true, out var result) ? result : default;
    public static T ToEnum<T>(this string? value, T fallback) where T : struct, Enum
        => Enum.TryParse<T>(value, true, out var result) ? result : fallback;
}