using Microsoft.Data.Sqlite;
using MYG.VisionQC.Core.Engine;

namespace MYG.VisionQC.Tests;

public class ResultSummaryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vqc-sum-" + Guid.NewGuid().ToString("N"));

    public ResultSummaryTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private void CreateDb(params (string ts, string roi, int pass)[] rows)
    {
        using var conn = new SqliteConnection($"Data Source={Path.Combine(_dir, "results.db")};Pooling=False");
        conn.Open();
        using (var c = conn.CreateCommand())
        {
            c.CommandText =
                "CREATE TABLE results (id INTEGER PRIMARY KEY AUTOINCREMENT, ts TEXT NOT NULL, " +
                "recipe TEXT, camera INTEGER, roi TEXT, value INTEGER, min REAL, max REAL, pass INTEGER, ms INTEGER)";
            c.ExecuteNonQuery();
        }
        foreach (var (ts, roi, pass) in rows)
        {
            using var c = conn.CreateCommand();
            c.CommandText = "INSERT INTO results (ts, recipe, camera, roi, value, min, max, pass, ms) VALUES ($ts,'r',0,$roi,1,0,2,$p,1)";
            c.Parameters.AddWithValue("$ts", ts);
            c.Parameters.AddWithValue("$roi", roi);
            c.Parameters.AddWithValue("$p", pass);
            c.ExecuteNonQuery();
        }
    }

    private static readonly DateTime From = new(2026, 1, 1, 0, 0, 0);
    private static readonly DateTime To = new(2026, 1, 1, 23, 59, 59);

    [Fact]
    public void CountsOkNokPerCycle()
    {
        CreateDb(
            ("2026-01-01T08:00:00.0000000+03:00", "a", 1), ("2026-01-01T08:00:00.0000000+03:00", "b", 1), // OK
            ("2026-01-01T08:01:00.0000000+03:00", "a", 1), ("2026-01-01T08:01:00.0000000+03:00", "b", 0), // NOK
            ("2026-01-01T08:02:00.0000000+03:00", "a", 0), ("2026-01-01T08:02:00.0000000+03:00", "b", 0), // NOK
            ("2025-12-31T23:00:00.0000000+03:00", "a", 0));                                               // out of range

        var s = ResultSummary.Query(_dir, From, To);

        Assert.Equal(3, s.Cycles);
        Assert.Equal(1, s.Ok);
        Assert.Equal(2, s.Nok);
        Assert.Equal(100.0 / 3, s.OkPercent, 3);
    }

    [Fact]
    public void TopFailures_SortedAndLimitedToFive()
    {
        var rows = new List<(string, string, int)>();
        string[] names = { "a", "b", "c", "d", "e", "f" };
        for (int i = 0; i < names.Length; i++)
            for (int n = 0; n <= i; n++)
                rows.Add(($"2026-01-01T09:{i:00}:{n:00}.0000000+03:00", names[i], 0));
        CreateDb(rows.ToArray());

        var s = ResultSummary.Query(_dir, From, To);

        Assert.Equal(5, s.TopFailures.Count);
        Assert.Equal(new FailureCount("f", 6), s.TopFailures[0]);
        Assert.Equal(new[] { "f", "e", "d", "c", "b" }, s.TopFailures.Select(x => x.Name));
    }

    [Fact]
    public void EmptyDatabase_And_MissingFile_GiveEmptySummary()
    {
        Assert.Equal(0, ResultSummary.Query(_dir, From, To).Cycles); // no file

        CreateDb();
        var s = ResultSummary.Query(_dir, From, To);
        Assert.Equal(0, s.Cycles);
        Assert.Equal(0, s.OkPercent);
        Assert.Empty(s.TopFailures);
    }

    [Fact]
    public void WriteCsv_CreatesFile()
    {
        CreateDb(("2026-01-01T08:00:00.0000000+03:00", "a", 0));
        var s = ResultSummary.Query(_dir, From, To);
        string path = Path.Combine(_dir, "out.csv");
        ResultSummary.WriteCsv(s, path);
        Assert.Contains("\"a\",1", File.ReadAllText(path));
    }
}
