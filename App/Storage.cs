using System.Text.Json;

namespace RakuHon;

public static class Storage
{
    public static string Root => FileSystem.AppDataDirectory;
    public static string Chapters => Path.Combine(Root, "preloaded");
    public static string Temp => FileSystem.CacheDirectory;

    public static string MangaDir(string mangaId) =>
        EnsureDir(Path.Combine(Chapters, mangaId));

    static string EnsureDir(string path)
    {
        Directory.CreateDirectory(path);
        return path;
    }

    // Atomic write: temp file + move, so a crash mid-download never leaves a corrupt page
    public static async Task WriteBytesAsync(string path, byte[] data, CancellationToken ct = default)
    {
        EnsureDir(Path.GetDirectoryName(path)!);
        var tmp = Temp + ".tmp";
        await File.WriteAllBytesAsync(tmp, data, ct);
        File.Move(tmp, path, overwrite: true);
    }

    public static Task<byte[]> ReadBytesAsync(string path, CancellationToken ct = default) =>
        File.ReadAllBytesAsync(path, ct);

    public static async Task WriteJsonAsync<T>(string path, T value, CancellationToken ct = default)
    {
        EnsureDir(Path.GetDirectoryName(path)!);
        var tmp = Temp + ".tmp";
        await using (var stream = File.Create(tmp))
            await JsonSerializer.SerializeAsync(stream, value, cancellationToken: ct);
        File.Move(tmp, path, overwrite: true);
    }

    public static async Task<T?> ReadJsonAsync<T>(string path, CancellationToken ct = default)
    {
        if (!File.Exists(path))
            return default;
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<T>(stream, cancellationToken: ct);
    }
}