namespace RakuHon.Services;
using SQLite;

public class Database
{
    static SQLiteAsyncConnection _db = new SQLiteAsyncConnection("RakuHon.db");
    
    public static void Initialize()
    {
        _db.CreateTableAsync<User>();
        _db.CreateTableAsync<Manga>();
        _db.CreateTableAsync<MangaListEntry>();
    }
}