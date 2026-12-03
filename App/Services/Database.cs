using SQLite;

namespace RakuHon;

public static class Database
{
    private static SQLiteAsyncConnection? _connection;
    private static readonly SemaphoreSlim _connectionLock = new(1, 1);
    
    public static async Task<SQLiteAsyncConnection> GetConnectionAsync()
    {
        if (_connection != null)
        {
            return _connection;
        }
        
        await _connectionLock.WaitAsync();
        try
        {
            if (_connection != null)
            {
                return _connection;
            }
            
            var dbPath = Path.Combine(FileSystem.AppDataDirectory, "rakuhon.db3");
            _connection = new SQLiteAsyncConnection(dbPath);
            
            await InitializeTablesAsync(_connection);
            
            return _connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }
    
    private static async Task InitializeTablesAsync(SQLiteAsyncConnection connection)
    {
        await connection.CreateTableAsync<User>();
        await connection.CreateTableAsync<Manga>();
        await connection.CreateTableAsync<LibraryEntry>();
        await connection.CreateTableAsync<MangaFile>();
        await connection.CreateTableAsync<Setting>();
    }
    
    private static async Task MigrateDatabaseAsync(SQLiteAsyncConnection connection)
    {
        var tableInfo = await connection.QueryAsync<TableInfo>("PRAGMA table_info('manga_files')");
        
        if (tableInfo.Count == 0)
        {
            await connection.CreateTableAsync<MangaFile>();
        }
        else
        {
            var hasDownloadedAt = tableInfo.Any(c => c.name == "DownloadedAt");
            
            if (!hasDownloadedAt)
            {
                await connection.ExecuteAsync("ALTER TABLE manga_files ADD COLUMN DownloadedAt DATETIME");
            }
        }
    }
}

public class TableInfo
{
    public int cid { get; set; }
    public string name { get; set; } = string.Empty;
    public string type { get; set; } = string.Empty;
    public int notnull { get; set; }
    public string dflt_value { get; set; } = string.Empty;
    public int pk { get; set; }
}