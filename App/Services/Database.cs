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
    }
}