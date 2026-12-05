using MySqlConnector;

namespace RakuHon.Server;

public static class Database
{
    // User operations
    
    public static async Task<User?> GetUserByUsernameAsync(string username)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Getting user with username {username} .");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = "SELECT Id, Username, PasswordHash, CreatedAt, LastLoginAt FROM Users WHERE Username = @username";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@username", username);
        
        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] Found user with username {username} in Database.");
            
            return new User
            {
                Id = reader.GetInt32(0),
                Username = reader.GetString(1),
                PasswordHash = reader.GetString(2),
                CreatedAt = reader.GetDateTime(3),
                LastLoginAt = reader.GetDateTime(4)
            };
        }
        
        if (Globals.IsDebug)
            Console.WriteLine($"[WARN] [Database] No user found with username {username} in Database.");
        
        return null;
    }
    
    public static async Task<int> CreateUserAsync(string username, string passwordHash)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Creating user with username {username} in Database.");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = @"
            INSERT INTO Users (Username, PasswordHash, CreatedAt, LastLoginAt) 
            VALUES (@username, @passwordHash, @createdAt, @lastLoginAt);
            SELECT LAST_INSERT_ID();";
        
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@username", username);
        cmd.Parameters.AddWithValue("@passwordHash", passwordHash);
        cmd.Parameters.AddWithValue("@createdAt", DateTime.UtcNow);
        cmd.Parameters.AddWithValue("@lastLoginAt", DateTime.UtcNow);
        
        var id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Created user with id {id} in Database.");
        
        return id;
    }
    
    public static async Task UpdateLastLoginAsync(int userId)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Updating last login for user with id {userId} in Database.");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = "UPDATE Users SET LastLoginAt = @lastLoginAt WHERE Id = @userId";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@lastLoginAt", DateTime.UtcNow);
        cmd.Parameters.AddWithValue("@userId", userId);
        
        await cmd.ExecuteNonQueryAsync();
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Updated last login for user with id {userId} in Database.");
    }
    
    // Manga operations
    public static async Task<Manga?> GetMangaByIdAsync(int id)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Getting manga info with id {id} .");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = @"
            SELECT Id, Title, Author, TotalChapters, CoverImageUrl, Description, Status, StoragePath, LastUpdated 
            FROM Manga 
            WHERE Id = @id";
        
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", id);
        
        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] Found manga with id {id} in Database.");
            
            return new Manga
            {
                Id = reader.GetInt32(0),
                Title = reader.GetString(1),
                Author = reader.IsDBNull(2) ? null : reader.GetString(2),
                TotalChapters = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                CoverImageUrl = reader.IsDBNull(4) ? null : reader.GetString(4),
                Description = reader.IsDBNull(5) ? null : reader.GetString(5),
                Status = Enum.Parse<AniObject.MediaStatus>(reader.GetString(6)),
                StoragePath = reader.IsDBNull(7) ? null : reader.GetString(7),
                LastUpdated = reader.GetDateTime(8)
            };
        }
        
        if (Globals.IsDebug)
            Console.WriteLine($"[WARN] [Database] Found no manga with id {id} in Database");
        
        return null;
    }
    
    public static async Task<List<Manga>> GetAllMangaAsync()
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Getting all manga info .");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = @"
            SELECT Id, Title, Author, TotalChapters, CoverImageUrl, Description, Status, StoragePath, LastUpdated 
            FROM Manga 
            ORDER BY Title";
        
        await using var cmd = new MySqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync();
        
        var manga = new List<Manga>();
        
        if (!reader.HasRows)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[WARN] [Database] No manga info found in Database.");
            return manga;
        }
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Found manga, parsing manga info.");
        
        while (await reader.ReadAsync())
        {
            manga.Add(new Manga
            {
                Id = reader.GetInt32(0),
                Title = reader.GetString(1),
                Author = reader.IsDBNull(2) ? null : reader.GetString(2),
                TotalChapters = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                CoverImageUrl = reader.IsDBNull(4) ? null : reader.GetString(4),
                Description = reader.IsDBNull(5) ? null : reader.GetString(5),
                Status = Enum.Parse<AniObject.MediaStatus>(reader.GetString(6)),
                StoragePath = reader.IsDBNull(7) ? null : reader.GetString(7),
                LastUpdated = reader.GetDateTime(8)
            });
            
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] Manga info parsed for {manga.LastOrDefault()?.Title}");
        }
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Got all manga info .");
        
        return manga;
    }
    
    public static async Task UpsertMangaAsync(Manga manga)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Upserting manga info with id {manga.Id} to Database.");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = @"
            INSERT INTO Manga (Id, Title, Author, TotalChapters, CoverImageUrl, Description, Status, StoragePath, LastUpdated)
            VALUES (@id, @title, @author, @totalChapters, @coverImageUrl, @description, @status, @storagePath, @lastUpdated)
            ON DUPLICATE KEY UPDATE
                Title = @title,
                Author = @author,
                TotalChapters = @totalChapters,
                CoverImageUrl = @coverImageUrl,
                Description = @description,
                Status = @status,
                StoragePath = @storagePath,
                LastUpdated = @lastUpdated";
        
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", manga.Id);
        cmd.Parameters.AddWithValue("@title", manga.Title);
        cmd.Parameters.AddWithValue("@author", (object?)manga.Author ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@totalChapters", (object?)manga.TotalChapters ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@coverImageUrl", (object?)manga.CoverImageUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@description", (object?)manga.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@status", manga.Status.ToString());
        cmd.Parameters.AddWithValue("@storagePath", (object?)manga.StoragePath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@lastUpdated", manga.LastUpdated);
        
        await cmd.ExecuteNonQueryAsync();
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Manga info upserted for id {manga.Id}.");
    }
    
    // Library operations
    public static async Task<List<LibraryEntry>> GetLibraryEntriesByUserIdAsync(int userId)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Getting library entries for user id {userId}.");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = @"
            SELECT 
                Id,
                UserId,
                MangaId,
                CurrentChapter,
                CurrentPage,
                Score,
                Status,
                StartedAt,
                LastReadAt
            FROM LibraryEntries
            WHERE UserId = @userId
            ORDER BY MangaId ASC";
        
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@userId", userId);
        
        await using var reader = await cmd.ExecuteReaderAsync();
        var entries = new List<LibraryEntry>();
        
        if (!reader.HasRows){
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] No library entries found for user id {userId}.");
            return entries;
        }
        
        while (await reader.ReadAsync())
        {
            entries.Add(new LibraryEntry
            {
                Id = reader.GetInt32(0),
                UserId = reader.GetInt32(1),
                MangaId = reader.GetInt32(2),
                CurrentChapter = reader.GetInt32(3),
                CurrentPage = reader.GetInt32(4),
                Score = reader.GetInt32(5),
                Status = Enum.Parse<AniObject.MediaEntryStatus>(reader.GetString(6)),
                StartedAt = reader.GetDateTime(7),
                LastReadAt = reader.GetDateTime(8)
            });
            
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] Library entry {entries.LastOrDefault()?.Id} parsed for user id {userId}.");
        }
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Got all library entries for user id {userId}.");
        
        return entries;
    }
    
    public static async Task UpdateProgressAsync(int userId, int mangaId, int chapter, int page, AniObject.MediaEntryStatus? status, int? score)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Updating progress for user id {userId} and manga id {mangaId}.");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
    
        var sql = @"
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
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Progress updated for user id {userId} and manga id {mangaId}.");
    }
    
    // File operations
    public static async Task<List<MangaFile>> GetFilesByMangaIdAsync(int mangaId)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Getting files for manga id {mangaId}.");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = @"
            SELECT Id, MangaId, ChapterNumber, FilePath, FileSizeBytes, LastModified
            FROM MangaFiles
            WHERE MangaId = @mangaId
            ORDER BY ChapterNumber";
        
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@mangaId", mangaId);
        
        await using var reader = await cmd.ExecuteReaderAsync();
        var files = new List<MangaFile>();
        
        if (!reader.HasRows){
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] No files found for manga id {mangaId}.");
            return files;
        }
        
        while (await reader.ReadAsync())
        {
            files.Add(new MangaFile
            {
                Id = reader.GetInt32(0),
                MangaId = reader.GetInt32(1),
                ChapterNumber = reader.GetInt32(2),
                FilePath = reader.GetString(3),
                LastModified = reader.GetDateTime(5)
            });

            if (Globals.IsDebug)
                Console.WriteLine($"[Database] File {files.LastOrDefault()?.ChapterNumber} parsed for manga id {mangaId}.");
        }
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Got all files for manga id {mangaId}.");

        return files;
    }
    
    public static async Task<MangaFile?> GetFileByMangaAndChapterAsync(int mangaId, int chapter)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Getting file for manga id {mangaId} and chapter {chapter}.");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = @"
            SELECT Id, MangaId, ChapterNumber, FilePath, FileSizeBytes, LastModified
            FROM MangaFiles
            WHERE MangaId = @mangaId AND ChapterNumber = @chapter";
        
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@mangaId", mangaId);
        cmd.Parameters.AddWithValue("@chapter", chapter);
        
        await using var reader = await cmd.ExecuteReaderAsync();
        
        if (!reader.HasRows)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] No file found for manga id {mangaId} and chapter {chapter}.");

            return null;
        }
        
        if (await reader.ReadAsync())
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] File {reader.GetInt32(2)} found for manga id {mangaId} and chapter {chapter}.");
            
            return new MangaFile
            {
                Id = reader.GetInt32(0),
                MangaId = reader.GetInt32(1),
                ChapterNumber = reader.GetInt32(2),
                FilePath = reader.GetString(3),
                LastModified = reader.GetDateTime(5)
            }; ;
        }
        
        if (Globals.IsDebug)
            Console.WriteLine($"[WARN] [Database] No file found for manga id {mangaId} and chapter {chapter}.");
        
        return null;
    }
    
    public static async Task UpsertFileAsync(MangaFile file)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Upserting file for manga id {file.MangaId} and chapter {file.ChapterNumber}.");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = @"
            INSERT INTO MangaFiles (MangaId, ChapterNumber, FilePath, FileSizeBytes, LastModified)
            VALUES (@mangaId, @chapterNumber, @filePath, @fileSizeBytes, @lastModified)
            ON DUPLICATE KEY UPDATE
                FilePath = @filePath,
                FileSizeBytes = @fileSizeBytes,
                LastModified = @lastModified";
        
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@mangaId", file.MangaId);
        cmd.Parameters.AddWithValue("@chapterNumber", file.ChapterNumber);
        cmd.Parameters.AddWithValue("@filePath", file.FilePath);
        cmd.Parameters.AddWithValue("@lastModified", file.LastModified);
        
        await cmd.ExecuteNonQueryAsync();
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] File for manga id {file.MangaId} and chapter {file.ChapterNumber} upserted.");
    }
    
    public static async Task DeleteFileAsync(int id)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Deleting file with id {id} .");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = "DELETE FROM MangaFiles WHERE Id = @id";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", id);
        
        await cmd.ExecuteNonQueryAsync();
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] File with id {id} deleted .");
    }

    public static async Task RemoveUserAsync(int? userId)
    {
        if (userId == null)
            return;
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Deleting user with id {userId} .");
        
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        var sql = "DELETE FROM Users WHERE Id = @userId";

        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@userId", userId);

        await cmd.ExecuteNonQueryAsync();

        if (Globals.IsDebug)
            Console.WriteLine($"[Database] User with id {userId} deleted.");
    }
}