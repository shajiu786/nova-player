using System.IO;
using Microsoft.Data.Sqlite;
namespace Nova;
public sealed class Store
{
    readonly string _cs;
    public Store()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NOVAPlayer");
        Directory.CreateDirectory(dir);
        _cs = $"Data Source={Path.Combine(dir, "nova.db")}";
        Run("CREATE TABLE IF NOT EXISTS history(path TEXT PRIMARY KEY, pos INTEGER, played INTEGER)");
    }
    void Run(string sql, params object[] args) { using var c = Open(sql, args); c.ExecuteNonQuery(); c.Connection!.Dispose(); }
    SqliteCommand Open(string sql, object[] args)
    {
        var db = new SqliteConnection(_cs); db.Open();
        var c = db.CreateCommand(); c.CommandText = sql;
        for (int i = 0; i < args.Length; i++) c.Parameters.AddWithValue("$p" + i, args[i]);
        return c;
    }
    public void Save(string path, long ms) => Run("INSERT OR REPLACE INTO history VALUES($p0,$p1,$p2)", path, ms, DateTime.UtcNow.Ticks);
    public long Position(string path)
    {
        using var c = Open("SELECT pos FROM history WHERE path=$p0", [path]);
        var r = c.ExecuteScalar(); c.Connection!.Dispose();
        return r is long v ? v : 0;
    }
    public List<string> Recent()
    {
        using var c = Open("SELECT path FROM history ORDER BY played DESC LIMIT 12", []);
        var list = new List<string>();
        using (var r = c.ExecuteReader()) while (r.Read()) list.Add(r.GetString(0));
        c.Connection!.Dispose();
        return list;
    }
}
