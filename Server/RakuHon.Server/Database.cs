using MySqlConnector;

namespace RakuHon;

public class Database
{
    private const string ConnectionString = "Server=127.0.0.1;Database=rakuhon;Uid=rakuhon;Pwd=rakuhon;";

    public static void Initialize()
    {
        const string setupQuery =
            "CREATE TABLE Users (Id INT AUTO_INCREMENT PRIMARY KEY, Name VARCHAR(255) NOT NULL UNIQUE, PasswordHash VARCHAR(255) NOT NULL); CREATE TABLE Manga (Id INT PRIMARY KEY, Title VARCHAR(500) NOT NULL, Status VARCHAR(50) NOT NULL DEFAULT 'NOT_YET_RELEASED', Description TEXT, Chapters INT NULL, Volumes INT NULL, CoverUrl VARCHAR(500), Genres JSON, StoragePath VARCHAR(1000) NOT NULL); CREATE TABLE MangaList (Id INT AUTO_INCREMENT PRIMARY KEY, UserId INT NOT NULL, MangaId INT NOT NULL, Status VARCHAR(50) NOT NULL DEFAULT 'CURRENT', Score FLOAT DEFAULT 0, ScoreFormat VARCHAR(50) DEFAULT 'POINT_10', Progress INT DEFAULT 0, FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE, FOREIGN KEY (MangaId) REFERENCES Manga(Id) ON DELETE CASCADE, UNIQUE KEY unique_user_manga (UserId, MangaId)); CREATE TABLE MangaFiles (Id INT AUTO_INCREMENT PRIMARY KEY, MangaId INT NOT NULL, Chapter INT NOT NULL, FilePath VARCHAR(1000) NOT NULL, FOREIGN KEY (MangaId) REFERENCES Manga(Id) ON DELETE CASCADE, UNIQUE KEY unique_manga_chapter (MangaId, Chapter))";

        const string checkSetup =
            "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name IN ('Users', 'Manga', 'MangaList', 'MangaFiles');";
        
        using var conn = new MySqlConnection(ConnectionString);
        conn.Open();

        using (var check = new MySqlCommand(checkSetup, conn))
        {
            var tableCount = Convert.ToInt64(check.ExecuteScalar());

            if (tableCount < 3)
            {
                using var setup = new MySqlCommand(setupQuery, conn);
                setup.ExecuteNonQuery();
            }
        }

        conn.Close();
    }
}