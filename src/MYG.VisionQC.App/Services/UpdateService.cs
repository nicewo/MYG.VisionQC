using System.IO;
using System.Net.Http;
using Velopack;
using Velopack.Sources;

namespace MYG.VisionQC.App.Services;

/// <summary>GitHub Releases üzerinden Velopack otomatik güncellemesi.</summary>
public sealed class UpdateService
{
    public const string RepositoryUrl = "https://github.com/nicewo/MYG.VisionQC";

    private readonly UpdateManager _manager = new(new GithubSource(RepositoryUrl, accessToken: null, prerelease: false));
    private UpdateInfo? _pending;

    public bool IsInstalled => _manager.IsInstalled;

    public string CurrentVersion =>
        _manager.CurrentVersion?.ToString() ??
        typeof(UpdateService).Assembly.GetName().Version?.ToString(3) ?? "?";

    public string? PendingVersion => _pending?.TargetFullRelease.Version.ToString();

    /// <summary>Yeni sürüm varsa indirir. Geliştirme derlemelerinde işlem yapmaz.</summary>
    public async Task<bool> CheckAndDownloadAsync(CancellationToken ct = default)
    {
        if (!IsInstalled)
            return false;

        try
        {
            UpdateInfo? info = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
            if (info is null)
                return false;

            ct.ThrowIfCancellationRequested();
            await _manager.DownloadUpdatesAsync(info, cancelToken: ct).ConfigureAwait(false);
            _pending = info;
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or IOException)
        {
            System.Diagnostics.Debug.WriteLine($"VisionQC update check skipped: {ex.Message}");
            return false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"VisionQC update failed: {ex}");
            return false;
        }
    }

    public void ApplyAndRestart()
    {
        if (_pending is not null)
            _manager.ApplyUpdatesAndRestart(_pending);
    }

    public void ApplyOnExit()
    {
        if (_pending is not null)
            _manager.WaitExitThenApplyUpdates(_pending, silent: true, restart: false);
    }
}
