using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Web.Script.Serialization;

namespace DeskLock
{
    public class UpdateCheckResult
    {
        public bool Success { get; set; }
        public bool UpdateAvailable { get; set; }
        public string LatestVersion { get; set; }
        public string DownloadUrl { get; set; }
        public string Notes { get; set; }
        public string ErrorMessage { get; set; }
    }

    public static class AppUpdater
    {
        public const string CurrentVersion = "1.1.8";
        private static readonly string[] ManifestUrls = new[]
        {
            "https://nexra-apps.pages.dev/downloads/version.json",
            "https://raw.githubusercontent.com/TrevynKotter999/nexra-apps/main/downloads/version.json"
        };

        public static UpdateCheckResult CheckForUpdates()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            }
            catch { }

            string lastError = "Could not reach update server.";
            var serializer = new JavaScriptSerializer();

            foreach (var baseUrl in ManifestUrls)
            {
                try
                {
                    string url = baseUrl + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    using (var client = new WebClient())
                    {
                        client.Headers.Add("User-Agent", "DeskLock/" + CurrentVersion);
                        string json = client.DownloadString(url);
                        var manifest = serializer.Deserialize<UpdateManifest>(json);
                        if (manifest == null || string.IsNullOrWhiteSpace(manifest.version))
                            continue;

                        bool hasUpdate = CompareVersions(manifest.version, CurrentVersion) > 0;
                        return new UpdateCheckResult
                        {
                            Success = true,
                            UpdateAvailable = hasUpdate,
                            LatestVersion = manifest.version.Trim(),
                            DownloadUrl = string.IsNullOrWhiteSpace(manifest.downloadUrl)
                                ? "https://nexra-apps.pages.dev/downloads/DeskLock.exe"
                                : manifest.downloadUrl.Trim(),
                            Notes = manifest.notes ?? ""
                        };
                    }
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                }
            }

            return new UpdateCheckResult
            {
                Success = false,
                ErrorMessage = lastError
            };
        }

        private static int CompareVersions(string a, string b)
        {
            Version va, vb;
            if (Version.TryParse(a, out va) && Version.TryParse(b, out vb))
                return va.CompareTo(vb);
            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public static bool DownloadAndInstallUpdate(string downloadUrl, out string error)
        {
            error = null;
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                string currentExe = Assembly.GetExecutingAssembly().Location;
                string tempExe = Path.Combine(Path.GetTempPath(), "DeskLock_update.exe");
                string batPath = Path.Combine(Path.GetTempPath(), "desklock_updater.bat");

                using (var client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "DeskLock/" + CurrentVersion);
                    client.DownloadFile(downloadUrl + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds(), tempExe);
                }

                if (!File.Exists(tempExe) || new FileInfo(tempExe).Length < 10000)
                {
                    error = "Downloaded update file was invalid.";
                    return false;
                }

                string script = string.Join("\r\n", new[]
                {
                    "@echo off",
                    "ping -n 2 127.0.0.1 >nul",
                    "for /L %%i in (1,1,15) do (",
                    string.Format("  copy /y \"{0}\" \"{1}\" >nul 2>&1 && goto copied", tempExe, currentExe),
                    "  ping -n 2 127.0.0.1 >nul",
                    ")",
                    ":copied",
                    string.Format("del \"{0}\" >nul 2>&1", tempExe),
                    string.Format("start \"\" \"{0}\"", currentExe),
                    "del \"%~f0\" >nul 2>&1"
                });
                File.WriteAllText(batPath, script);

                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c \"" + batPath + "\"",
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
