using System.Reflection;
using MySqlConnector;
using RakuHon.Server;

namespace RakuHon;

/// <summary>
/// Provides centralized access to the application's MySQL database configuration, connection creation, and initialization routines.
/// </summary>
public static class DB
{
    private static readonly string ConnectionString;
    private static readonly float currentDBVersion = 1;
    static DB()
    {
        var builder = new MySqlConnectionStringBuilder
        {
            Server = "127.0.0.1",
            Database = "rakuhon",
            UserID = "rakuhon",
            Password = "rakuhon",
            Port = 3306,
            Pooling = true,
            MinimumPoolSize = 0,
            MaximumPoolSize = 100,
            ConnectionTimeout = 10
        };
        ConnectionString = builder.ConnectionString;
    }

    /// <summary>
    /// Creates a new MySQL database connection using the configured connection string.
    /// </summary>
    /// <return>
    /// A new unopened <see cref="MySqlConnection"/> instance.
    /// </return>
    public static MySqlConnection GetConnection()
    {
        try
        {
            return new MySqlConnection(ConnectionString);
        }
        catch (Exception e)
        {
            Console.WriteLine("[MYSQL] Exception: " + e);
            Stop.Server();
        }
        // Impossible to reach, but return a valid MySqlConnection to satisfy the compiler
        return new MySqlConnection();
    }

    /// <summary>
    /// Initializes the database schema by ensuring the required application tables exist.
    /// </summary>
    /// <remarks>
    /// Opens a database connection, checks for the Users, Manga, LibraryEntries, and MangaFiles tables,
    /// and creates them when the schema has not already been initialized.
    /// </remarks>
    public static async void Initialize()
    {
        try
        {
            await using var connection = GetConnection();
            connection.Open();

            // Check if tables exist
            var sql = @"
            SELECT COUNT(*) 
            FROM information_schema.tables
            WHERE table_schema = DATABASE() 
            AND table_name IN ('Users', 'Manga', 'LibraryEntries', 'MangaFiles', 'RegisterCodes', 'Versions')";

            int tableCount;
            await using (var checkCmd = new MySqlCommand(sql, connection))
            {
                tableCount = Convert.ToInt32(checkCmd.ExecuteScalar());
            }
            
            if (tableCount == 6)
            {
                // Has all tables, now check the version and run upgrades.
                // If needed, build a switch version check below to upgrade the database schema.
                
                // Everything healthy, start the server.
                Console.WriteLine("[DB] Tables already exist, starting normally.");
                return;
            }
            
            Console.WriteLine("[DB] Tables do not exist or are incomplete, creating them...");

            // Create tables
            sql = @"
            CREATE TABLE IF NOT EXISTS Users (
                Id INT AUTO_INCREMENT PRIMARY KEY,
                Username VARCHAR(50) NOT NULL UNIQUE,
                PasswordHash VARCHAR(255) NOT NULL,
                CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                LastLoginAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
            );
            
            CREATE TABLE IF NOT EXISTS Manga (
                Id INT PRIMARY KEY,
                Title VARCHAR(200) NOT NULL,
                Author VARCHAR(500) NOT NULL,
                TotalChapters FLOAT NOT NULL DEFAULT 0,
                CoverImageUrl VARCHAR(1000) NOT NULL,
                BannerImageUrl VARCHAR(1000) NOT NULL,
                Description TEXT NOT NULL,
                Status VARCHAR(50) NOT NULL NOT NULL,
                StoragePath VARCHAR(500) NOT NULL,
                LastUpdated DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                IsAdult BOOLEAN NOT NULL DEFAULT FALSE
            );
            
            CREATE TABLE IF NOT EXISTS LibraryEntries (
                Id INT AUTO_INCREMENT PRIMARY KEY,
                UserId INT NOT NULL,
                MangaId INT NOT NULL,
                CurrentChapter FLOAT NOT NULL DEFAULT 0,
                CurrentPage INT NOT NULL DEFAULT 0,
                Score INT NOT NULL DEFAULT 0,
                Status VARCHAR(50) NOT NULL,
                StartedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                LastReadAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE,
                FOREIGN KEY (MangaId) REFERENCES Manga(Id) ON DELETE CASCADE,
                UNIQUE KEY unique_user_manga (UserId, MangaId)
            );
            
            CREATE TABLE IF NOT EXISTS MangaFiles (
                Id INT AUTO_INCREMENT PRIMARY KEY,
                MangaId INT NOT NULL,
                ChapterNumber FLOAT NOT NULL,
                FilePath VARCHAR(500) NOT NULL,
                LastModified DATETIME NOT NULL,
                FOREIGN KEY (MangaId) REFERENCES Manga(Id) ON DELETE CASCADE,
                UNIQUE KEY unique_manga_chapter (MangaId, ChapterNumber)
            );

            CREATE TABLE IF NOT EXISTS RegisterCodes (
                Id INT AUTO_INCREMENT PRIMARY KEY,
                Code VARCHAR(8) NOT NULL,
                ExpiresAt DATETIME NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Versions (
                Id INT PRIMARY KEY NOT NULL DEFAULT 1,
                Version INT NOT NULL,
                CONSTRAINT chk_single_version_row CHECK (Id = 1)
                );

            INSERT IGNORE INTO Versions (Id, Version) VALUES (1, @currentVersion);
        ";

            await using (var createCmd = new MySqlCommand(sql, connection))
            {
                createCmd.Parameters.AddWithValue("@currentVersion", currentDBVersion);
                createCmd.ExecuteNonQuery();
            }

            Console.WriteLine("[DB] Tables created successfully");
            await connection.CloseAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine("[DB] Error on init: " + ex.Message);
            Stop.Server();
        }
    }
}

