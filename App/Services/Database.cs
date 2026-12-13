using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.Storage;
using SQLite;

namespace RakuHon;

/// <summary>
/// Provides centralized access to the application's SQLite database connection.
/// </summary>
public static class Database
{
    private static SQLiteAsyncConnection? _connection;
    private static readonly SemaphoreSlim _connectionLock = new(1, 1);

    /// <summary>
    /// Gets the shared asynchronous SQLite database connection, creating and initializing it if necessary.
    /// </summary>
    /// <return>
    /// A task that resolves to the initialized <see cref="SQLiteAsyncConnection"/> instance.
    /// </return>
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

    /// <summary>
    /// Initializes the database schema by creating the required application tables if they do not already exist.
    /// </summary>
    /// <param name="connection">
    /// The SQLite asynchronous connection used to create the tables.
    /// </param>
    /// <return>
    /// A task that represents the asynchronous table initialization operation.
    /// </return>
    private static async Task InitializeTablesAsync(SQLiteAsyncConnection connection)
    {
        await connection.CreateTableAsync<User>();
        await connection.CreateTableAsync<Manga>();
        await connection.CreateTableAsync<LibraryEntry>();
        await connection.CreateTableAsync<MangaFile>();
    }
    
    public static async Task DeleteAllTablesAsync()
    {
        var connection = await GetConnectionAsync();
        await connection.DropTableAsync<User>();
        await connection.DropTableAsync<Manga>();
        await connection.DropTableAsync<LibraryEntry>();
        await connection.DropTableAsync<MangaFile>();
    }
}