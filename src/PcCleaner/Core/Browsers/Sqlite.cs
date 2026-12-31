using System.IO;
using System.Runtime.InteropServices;

namespace PcCleaner.Core.Browsers;

/// <summary>
/// Minsta möjliga koppling till SQLite, som webbläsarna sparar sina kakor i.
/// Använder winsqlite3.dll som följer med Windows 10 och 11, så inget extra paket behövs.
/// </summary>
internal sealed class Sqlite : IDisposable
{
    private const string Library = "winsqlite3";

    private const int Ok = 0;
    private const int Row = 100;
    private const int Done = 101;
    private const int OpenReadOnly = 0x1;
    private const int OpenReadWrite = 0x2;

    // SQLITE_TRANSIENT: SQLite tar en egen kopia av texten.
    private static readonly IntPtr Transient = new(-1);

    private IntPtr _db;

    private Sqlite(IntPtr db) => _db = db;

    /// <summary>Öppnar en databas som redan finns. En ny skapas aldrig.</summary>
    public static Sqlite Open(string file, bool write)
    {
        int code = sqlite3_open_v2(file, out IntPtr db, write ? OpenReadWrite : OpenReadOnly, IntPtr.Zero);
        var connection = new Sqlite(db);
        if (code != Ok)
        {
            string message = connection.LastError();
            connection.Dispose();
            throw new IOException(L.T($"Databasen kunde inte öppnas: {message}", $"The database could not be opened: {message}"));
        }

        sqlite3_busy_timeout(db, 1000);
        return connection;
    }

    public bool TableExists(string table) =>
        Query("SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = ?1", table)[0].Count > 0;

    /// <summary>
    /// Kör en fråga vars rader är (text, antal) eller bara (antal), och returnerar raderna.
    /// </summary>
    public List<(string Text, long Count)> Query(string sql, string? parameter = null)
    {
        IntPtr statement = Prepare(sql, parameter);
        try
        {
            var rows = new List<(string, long)>();
            while (true)
            {
                int code = sqlite3_step(statement);
                if (code == Done)
                {
                    return rows;
                }

                Check(code == Row);
                bool hasText = sqlite3_column_count(statement) > 1;
                string text = hasText ? Marshal.PtrToStringUTF8(sqlite3_column_text(statement, 0)) ?? "" : "";
                rows.Add((text, sqlite3_column_int64(statement, hasText ? 1 : 0)));
            }
        }
        finally
        {
            sqlite3_finalize(statement);
        }
    }

    /// <summary>Kör ett kommando och returnerar antalet ändrade rader.</summary>
    public int Execute(string sql, string? parameter = null)
    {
        IntPtr statement = Prepare(sql, parameter);
        try
        {
            int code;
            while ((code = sqlite3_step(statement)) == Row)
            {
                // T.ex. PRAGMA svarar med en rad som inte behövs.
            }

            Check(code == Done);
            return sqlite3_changes(_db);
        }
        finally
        {
            sqlite3_finalize(statement);
        }
    }

    public void Dispose()
    {
        if (_db != IntPtr.Zero)
        {
            sqlite3_close(_db);
            _db = IntPtr.Zero;
        }
    }

    private IntPtr Prepare(string sql, string? parameter)
    {
        Check(sqlite3_prepare_v2(_db, sql, -1, out IntPtr statement, IntPtr.Zero) == Ok);
        if (parameter is not null && sqlite3_bind_text(statement, 1, parameter, -1, Transient) != Ok)
        {
            string message = LastError();
            sqlite3_finalize(statement);
            throw new IOException(message);
        }

        return statement;
    }

    private void Check(bool ok)
    {
        if (!ok)
        {
            throw new IOException(L.T($"Databasen svarade med ett fel: {LastError()}", $"The database returned an error: {LastError()}"));
        }
    }

    private string LastError() =>
        _db == IntPtr.Zero ? L.T("okänt fel", "unknown error") : Marshal.PtrToStringUTF8(sqlite3_errmsg(_db)) ?? L.T("okänt fel", "unknown error");

    [DllImport(Library)]
    private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string filename, out IntPtr db, int flags, IntPtr vfs);

    [DllImport(Library)]
    private static extern int sqlite3_close(IntPtr db);

    [DllImport(Library)]
    private static extern int sqlite3_busy_timeout(IntPtr db, int milliseconds);

    [DllImport(Library)]
    private static extern int sqlite3_prepare_v2(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, int bytes, out IntPtr statement, IntPtr tail);

    [DllImport(Library)]
    private static extern int sqlite3_bind_text(IntPtr statement, int index, [MarshalAs(UnmanagedType.LPUTF8Str)] string value, int bytes, IntPtr destructor);

    [DllImport(Library)]
    private static extern int sqlite3_step(IntPtr statement);

    [DllImport(Library)]
    private static extern int sqlite3_column_count(IntPtr statement);

    [DllImport(Library)]
    private static extern IntPtr sqlite3_column_text(IntPtr statement, int column);

    [DllImport(Library)]
    private static extern long sqlite3_column_int64(IntPtr statement, int column);

    [DllImport(Library)]
    private static extern int sqlite3_finalize(IntPtr statement);

    [DllImport(Library)]
    private static extern int sqlite3_changes(IntPtr db);

    [DllImport(Library)]
    private static extern IntPtr sqlite3_errmsg(IntPtr db);
}
