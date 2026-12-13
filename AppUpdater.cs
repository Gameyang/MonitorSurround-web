using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace MonitorSurround;

internal sealed record UpdateRelease(
    Version Version, string Tag, string ReleaseUrl,
    string? InstallerUrl, string? ChecksumUrl, string? InstallerSha256, long? InstallerBytes);

internal static class AppUpdater
{
    public const string LatestReleaseApiUrl = "https://api.github.com/repos/Gameyang/MonitorSurround-web/releases/latest";
    public const string AllowedDownloadPrefix = "https://github.com/Gameyang/MonitorSurround-web/releases/download/";
    public const string InstallerAssetName = "MonitorSurround-Setup-x64.exe";
    public const string ChecksumAssetName = "SHA256SUMS.txt";
    private const string InstallerExeName = "MonitorSurround.exe";

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("MonitorSurround", CurrentVersion.ToString()));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public static Version CurrentVersion
    {
        get
        {
            var version = typeof(AppUpdater).Assembly.GetName().Version;
            return version == null
                ? new Version(1, 0, 0)
                : new Version(version.Major, version.Minor, Math.Max(0, version.Build));
        }
    }

    public static bool IsInstalledCopy(string? processPath = null, string? localAppData = null)
    {
        string? actual = processPath ?? Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(actual)) return false;

        string appData = localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(appData)) return false;

        try
        {
            string expected = Path.GetFullPath(Path.Combine(appData, "Programs", "MonitorSurround", InstallerExeName));
            return string.Equals(Path.GetFullPath(actual), expected, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    public static bool IsAllowedDownloadUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url) &&
        url.StartsWith(AllowedDownloadPrefix, StringComparison.OrdinalIgnoreCase);

    public static bool TryParseTagVersion(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag)) return false;

        string text = tag.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
            text = text[1..];

        int suffixIndex = text.IndexOfAny(['-', '+']);
        if (suffixIndex >= 0)
            text = text[..suffixIndex];

        string[] parts = text.Split('.');
        if (parts.Length is < 2 or > 3) return false;

        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int major) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int minor))
        {
            return false;
        }

        int build = 0;
        if (parts.Length == 3 && !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out build))
            return false;

        version = new Version(major, minor, build);
        return true;
    }

    public static UpdateRelease? ParseLatestReleaseJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;

        if (root.TryGetProperty("draft", out var draftProp) && draftProp.ValueKind == JsonValueKind.True)
            return null;
        if (root.TryGetProperty("prerelease", out var preProp) && preProp.ValueKind == JsonValueKind.True)
            return null;

        string? tag = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
        if (!TryParseTagVersion(tag, out var version))
            return null;

        string releaseUrl = (root.TryGetProperty("html_url", out var urlProp) ? urlProp.GetString() : null)
            ?? $"https://github.com/Gameyang/MonitorSurround-web/releases/tag/{tag}";

        string? installerUrl = null;
        string? checksumUrl = null;
        string? installerSha256 = null;
        long? installerBytes = null;

        if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsProp.EnumerateArray())
            {
                string? name = asset.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
                string? downloadUrl = asset.TryGetProperty("browser_download_url", out var dlProp) ? dlProp.GetString() : null;
                if (string.Equals(name, InstallerAssetName, StringComparison.OrdinalIgnoreCase))
                {
                    installerUrl = downloadUrl;
                    if (asset.TryGetProperty("size", out var sizeProp) && sizeProp.TryGetInt64(out long bytes))
                        installerBytes = bytes;
                    if (asset.TryGetProperty("digest", out var digestProp) &&
                        digestProp.GetString() is string digest &&
                        digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    {
                        string hex = digest["sha256:".Length..].Trim();
                        if (IsHexSha256(hex))
                            installerSha256 = hex.ToLowerInvariant();
                    }
                }
                else if (string.Equals(name, ChecksumAssetName, StringComparison.OrdinalIgnoreCase))
                {
                    checksumUrl = downloadUrl;
                }
            }
        }

        return new UpdateRelease(version, tag!, releaseUrl, installerUrl, checksumUrl, installerSha256, installerBytes);
    }

    public static string? ParseSha256Sums(string content, string fileName)
    {
        if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(fileName))
            return null;

        foreach (string rawLine in content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            int split = line.IndexOfAny([' ', '\t']);
            if (split <= 0) continue;

            string hash = line[..split];
            if (!IsHexSha256(hash)) continue;

            string name = line[(split + 1)..].Trim().TrimStart('*');
            if (string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileName(name), fileName, StringComparison.OrdinalIgnoreCase))
            {
                return hash.ToLowerInvariant();
            }
        }
        return null;
    }

    public static async Task<UpdateRelease?> CheckLatestAsync(CancellationToken cancel = default)
    {
        using var response = await Http.GetAsync(LatestReleaseApiUrl, cancel).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
        return ParseLatestReleaseJson(json);
    }

    public static async Task<string> DownloadVerifiedInstallerAsync(
        UpdateRelease release, IProgress<int>? progress = null, CancellationToken cancel = default)
    {
        if (!IsAllowedDownloadUrl(release.InstallerUrl))
        {
            throw new InvalidOperationException(L.T(
                "업데이트 설치 파일의 다운로드 주소를 확인할 수 없습니다.",
                "The installer download URL could not be verified.",
                "インストーラーのダウンロード URL を確認できませんでした。",
                "无法验证安装程序的下载地址。"));
        }

        string? expectedHash = null;
        if (IsAllowedDownloadUrl(release.ChecksumUrl))
        {
            string sumsText = await Http.GetStringAsync(release.ChecksumUrl, cancel).ConfigureAwait(false);
            expectedHash = ParseSha256Sums(sumsText, InstallerAssetName);
        }
        expectedHash ??= release.InstallerSha256;

        if (!IsHexSha256(expectedHash))
        {
            throw new InvalidOperationException(L.T(
                "업데이트 파일의 SHA-256 체크섬 정보를 찾을 수 없습니다.",
                "Could not find the SHA-256 checksum for the update installer.",
                "アップデート ファイルの SHA-256 チェックサム情報が見つかりません。",
                "找不到更新安装包的 SHA-256 校验信息。"));
        }

        string safeTag = string.Concat(release.Tag.Where(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_'));
        if (string.IsNullOrEmpty(safeTag)) safeTag = release.Version.ToString();

        string updatesDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MonitorSurround", "updates");
        Directory.CreateDirectory(updatesDir);

        string finalPath = Path.Combine(updatesDir, $"MonitorSurround-Setup-{safeTag}.exe");
        string partPath = finalPath + "." + Guid.NewGuid().ToString("N") + ".part";

        try
        {
            using (var response = await Http.GetAsync(release.InstallerUrl, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                long? totalBytes = response.Content.Headers.ContentLength ?? release.InstallerBytes;
                long received = 0;
                int lastPercent = -1;

                using var stream = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
                using var file = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

                var buffer = new byte[81920];
                int read;
                while ((read = await stream.ReadAsync(buffer.AsMemory(), cancel).ConfigureAwait(false)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                    sha256.AppendData(buffer, 0, read);
                    received += read;
                    if (totalBytes > 0)
                    {
                        int percent = (int)Math.Clamp(received * 100 / totalBytes.Value, 0, 100);
                        if (percent != lastPercent)
                        {
                            lastPercent = percent;
                            progress?.Report(percent);
                        }
                    }
                }
                await file.FlushAsync(cancel).ConfigureAwait(false);

                string actualHash = Convert.ToHexStringLower(sha256.GetHashAndReset());
                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(L.T(
                        "다운로드한 업데이트 파일의 SHA-256 검증에 실패했습니다.",
                        "SHA-256 verification failed for the downloaded update.",
                        "ダウンロードしたアップデート ファイルの SHA-256 検証に失敗しました。",
                        "下载的更新文件未通过 SHA-256 校验。"));
                }
            }

            File.Move(partPath, finalPath, overwrite: true);
            progress?.Report(100);
            return finalPath;
        }
        catch
        {
            try { if (File.Exists(partPath)) File.Delete(partPath); }
            catch (IOException) { }
            throw;
        }
    }

    public static void LaunchInstallerUpdate(string installerPath, bool silentAndRelaunch)
    {
        Process.Start(new ProcessStartInfo(installerPath, silentAndRelaunch ? "/S /RUN" : "/RUN")
        {
            UseShellExecute = true
        });
    }

    private static bool IsHexSha256(string? value) =>
        value is { Length: 64 } && value.All(Uri.IsHexDigit);
}
