using System.Security.Cryptography;

namespace RakuHon;

public static class Storage
{
    const string chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    
    public static string Root => FileSystem.AppDataDirectory;
    public static string Manga => Path.Combine(Root, "manga");
    public static string Covers => Path.Combine(Root, "covers");
    public static string Temp => FileSystem.CacheDirectory;

    public static string CheckMangaDir(string mangaId) =>
        EnsureDir(Path.Combine(Manga, mangaId));
    public static string CheckCoverDir(string mangaId) =>
        EnsureDir(Path.Combine(Manga, mangaId));

    public static string EnsureDir(string path)
    {
        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
        }
        return path;
    }
    
    public static string GetMangaDir(string mangaId) =>
        Path.Combine(Manga, mangaId);
    
    public static string GetCoverDir(string mangaId) =>
        Path.Combine(Covers, mangaId);

    public static async Task WriteBytesAsync(string path, byte[] data, CancellationToken ct = default)
    {
        EnsureDir(Path.GetDirectoryName(path)!);
        var tmp = Temp + RandomNumberGenerator.GetString(chars, 12) + ".tmp";
        await File.WriteAllBytesAsync(tmp, data, ct);
        File.Move(tmp, path, overwrite: true);
    }

    public static Task<byte[]> ReadBytesAsync(string path, CancellationToken ct = default) =>
        File.ReadAllBytesAsync(path, ct);
}