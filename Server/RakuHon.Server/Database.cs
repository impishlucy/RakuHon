using MySqlConnector;

namespace RakuHon.Server;

public static class Database
{
    // User operations
    public static async Task<User?> GetUserByIdAsync(int id)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = "SELECT Id, Username, PasswordHash, CreatedAt, LastLoginAt FROM Users WHERE Id = @id";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", id);
        
        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return new User
            {
                Id = reader.GetInt32(0),
                Username = reader.GetString(1),
                PasswordHash = reader.GetString(2),
                CreatedAt = reader.GetDateTime(3),
                LastLoginAt = reader.GetDateTime(4)
            };
        }
        
        return null;
    }
    
    public static async Task<User?> GetUserByUsernameAsync(string username)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = "SELECT Id, Username, PasswordHash, CreatedAt, LastLoginAt FROM Users WHERE Username = @username";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@username", username);
        
        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return new User
            {
                Id = reader.GetInt32(0),
                Username = reader.GetString(1),
                PasswordHash = reader.GetString(2),
                CreatedAt = reader.GetDateTime(3),
                LastLoginAt = reader.GetDateTime(4)
            };
        }
        
        return null;
    }
    
    public static async Task<int> CreateUserAsync(string username, string passwordHash)
    {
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
        return id;
    }
    
    public static async Task UpdateLastLoginAsync(int userId)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = "UPDATE Users SET LastLoginAt = @lastLoginAt WHERE Id = @userId";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@lastLoginAt", DateTime.UtcNow);
        cmd.Parameters.AddWithValue("@userId", userId);
        
        await cmd.ExecuteNonQueryAsync();
    }
    
    // Manga operations
    public static async Task<Manga?> GetMangaByIdAsync(int id)
    {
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
        
        return null;
    }
    
    public static async Task<List<Manga>> GetAllMangaAsync()
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = @"
            SELECT Id, Title, Author, TotalChapters, CoverImageUrl, Description, Status, StoragePath, LastUpdated 
            FROM Manga 
            ORDER BY Title";
        
        await using var cmd = new MySqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync();
        
        var manga = new List<Manga>();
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
        }
        
        return manga;
    }
    
    public static async Task UpsertMangaAsync(Manga manga)
    {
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
    }
    
    // Library operations
    public static async Task<List<LibraryEntryDto>> GetLibraryByUserIdAsync(int userId)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = @"
            SELECT 
                le.MangaId,
                m.Title,
                le.CurrentChapter,
                le.CurrentPage,
                le.Score,
                le.Status,
                le.LastReadAt
            FROM LibraryEntries le
            JOIN Manga m ON le.MangaId = m.Id
            WHERE le.UserId = @userId
            ORDER BY le.LastReadAt DESC";
        
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@userId", userId);
        
        await using var reader = await cmd.ExecuteReaderAsync();
        var entries = new List<LibraryEntryDto>();
        
        while (await reader.ReadAsync())
        {
            entries.Add(new LibraryEntryDto
            {
                MangaId = reader.GetInt32(0),
                MangaTitle = reader.GetString(1),
                CurrentChapter = reader.GetInt32(2),
                CurrentPage = reader.GetInt32(3),
                Score = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                Status = Enum.Parse<AniObject.MediaEntryStatus>(reader.GetString(5)),
                LastReadAt = reader.GetDateTime(6)
            });
        }
        
        return entries;
    }
    
    public static async Task UpdateProgressAsync(int userId, int mangaId, int chapter, int page, AniObject.MediaEntryStatus? status, int? score)
    {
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
    }
    
    // File operations
    public static async Task<List<MangaFile>> GetFilesByMangaIdAsync(int mangaId)
    {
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
        }
        
        return files;
    }
    
    public static async Task<MangaFile?> GetFileByMangaAndChapterAsync(int mangaId, int chapter)
    {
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
        if (await reader.ReadAsync())
        {
            return new MangaFile
            {
                Id = reader.GetInt32(0),
                MangaId = reader.GetInt32(1),
                ChapterNumber = reader.GetInt32(2),
                FilePath = reader.GetString(3),
                LastModified = reader.GetDateTime(5)
            };
        }
        
        return null;
    }
    
    public static async Task UpsertFileAsync(MangaFile file)
    {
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
    }
    
    public static async Task DeleteFileAsync(int id)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
        
        var sql = "DELETE FROM MangaFiles WHERE Id = @id";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", id);
        
        await cmd.ExecuteNonQueryAsync();
    }
    
    // Add this method inside your Database class:
    public static async Task RemoveLibraryEntryAsync(int userId, int mangaId)
    {
        await using var connection = DB.GetConnection();
        await connection.OpenAsync();
    
        var sql = "DELETE FROM LibraryEntries WHERE UserId = @userId AND MangaId = @mangaId";
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@userId", userId);
        cmd.Parameters.AddWithValue("@mangaId", mangaId);
    
        await cmd.ExecuteNonQueryAsync();
    }
}