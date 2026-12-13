using System.Globalization;
using System.Security.Cryptography;
using MySqlConnector;

namespace RakuHon.Server;

/// <summary>
/// Asynchronous database access for users, manga, library progress and file metadata.
/// </summary>
public static class Database
{
    static string Str(MySqlDataReader r, int i) => r.IsDBNull(i) ? string.Empty : r.GetString(i);
    static float Float(MySqlDataReader r, int i) => r.IsDBNull(i) ? 0f : r.GetFloat(i);
    static int Int(MySqlDataReader r, int i) => r.IsDBNull(i) ? 0 : r.GetInt32(i);

    static TEnum ParseEnum<TEnum>(MySqlDataReader r, int i) where TEnum : struct
        => Enum.TryParse<TEnum>(Str(r, i), true, out var v) ? v : default;

    // ---------------- Users ----------------

    /// <summary>Retrieves a user by username.</summary>
    public static async Task<User?> GetUserByUsernameAsync(string username)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = "SELECT Id, Username, PasswordHash, CreatedAt, LastLoginAt FROM Users WHERE Username = @username";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@username", username);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;

        return new User
        {
            Id = reader.GetInt32(0),
            Username = reader.GetString(1),
            PasswordHash = reader.GetString(2),
            CreatedAt = reader.GetDateTime(3),
            LastLoginAt = reader.GetDateTime(4)
        };
    }

    /// <summary>0 = first user, 1 = invite codes available, -1 = registration closed.</summary>
    public static async Task<int> CanUserRegisterAsync()
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        await using (var userCmd = new MySqlCommand("SELECT COUNT(*) FROM Users", connection))
        {
            var users = Convert.ToInt32(await userCmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
            if (users == 0)
                return 0;
        }

        await using var codeCmd = new MySqlCommand("SELECT COUNT(*) FROM RegisterCodes", connection);
        var codes = Convert.ToInt32(await codeCmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture);

        return codes > 0 ? 1 : -1;
    }

    /// <summary>Creates a user. Returns new id, -1 invalid/missing invite, -2 expired invite.</summary>
    public static async Task<int> CreateUserAsync(string username, string passwordHash, string inviteCode)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        int userCount;
        await using (var countCmd = new MySqlCommand("SELECT COUNT(*) FROM Users", connection))
            userCount = Convert.ToInt32(await countCmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture);

        if (userCount != 0)
        {
            string code;
            DateTime expires;

            const string codeSql = "SELECT Code, ExpiresAt FROM RegisterCodes WHERE Code = @code";
            await using (var codeCmd = new MySqlCommand(codeSql, connection))
            {
                codeCmd.Parameters.AddWithValue("@code", inviteCode);
                await using var reader = await codeCmd.ExecuteReaderAsync();

                if (!await reader.ReadAsync())
                    return -1;

                code = reader.GetString(0);
                expires = reader.GetDateTime(1);
            }

            if (expires < DateTime.UtcNow)
            {
                await DeleteInviteCodeAsync(connection, code);
                return -2;
            }

            await DeleteInviteCodeAsync(connection, code);
        }

        const string insertSql = @"
            INSERT INTO Users (Username, PasswordHash, CreatedAt, LastLoginAt)
            VALUES (@username, @passwordHash, @createdAt, @lastLoginAt);
            SELECT LAST_INSERT_ID();";

        await using var insertCmd = new MySqlCommand(insertSql, connection);
        insertCmd.Parameters.AddWithValue("@username", username);
        insertCmd.Parameters.AddWithValue("@passwordHash", passwordHash);
        insertCmd.Parameters.AddWithValue("@createdAt", DateTime.UtcNow);
        insertCmd.Parameters.AddWithValue("@lastLoginAt", DateTime.UtcNow);

        return Convert.ToInt32(await insertCmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    /// <summary>Creates a two-hour invite code.</summary>
    public static async Task<string> CreateNewInviteCodeAsync()
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var inviteCode = RandomNumberGenerator.GetString(chars, 8);

        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = "INSERT INTO RegisterCodes (Code, ExpiresAt) VALUES (@code, @expires)";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@code", inviteCode);
        cmd.Parameters.AddWithValue("@expires", DateTime.UtcNow.AddHours(2));
        await cmd.ExecuteNonQueryAsync();

        return inviteCode;
    }

    /// <summary>Gets all invite codes.</summary>
    public static async Task<List<RegisterCode>> GetAllInvitesAsync()
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = "SELECT Id, Code, ExpiresAt FROM RegisterCodes ORDER BY Id";
        await using var cmd = new MySqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync();

        var codes = new List<RegisterCode>();
        while (await reader.ReadAsync())
        {
            codes.Add(new RegisterCode
            {
                Id = reader.GetInt32(0),
                Code = reader.GetString(1),
                ExpiresAt = reader.GetDateTime(2)
            });
        }

        return codes;
    }

    /// <summary>Deletes an invite code.</summary>
    public static async Task DeleteInviteCodeAsync(string inviteCode)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        await DeleteInviteCodeAsync(connection, inviteCode);
    }

    // Reuses an already-open connection so no nested connection is needed.
    static async Task DeleteInviteCodeAsync(MySqlConnection connection, string inviteCode)
    {
        const string sql = "DELETE FROM RegisterCodes WHERE Code = @code";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@code", inviteCode);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Updates a user's password hash.</summary>
    public static async Task UpdatePasswordAsync(int id, string passwordHash)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = "UPDATE Users SET PasswordHash = @passwordHash WHERE Id = @id";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@passwordHash", passwordHash);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Stamps the user's last login.</summary>
    public static async Task UpdateLastLoginAsync(int userId)
    {
        try
        {
            await using var connection = DB.GetConnection();
            await connection.OpenAsync();

            const string sql = "UPDATE Users SET LastLoginAt = @lastLoginAt WHERE Id = @userId";
            await using var cmd = new MySqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@lastLoginAt", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@userId", userId);
            await cmd.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] [Database] UpdateLastLogin {userId}: {ex.Message}");
        }
    }

    /// <summary>Deletes a user.</summary>
    public static async Task RemoveUserAsync(int? userId)
    {
        if (userId is null)
            return;

        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = "DELETE FROM Users WHERE Id = @userId";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@userId", userId);
        await cmd.ExecuteNonQueryAsync();
    }

    // ---------------- Manga ----------------

    const string MangaColumns =
        "Id, Title, Author, TotalChapters, CoverImageUrl, BannerImageUrl, Description, Status, StoragePath, LastUpdated, IsAdult";

    static Manga ReadManga(MySqlDataReader r) => new()
    {
        Id = r.GetInt32(0),
        Title = Str(r, 1),
        Author = Str(r, 2),
        TotalChapters = Float(r, 3),
        CoverImageUrl = Str(r, 4),
        BannerImageUrl = Str(r, 5),
        Description = Str(r, 6),
        Status = ParseEnum<AniObject.MediaStatus>(r, 7),
        StoragePath = Str(r, 8),
        LastUpdated = r.GetDateTime(9),
        IsAdult = r.GetBoolean(10)
    };

    /// <summary>Gets a manga by its storage folder.</summary>
    public static async Task<Manga?> GetMangaByStoragePathAsync(string path)
    {
        try
        {
            await using var connection = DB.GetConnection();
            await connection.OpenAsync();

            var sql = $"SELECT {MangaColumns} FROM Manga WHERE StoragePath = @path LIMIT 1";
            await using var cmd = new MySqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@path", path);

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? ReadManga(reader) : null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] [Database] GetMangaByStoragePath {path}: {ex.Message}");
            return null;
        }
    }

    /// <summary>Gets all manga ordered by title.</summary>
    public static async Task<List<Manga>> GetAllMangaAsync()
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        var sql = $"SELECT {MangaColumns} FROM Manga ORDER BY Title"; 
        await using var cmd = new MySqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync();

        var manga = new List<Manga>();
        while (await reader.ReadAsync())
            manga.Add(ReadManga(reader));

        return manga;
    }

    /// <summary>Inserts or updates a manga.</summary>
    public static async Task UpsertMangaAsync(Manga manga)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = @"
            INSERT INTO Manga (Id, Title, Author, TotalChapters, CoverImageUrl, BannerImageUrl, Description, Status, StoragePath, LastUpdated)
            VALUES (@id, @title, @author, @totalChapters, @coverImageUrl, @bannerImageUrl, @description, @status, @storagePath, @lastUpdated)
            ON DUPLICATE KEY UPDATE
                Title = @title,
                Author = @author,
                TotalChapters = @totalChapters,
                CoverImageUrl = @coverImageUrl,
                BannerImageUrl = @bannerImageUrl,
                Description = @description,
                Status = @status,
                StoragePath = @storagePath,
                LastUpdated = @lastUpdated";

        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", manga.Id);
        cmd.Parameters.AddWithValue("@title", manga.Title);
        cmd.Parameters.AddWithValue("@author", (object?)manga.Author ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@totalChapters", manga.TotalChapters);
        cmd.Parameters.AddWithValue("@coverImageUrl", (object?)manga.CoverImageUrl ?? DBNull.Value);   
        cmd.Parameters.AddWithValue("@bannerImageUrl", (object?)manga.BannerImageUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@description", (object?)manga.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@status", manga.Status.ToString());
        cmd.Parameters.AddWithValue("@storagePath", (object?)manga.StoragePath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@lastUpdated", manga.LastUpdated);

        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Raises TotalChapters only if the supplied chapter is higher.</summary>
    public static async Task UpdateMangaChapterAsync(int manga, float chapter)
    {
        try
        {
            await using var connection = DB.GetConnection();
            await connection.OpenAsync();

            const string selectSql = "SELECT TotalChapters FROM Manga WHERE Id = @id";
            await using (var selectCmd = new MySqlCommand(selectSql, connection))
            {
                selectCmd.Parameters.AddWithValue("@id", manga);
                var result = await selectCmd.ExecuteScalarAsync();

                if (result is null || result == DBNull.Value)
                    return;

                var current = Convert.ToSingle(result, CultureInfo.InvariantCulture);
                if (chapter <= current)
                    return;
            }

            const string updateSql = "UPDATE Manga SET TotalChapters = @chapter WHERE Id = @id";
            await using var updateCmd = new MySqlCommand(updateSql, connection);
            updateCmd.Parameters.AddWithValue("@chapter", chapter);
            updateCmd.Parameters.AddWithValue("@id", manga);
            await updateCmd.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] [Database] UpdateMangaChapter {manga} -> {chapter}: {ex.Message}");
        }
    }

    // ---------------- Library ----------------

    /// <summary>Gets all library entries for a user.</summary>
    public static async Task<List<LibraryEntry>> GetLibraryEntriesByUserIdAsync(int userId)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = @"
            SELECT Id, UserId, MangaId, CurrentChapter, CurrentPage, Score, Status, StartedAt, LastReadAt
            FROM LibraryEntries
            WHERE UserId = @userId
            ORDER BY MangaId ASC";

        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@userId", userId);
        await using var reader = await cmd.ExecuteReaderAsync();

        var entries = new List<LibraryEntry>();
        while (await reader.ReadAsync())
        {
            entries.Add(new LibraryEntry
            {
                Id = reader.GetInt32(0),
                UserId = reader.GetInt32(1),
                MangaId = reader.GetInt32(2),
                CurrentChapter = Float(reader, 3),
                CurrentPage = Int(reader, 4),
                Score = Int(reader, 5),
                Status = ParseEnum<AniObject.MediaEntryStatus>(reader, 6),
                StartedAt = reader.GetDateTime(7),
                LastReadAt = reader.GetDateTime(8)
            });
        }

        return entries;
    }

    /// <summary>Inserts or updates reading progress.</summary>
    public static async Task UpdateProgressAsync(int userId, int mangaId, int chapter, int page,
        AniObject.MediaEntryStatus? status, int? score)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = @"
            INSERT INTO LibraryEntries (UserId, MangaId, CurrentChapter, CurrentPage, Score, Status, LastReadAt)
            VALUES (@userId, @mangaId, @chapter, @page, @score, @status, @lastReadAt)
            ON DUPLICATE KEY UPDATE
                CurrentChapter = @chapter,
                CurrentPage = @page,
                Score = @score,
                Status = @status,
                LastReadAt = @lastReadAt";

        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@userId", userId);
        cmd.Parameters.AddWithValue("@mangaId", mangaId);
        cmd.Parameters.AddWithValue("@chapter", chapter);
        cmd.Parameters.AddWithValue("@page", page);
        cmd.Parameters.AddWithValue("@score", (object?)score ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@status", status?.ToString() ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@lastReadAt", DateTime.UtcNow);

        await cmd.ExecuteNonQueryAsync();
    }

    // ---------------- Files ----------------
    
    /// <summary>Gets all files for a all manga ordered by manga name and chapter.</summary>
    public static async Task<List<MangaFile>> GetAllMangaFiles()
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = @"
            SELECT Id, MangaId, ChapterNumber, LastModified
            FROM MangaFiles
            ORDER BY MangaId, ChapterNumber";

        await using var cmd = new MySqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync();

        var files = new List<MangaFile>();
        while (await reader.ReadAsync())
        {
            files.Add(new MangaFile
            {
                Id = reader.GetInt32(0),
                MangaId = reader.GetInt32(1),
                ChapterNumber = reader.GetFloat(2),
                LastModified = reader.GetDateTime(4)
            });
        }

        return files;
    }


    /// <summary>Gets all files for a manga ordered by chapter.</summary>
    public static async Task<List<MangaFile>> GetFilesByMangaIdAsync(int mangaId)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = @"
            SELECT Id, MangaId, ChapterNumber, FilePath, LastModified
            FROM MangaFiles
            WHERE MangaId = @mangaId
            ORDER BY ChapterNumber";

        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@mangaId", mangaId);
        await using var reader = await cmd.ExecuteReaderAsync();

        var files = new List<MangaFile>();
        while (await reader.ReadAsync())
        {
            files.Add(new MangaFile
            {
                Id = reader.GetInt32(0),
                MangaId = reader.GetInt32(1),
                ChapterNumber = reader.GetFloat(2),
                FilePath = reader.GetString(3),
                LastModified = reader.GetDateTime(4)
            });
        }

        return files;
    }

    /// <summary>Gets one file by manga and chapter.</summary>
    public static async Task<MangaFile?> GetFileByMangaAndChapterAsync(int mangaId, float chapter)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = @"
            SELECT Id, MangaId, ChapterNumber, FilePath, LastModified
            FROM MangaFiles
            WHERE MangaId = @mangaId AND ChapterNumber = @chapter
            LIMIT 1";

        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@mangaId", mangaId);
        cmd.Parameters.AddWithValue("@chapter", chapter);
        await using var reader = await cmd.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return null;

        return new MangaFile
        {
            Id = reader.GetInt32(0),
            MangaId = reader.GetInt32(1),
            ChapterNumber = reader.GetFloat(2),
            FilePath = reader.GetString(3),
            LastModified = reader.GetDateTime(4)
        };
    }

    /// <summary>Inserts or updates a file record.</summary>
    public static async Task UpsertFileAsync(MangaFile file)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = @"
            INSERT INTO MangaFiles (MangaId, ChapterNumber, FilePath, LastModified)
            VALUES (@mangaId, @chapterNumber, @filePath, @lastModified)
            ON DUPLICATE KEY UPDATE
                FilePath = @filePath,
                ChapterNumber = @chapterNumber,
                LastModified = @lastModified";

        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@mangaId", file.MangaId);
        cmd.Parameters.AddWithValue("@chapterNumber", file.ChapterNumber);
        cmd.Parameters.AddWithValue("@filePath", file.FilePath);
        cmd.Parameters.AddWithValue("@lastModified", file.LastModified);

        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Deletes a file record.</summary>
    public static async Task DeleteFileAsync(int id)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        const string sql = "DELETE FROM MangaFiles WHERE Id = @id";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }
}