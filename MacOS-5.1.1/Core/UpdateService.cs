using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;

namespace OmegaSolver.Core;

public enum UpdateStatus { UpdateAvailable, Latest, Offline, Error }

public sealed record UpdateResult(UpdateStatus Status, string? LatestVersion, string? DownloadUrl, string? ErrorMessage);

/// <summary>Comprobacion de actualizaciones en GitHub (Update-4176-4321 + OmegaUpdateCheckWork).</summary>
public static class UpdateService
{
    public const string Repo = "OMEGAALPHA10/OmegaSolver";
    public const int TimeoutSec = 8;

    public static async Task<UpdateResult?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(TimeoutSec) };
            http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "OmegaSolver-UpdateChecker");
            http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.github+json");

            var json = await http.GetStringAsync(
                "https://api.github.com/repos/" + Repo + "/releases/latest", ct);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var latest = Regex.Replace(root.GetProperty("tag_name").GetString() ?? string.Empty, "^v", "");
            var url = root.TryGetProperty("html_url", out var link) ? link.GetString() : null;

            bool isNewer = false;
            try { isNewer = new Version(latest) > new Version(AppInfo.Version); } catch { }

            return isNewer
                ? new UpdateResult(UpdateStatus.UpdateAvailable, latest, url, null)
                : new UpdateResult(UpdateStatus.Latest, latest, url, null);
        }
        catch (Exception ex)
        {
            var message = ex.Message;
            var status = Regex.IsMatch(message,
                "connection|network|timeout|unable|resolution|remote name|remota", RegexOptions.IgnoreCase)
                ? UpdateStatus.Offline
                : UpdateStatus.Error;
            return new UpdateResult(status, null, null, message);
        }
    }

    /// <summary>Invoke-OmegaUpdateCheckAsync: boton manual o comprobacion silenciosa del arranque.</summary>
    public static async Task CheckAsync(bool manual)
    {
        try
        {
            Ui.SetStatus(Loc.Get("Update_Checking"));
            if (manual) Log.Write(Loc.Get("Update_CheckGitHub"));

            await TaskRunner.RunSilentAsync(async ct =>
            {
                var result = await CheckAsync(ct);
                if (result is null)
                    result = new UpdateResult(UpdateStatus.Error, null, null, "timeout");
                Application.Current.Dispatcher.Invoke(() => Apply(result, manual));
            }, 30);
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Update_FailedLog", ex.Message));
            Ui.SetStatus(Loc.Get("Status_Ready"));
        }
    }

    /// <summary>Clic en la insignia: recompueba y abre la descarga si hay version nueva.</summary>
    public static async Task BadgeClickedAsync()
    {
        try
        {
            UpdateResult? result = null;
            await TaskRunner.RunSilentAsync(async ct => result = await CheckAsync(ct), 30);
            if (result is { Status: UpdateStatus.UpdateAvailable } && !string.IsNullOrEmpty(result.DownloadUrl))
                SystemTools.StartShell(result.DownloadUrl!);
        }
        catch { }
    }

    private static void Apply(UpdateResult result, bool manual)
    {
        var main = Ui.Main;
        if (main is null) return;
        try
        {
            switch (result.Status)
            {
                case UpdateStatus.UpdateAvailable:
                    main.btnUpdateBadge.Content = Loc.Get("Update_Badge", result.LatestVersion);
                    main.btnUpdateBadge.Visibility = Visibility.Visible;
                    main.btnUpdateBadge.ToolTip = Loc.Get("Update_Tooltip");
                    Log.Write(Loc.Get("Update_Available_Log", result.LatestVersion, AppInfo.Version));
                    if (manual)
                    {
                        var choice = MessageBox.Show(
                            Loc.Get("Update_Dialog_Message", AppInfo.Version, result.LatestVersion),
                            Loc.Get("Update_Dialog_Title"), MessageBoxButton.YesNo, MessageBoxImage.Information);
                        if (choice == MessageBoxResult.Yes && !string.IsNullOrEmpty(result.DownloadUrl))
                            SystemTools.StartShell(result.DownloadUrl!);
                    }
                    break;
                case UpdateStatus.Latest:
                    main.btnUpdateBadge.Visibility = Visibility.Collapsed;
                    if (manual)
                        MessageBox.Show(Loc.Get("Update_NoUpdates_Message", AppInfo.Version),
                            Loc.Get("Update_NoUpdates_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
                    break;
                case UpdateStatus.Offline:
                    main.btnUpdateBadge.Visibility = Visibility.Collapsed;
                    if (manual)
                        MessageBox.Show(Loc.Get("Update_Offline_Message"), Loc.Get("Update_Offline_Title"),
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                    Log.Write(Loc.Get("Update_Offline_Log"));
                    break;
                default:
                    main.btnUpdateBadge.Visibility = Visibility.Collapsed;
                    if (manual)
                        MessageBox.Show(Loc.Get("Update_Error_Message", result.ErrorMessage),
                            Loc.Get("Update_Error_Title"), MessageBoxButton.OK, MessageBoxImage.Error);
                    Log.Write(Loc.Get("Update_Error_Log", result.ErrorMessage));
                    break;
            }
        }
        catch (Exception ex) { Log.Write(Loc.Get("Update_UIError", ex.Message)); }
        finally { Ui.SetStatus(Loc.Get("Status_Ready")); }
    }
}
