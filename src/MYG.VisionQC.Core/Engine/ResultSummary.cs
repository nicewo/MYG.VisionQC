using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace MYG.VisionQC.Core.Engine;

/// <summary>A measurement (ROI) name with the number of failed rows.</summary>
public sealed record FailureCount(string Name, int Count);

/// <summary>Cycle statistics of a time range. A cycle = rows sharing the same <c>ts</c>; one failed row makes it NOK.</summary>
public sealed record ResultSummaryData(
    DateTime From,
    DateTime To,
    int Cycles,
    int Ok,
    int Nok,
    double OkPercent,
    IReadOnlyList<FailureCount> TopFailures)
{
    public static ResultSummaryData Empty(DateTime from, DateTime to) =>
        new(from, to, 0, 0, 0, 0, Array.Empty<FailureCount>());
}

/// <summary>Read-only summary over results.db. Never throws: missing file or errors give an empty summary.</summary>
public static class ResultSummary
{
    private const string TsFormat = "yyyy-MM-dd'T'HH:mm:ss";

    public static ResultSummaryData Query(string baseDir, DateTime from, DateTime to, int top = 5)
    {
        var empty = ResultSummaryData.Empty(from, to);
        string dbPath = Path.Combine(baseDir, "results.db");
        if (!File.Exists(dbPath))
            return empty;

        try
        {
            // ts is ISO-8601 round-trip text; the first 19 chars are the local wall-clock time.
            string f = from.ToString(TsFormat, CultureInfo.InvariantCulture);
            string t = to.ToString(TsFormat, CultureInfo.InvariantCulture);

            using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly;Pooling=False");
            conn.Open();

            int cycles = 0, nok = 0;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "SELECT COUNT(*), COALESCE(SUM(bad), 0) FROM (" +
                    "SELECT ts, MAX(CASE WHEN pass = 0 THEN 1 ELSE 0 END) AS bad FROM results " +
                    "WHERE substr(ts, 1, 19) >= $from AND substr(ts, 1, 19) <= $to GROUP BY ts)";
                cmd.Parameters.AddWithValue("$from", f);
                cmd.Parameters.AddWithValue("$to", t);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    cycles = r.GetInt32(0);
                    nok = r.GetInt32(1);
                }
            }

            var failures = new List<FailureCount>();
            if (top > 0)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText =
                    "SELECT COALESCE(roi, ''), COUNT(*) AS n FROM results " +
                    "WHERE pass = 0 AND substr(ts, 1, 19) >= $from AND substr(ts, 1, 19) <= $to " +
                    "GROUP BY roi ORDER BY n DESC, roi ASC LIMIT $top";
                cmd.Parameters.AddWithValue("$from", f);
                cmd.Parameters.AddWithValue("$to", t);
                cmd.Parameters.AddWithValue("$top", top);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    failures.Add(new FailureCount(r.GetString(0), r.GetInt32(1)));
            }

            int ok = cycles - nok;
            double pct = cycles == 0 ? 0 : 100.0 * ok / cycles;
            return new ResultSummaryData(from, to, cycles, ok, nok, pct, failures);
        }
        catch
        {
            return empty;
        }
    }

    /// <summary>Writes the summary as CSV (invariant culture, ';' not needed: values have no separators).</summary>
    public static void WriteCsv(ResultSummaryData s, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("from,to,cycles,ok,nok,ok_percent");
        sb.Append(s.From.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',')
          .Append(s.To.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',')
          .Append(s.Cycles).Append(',').Append(s.Ok).Append(',').Append(s.Nok).Append(',')
          .AppendLine(s.OkPercent.ToString("0.0", CultureInfo.InvariantCulture));
        sb.AppendLine();
        sb.AppendLine("measurement,fail_count");
        foreach (var f in s.TopFailures)
            sb.Append('"').Append(f.Name.Replace("\"", "\"\"")).Append("\",").Append(f.Count).AppendLine();
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }
}
