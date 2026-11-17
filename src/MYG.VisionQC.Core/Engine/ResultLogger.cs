using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using MYG.VisionQC.Core.Imaging;

namespace MYG.VisionQC.Core.Engine;

/// <summary>
/// Persists cycle results (SPEC S1.6): daily text log, SQLite results.db and NOK frames (via injected saver).
/// Never throws: logging problems must not stop the line.
/// </summary>
public sealed class ResultLogger
{
    private readonly string _baseDir;
    private readonly Action<GrayImage, string> _savePng;
    private readonly object _lock = new();
    private bool _dbReady;

    public ResultLogger(string baseDir, Action<GrayImage, string> savePng)
    {
        _baseDir = baseDir ?? throw new ArgumentNullException(nameof(baseDir));
        _savePng = savePng ?? throw new ArgumentNullException(nameof(savePng));
    }

    public string LastError { get; private set; } = string.Empty;

    /// <param name="lastFrames">Last grabbed frame per camera index; used for NOK png.</param>
    public void Log(CycleResult cycle, IReadOnlyDictionary<int, GrayImage>? lastFrames = null)
    {
        lock (_lock)
        {
            try { WriteText(cycle); } catch (Exception ex) { LastError = ex.Message; }
            try { WriteDb(cycle); } catch (Exception ex) { LastError = ex.Message; }
            try { SaveNok(cycle, lastFrames); } catch (Exception ex) { LastError = ex.Message; }
        }
    }

    private static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void WriteText(CycleResult c)
    {
        var dir = Path.Combine(_baseDir, "logs");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, c.Timestamp.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".txt");
        var sb = new StringBuilder();
        string time = c.Timestamp.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        foreach (var o in c.Outcomes)
        {
            sb.Append(time).Append(" cam=").Append(o.Roi.CameraIndex)
              .Append(" roi=").Append(o.Roi.Name)
              .Append(" value=").Append(o.Result.Value)
              .Append(" min=").Append(F(o.Roi.Min))
              .Append(" max=").Append(F(o.Roi.Max))
              .Append(" pass=").Append(o.Result.Pass ? 1 : 0)
              .Append(" ms=").Append(o.ElapsedMs)
              .AppendLine();
        }
        File.AppendAllText(path, sb.ToString());
    }

    private void WriteDb(CycleResult c)
    {
        Directory.CreateDirectory(_baseDir);
        using var conn = new SqliteConnection($"Data Source={Path.Combine(_baseDir, "results.db")};Pooling=False");
        conn.Open();
        if (!_dbReady)
        {
            using var create = conn.CreateCommand();
            create.CommandText =
                "CREATE TABLE IF NOT EXISTS results (id INTEGER PRIMARY KEY AUTOINCREMENT, ts TEXT NOT NULL, " +
                "recipe TEXT, camera INTEGER, roi TEXT, value INTEGER, min REAL, max REAL, pass INTEGER, ms INTEGER)";
            create.ExecuteNonQuery();
            _dbReady = true;
        }

        using var tx = conn.BeginTransaction();
        foreach (var o in c.Outcomes)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText =
                "INSERT INTO results (ts, recipe, camera, roi, value, min, max, pass, ms) " +
                "VALUES ($ts, $recipe, $cam, $roi, $value, $min, $max, $pass, $ms)";
            cmd.Parameters.AddWithValue("$ts", c.Timestamp.ToString("o", CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("$recipe", c.RecipeName);
            cmd.Parameters.AddWithValue("$cam", o.Roi.CameraIndex);
            cmd.Parameters.AddWithValue("$roi", o.Roi.Name);
            cmd.Parameters.AddWithValue("$value", o.Result.Value);
            cmd.Parameters.AddWithValue("$min", o.Roi.Min);
            cmd.Parameters.AddWithValue("$max", o.Roi.Max);
            cmd.Parameters.AddWithValue("$pass", o.Result.Pass ? 1 : 0);
            cmd.Parameters.AddWithValue("$ms", o.ElapsedMs);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    private void SaveNok(CycleResult c, IReadOnlyDictionary<int, GrayImage>? frames)
    {
        if (frames is null) return;
        foreach (var cam in c.Failed.Select(o => o.Roi.CameraIndex).Distinct())
        {
            if (!frames.TryGetValue(cam, out var img)) continue;
            var dir = Path.Combine(_baseDir, "nok", c.Timestamp.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"{c.Timestamp.ToString("HHmmss", CultureInfo.InvariantCulture)}_cam{cam}.png");
            _savePng(img, file);
        }
    }
}
