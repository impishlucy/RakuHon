using System.Security.Cryptography;
using MySqlConnector;

namespace RakuHon.Server;

/// <summary>
/// Provides asynchronous database access operations for users, manga records, library progress, and manga file metadata.
/// </summary>
public static class Database
{
    // User operations

    /// <summary>
    /// Asynchronously retrieves a user from the database by username.
    /// </summary>
    /// <param name="username">The username to search for.</param>
    /// <returns>A task representing the asynchronous operation. The task result contains the matching user if found; otherwise, null.</returns>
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

        connection.CloseAsync().GetAwaiter();
        return null;
    }

    /// <summary>
    /// Asynchronously looks if a user is present or if not, if codes exist in the database.
    /// </summary>
    /// <param name="user">The User object from the updated user object..</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task<int> CanUserRegisterAsync()
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Checking if user can register.");

        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        var sql = @"
            SELECT u.Username, r.Code
            FROM Users as u, RegisterCodes as r";

        await using var cmd = new MySqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync();

        if (!reader.HasRows)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] First user, allowing registration.");
            connection.CloseAsync().GetAwaiter();
            return 0;
        }

        if (await reader.ReadAsync())
        {

            var code = reader.GetString(1);

            if (string.IsNullOrEmpty(code))
            {
                Console.WriteLine($"[ERROR] [Database] Registration code is null or empty ?!?");
                // How even ? I guess better safe than sorry
                connection.CloseAsync().GetAwaiter();
                return -1;
            }

            if (Globals.IsDebug)
                Console.WriteLine($"[Database] Has invite codes, allowing registration.");
            connection.CloseAsync().GetAwaiter();
            return 1;
        }

        // How can we even get here? SQL Failure i guess ?
        Console.WriteLine($"[ERROR] [Database] Failed to read data from database.");
        connection.CloseAsync().GetAwaiter();
        return -1;
    }

    /// <summary>
    /// Asynchronously creates a new user record in the database with the specified username and password hash.
    /// </summary>
    /// <param name="username">The username for the new user.</param>
    /// <param name="passwordHash">The hashed password to store for the new user.</param>
    /// <param name="inviteCode">The optional invite code to check if the user is invited.</param>
    /// <returns>A task representing the asynchronous operation. The task result contains the generated user ID.</returns>
    public static async Task<int> CreateUserAsync(string username, string passwordHash, string inviteCode)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Creating user with username {username} in Database.");

        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        var sql = @"SELECT * 
                    FROM Users;";

        await using var cmd1 = new MySqlCommand(sql, connection);
        var id = Convert.ToInt32(await cmd1.ExecuteScalarAsync());

        if (id != 0) // Not the first user = requires invite code
        {
            sql = @"SELECT * 
                    FROM RegisterCodes 
                    WHERE Code = @code;";

            await using var cmd2 = new MySqlCommand(sql, connection);
            cmd2.Parameters.AddWithValue("@code", inviteCode);

            await using var reader = await cmd2.ExecuteReaderAsync();

            bool isValid = false;

            if (!reader.HasRows)
            {
                // Admin has no invite codes set up.
                connection.CloseAsync().GetAwaiter();
                return -1;
            }

            if (await reader.ReadAsync())
            {
                var code = reader.GetString(1);

                if (code != inviteCode)
                {
                    // This Code does not match.
                    return -1;
                }

                var validUntil = reader.GetDateTime(2);

                if (validUntil < DateTime.UtcNow)
                {
                    // This Code has expired.
                    await DeleteInviteCodeAsync(code);
                    connection.CloseAsync().GetAwaiter();
                    return -2;
                }

                // Code is valid, delete the code and create the user.
                isValid = true;
                await DeleteInviteCodeAsync(code);
            }

            if (!isValid)
            {
                connection.CloseAsync().GetAwaiter();
                return -1;
            }

        }

        sql = @"
            INSERT INTO Users (Username, PasswordHash, CreatedAt, LastLoginAt) 
            VALUES (@username, @passwordHash, @createdAt, @lastLoginAt);
            SELECT LAST_INSERT_ID() FROM Users;";

        await using var cmd3 = new MySqlCommand(sql, connection);
        cmd3.Parameters.AddWithValue("@username", username);
        cmd3.Parameters.AddWithValue("@passwordHash", passwordHash);
        cmd3.Parameters.AddWithValue("@createdAt", DateTime.UtcNow);
        cmd3.Parameters.AddWithValue("@lastLoginAt", DateTime.UtcNow);

        id = Convert.ToInt32(await cmd3.ExecuteScalarAsync());

        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Created user with id {id} in Database.");

        connection.CloseAsync().GetAwaiter();
        return id;
    }

    /// <summary>
    /// Asynchronously creates a new invite code in the database.
    /// </summary>
    /// <returns>A task representing the asynchronous operation, that contains the new invite code.</returns>
    public static async Task<string> CreateNewInviteCodeAsync()
    {

        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Creating new invite code.");

        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        string inviteCode = RandomNumberGenerator.GetString(chars, 8);

        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        var sql = @"
            INSERT INTO RegisterCodes (Code, ExpiresAt) 
            VALUES (@code, @expires);";

        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@code", inviteCode);
        cmd.Parameters.AddWithValue("@expires", DateTime.UtcNow.AddHours(2));

        await cmd.ExecuteNonQueryAsync();

        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Created new invite code.");

        connection.CloseAsync().GetAwaiter();
        return inviteCode;
    }

    /// <summary>
    /// Asynchronously deletes a invite code record in the database.
    /// </summary>
    /// <returns>A task representing the asynchronous operation and a List of inviteCodes.</returns>
    public static async Task<List<RegisterCode>> GetAllInvitesAsync()
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Getting all invite codes.");

        List<RegisterCode> codes = new List<RegisterCode>();

        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        var sql = "SELECT * FROM RegisterCodes";

        await using var cmd = new MySqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            codes.Add(new RegisterCode
            {
                Id = reader.GetInt32(0),
                Code = reader.GetString(1),
                ExpiresAt = reader.GetDateTime(2)
            });
        }

        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Retrieved all invite codes.");

        connection.CloseAsync().GetAwaiter();

        return codes;
    }

    /// <summary>
    /// Asynchronously gets all invite codes in the database.
    /// </summary>
    /// <returns>A task representing the asynchronous operation, that contains a List of strings</returns>
    public static async Task DeleteInviteCodeAsync(string inviteCode)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Deleting invite code.");

        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        var sql = @"DELETE FROM RegisterCodes 
                WHERE Code = @code;";

        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@code", inviteCode);
        await cmd.ExecuteNonQueryAsync();

        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Deleted invite code.");

        connection.CloseAsync().GetAwaiter();
    }

    /// <summary>
    /// Asynchronously creates a new user record in the database with the specified username and password hash.
    /// </summary>
    /// <param name="id">The id of the user to update the password hash for.</param>
    /// <param name="passwordHash">The hashed password to update for the user.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task UpdatePasswordAsync(int id, string passwordHash)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Updating password hash for user {id}.");

        await using var connection = DB.GetConnection();
        await connection.OpenAsync();

        var sql = @"
            UPDATE Users 
            SET PasswordHash = @passwordHash
            WHERE Id = @id;";

        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@passwordHash", passwordHash);

        await cmd.ExecuteNonQueryAsync();

        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Updated password hash for user {id}.");

        connection.CloseAsync().GetAwaiter();
    }

    /// <summary>
    /// Asynchronously updates the last login timestamp for the specified user.
    /// </summary>
    /// <param name="userId">The identifier of the user whose last login timestamp should be updated.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task UpdateLastLoginAsync(int userId)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Updating last login for user with id {userId} in Database.");

        try
        {
            await using var connection = DB.GetConnection();
            await connection.OpenAsync();

            var sql = "UPDATE Users SET LastLoginAt = @lastLoginAt WHERE Id = @userId";
            await using var cmd = new MySqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@lastLoginAt", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@userId", userId);

            await cmd.ExecuteNonQueryAsync();
            connection.CloseAsync().GetAwaiter();
            
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] Updated last login for user with id {userId} in Database.");
        }
        catch (Exception ex)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] Failed to update last login for user with id {userId} in Database: {ex.Message}");
        }
    }

    // Manga operations

    /// <summary>
    /// Asynchronously retrieves a manga record from the database by its folder path.
    /// </summary>
    /// <param name="path">The path to the manga's storage folder.</param>
    /// <returns>A manga record if found; otherwise, null.</returns>
    public static async Task<Manga?> GetMangaByStoragePathAsync(string path)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Retreiving manga by storage path {path}.");

        try
        {
            await using var connection = DB.GetConnection();
            await connection.OpenAsync();

            var sql = "SELECT * FROM Manga WHERE StoragePath = @path";
            await using var cmd = new MySqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@path", path);
            await using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                connection.CloseAsync().GetAwaiter();
                return new Manga
                {
                    Id = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    Author = reader.GetString(2),
                    TotalChapters = reader.GetFloat(3),
                    CoverImageUrl = reader.GetString(4),
                    Description = reader.GetString(5),
                    Status = Enum.Parse<AniObject.MediaStatus>(reader.GetString(6)),
                    StoragePath = reader.GetString(7),
                    LastUpdated = reader.GetDateTime(8)
                };
            }
        }
        catch (Exception ex)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] Failed to retrieve manga by storage path {path}: {ex.Message}");
        }

        return null;
    }

    /// <summary>
    /// Asynchronously updates a mangas chapter record in the database if the passed id is higher then the db.
    /// </summary>
    /// <param name="manga">The id of the manga to update.</param>
    /// <param name="chapter">The new chapter number to set.</param>
    public static async Task UpdateMangaChapterAsync(int manga, float chapter)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Updating manga chapter to {chapter}.");
        
        try
        {
            var connection = DB.GetConnection();

            var sql = "SELECT TotalChapters FROM Manga WHERE Id = @id";
            var cmd = new MySqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@id", manga);
            var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                int totalChapters = reader.GetInt32(0);
                if (chapter > totalChapters)
                {
                    sql = "UPDATE Manga SET TotalChapters = @chapter WHERE Id = @id";
                    cmd = new MySqlCommand(sql, connection);
                    cmd.Parameters.AddWithValue("@chapter", chapter);
                    cmd.Parameters.AddWithValue("@id", manga);
                    await cmd.ExecuteScalarAsync();
                }
                await connection.CloseAsync();
                await reader.CloseAsync();
            }
            else
            {
                if (Globals.IsDebug)
                    Console.WriteLine($"[Database] Failed to find manga with id {manga}");
                await connection.CloseAsync();
                await reader.CloseAsync();
            }
        }
        catch (Exception ex)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] Failed to update manga chapter to {chapter}: {ex.Message}");
        }
    }

    /// <summary>
    /// Asynchronously retrieves all manga records from the database, ordered by title.
    /// </summary>
    /// <returns>A task representing the asynchronous operation. The task result contains a list of all manga records, or an empty list if no records are found.</returns>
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
            
            connection.CloseAsync().GetAwaiter();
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
                Author = reader.GetString(2),
                TotalChapters = reader.GetFloat(3),
                CoverImageUrl = reader.GetString(4),
                Description = reader.GetString(5),
                Status = Enum.Parse<AniObject.MediaStatus>(reader.GetString(6)),
                StoragePath = reader.GetString(7),
                LastUpdated = reader.GetDateTime(8)
            });
            
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] Manga info parsed for {manga.LastOrDefault()?.Title}");
        }
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Database] Got all manga info .");
        
        connection.CloseAsync().GetAwaiter();
        return manga;
    }

    /// <summary>
    /// Asynchronously inserts a manga record into the database or updates the existing record with the same identifier.
    /// </summary>
    /// <param name="manga">The manga data to insert or update.</param>
    /// <returns>A task representing the asynchronous database operation.</returns>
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
        
        connection.CloseAsync().GetAwaiter();
    }
    
    // Library operations

    /// <summary>
    /// Asynchronously retrieves all library entries associated with the specified user.
    /// </summary>
    /// <param name="userId">The identifier of the user whose library entries should be retrieved.</param>
    /// <returns>A task representing the asynchronous operation. The task result contains a list of library entries for the user, or an empty list if none are found.</returns>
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
            
            connection.CloseAsync().GetAwaiter();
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
        
        connection.CloseAsync().GetAwaiter();
        return entries;
    }

    /// <summary>
    /// Asynchronously inserts or updates a user's reading progress for a manga entry in the library.
    /// </summary>
    /// <param name="userId">The identifier of the user whose progress is being updated.</param>
    /// <param name="mangaId">The identifier of the manga associated with the progress entry.</param>
    /// <param name="chapter">The current chapter number reached by the user.</param>
    /// <param name="page">The current page number reached by the user.</param>
    /// <param name="status">The optional media entry status to store for the library entry.</param>
    /// <param name="score">The optional score assigned by the user to the manga.</param>
    /// <returns>A task representing the asynchronous database operation.</returns>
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
        
        connection.CloseAsync().GetAwaiter();
    }
    
    // File operations

    /// <summary>
    /// Asynchronously retrieves all file records associated with the specified manga, ordered by chapter number.
    /// </summary>
    /// <param name="mangaId">The identifier of the manga whose file records should be retrieved.</param>
    /// <returns>A task representing the asynchronous operation. The task result contains a list of matching manga files, or an empty list if no files are found.</returns>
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
            
            connection.CloseAsync().GetAwaiter();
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

        connection.CloseAsync().GetAwaiter();
        return files;
    }

    /// <summary>
    /// Asynchronously retrieves the manga file associated with the specified manga and chapter.
    /// </summary>
    /// <param name="mangaId">The identifier of the manga to search for.</param>
    /// <param name="chapter">The chapter number to search for.</param>
    /// <returns>A task representing the asynchronous operation. The task result contains the matching manga file if found; otherwise, null.</returns>
    public static async Task<MangaFile?> GetFileByMangaAndChapterAsync(int mangaId, float chapter)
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

            connection.CloseAsync().GetAwaiter();
            return null;
        }
        
        if (await reader.ReadAsync())
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Database] File {reader.GetInt32(2)} found for manga id {mangaId} and chapter {chapter}.");
            
            connection.CloseAsync().GetAwaiter();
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
        
        connection.CloseAsync().GetAwaiter();
        return null;
    }

    /// <summary>
    /// Asynchronously inserts or updates a manga file record in the database.
    /// </summary>
    /// <param name="file">The manga file metadata to save.</param>
    /// <returns>A task representing the asynchronous database operation.</returns>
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
        
        connection.CloseAsync().GetAwaiter();
    }

    /// <summary>
    /// Asynchronously deletes a manga file record from the database by its identifier.
    /// </summary>
    /// <param name="id">The identifier of the manga file record to delete.</param>
    /// <returns>A task representing the asynchronous delete operation.</returns>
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
        
        connection.CloseAsync().GetAwaiter();
    }

    /// <summary>
    /// Asynchronously removes the user with the specified identifier from the database.
    /// </summary>
    /// <param name="userId">The identifier of the user to remove. If null, no action is performed.</param>
    /// <returns>A task representing the asynchronous delete operation.</returns>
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
        
        connection.CloseAsync().GetAwaiter();
    }
}