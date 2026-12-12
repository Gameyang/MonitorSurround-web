using System.Globalization;

namespace MonitorSurround;

internal static class L
{
    public static readonly string[] Codes = ["ko", "en", "ja", "zh-CN"];
    public static readonly string[] Names = ["한국어", "English", "日本語", "简体中文"];
    private static readonly string Preference = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorSurround", "language.txt");

    public static string Code { get; private set; } = Resolve(null, CultureInfo.CurrentUICulture.Name);
    public static string Font => T("Malgun Gothic", "Segoe UI", "Yu Gothic UI", "Microsoft YaHei UI");
    public static string PlaybackCompleted => T("재생이 끝났습니다.", "Playback finished.", "再生が終了しました。", "播放完成。");

    public static string Resolve(string? preference, string system)
    {
        static string? Match(string? value) => value?.Trim().Split('-', '_')[0].ToLowerInvariant() switch
        {
            "ko" => "ko", "en" => "en", "ja" => "ja", "zh" => "zh-CN", _ => null
        };
        return Match(preference) ?? Match(system) ?? "en";
    }

    public static void Initialize(string? requested)
    {
        string? saved = null;
        try { if (File.Exists(Preference)) saved = File.ReadAllText(Preference); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        Code = Resolve(requested, Resolve(saved, InstallerLanguage() ?? CultureInfo.CurrentUICulture.Name));
    }

    private static string? InstallerLanguage()
    {
        const string key = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\MonitorSurround";
        try
        {
            return Microsoft.Win32.Registry.GetValue(key, "InstallerLanguage", null) switch
            {
                "1042" => "ko", "1033" => "en", "1041" => "ja", "2052" => "zh-CN", _ => null
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }

    public static void Save(string code)
    {
        if (!Codes.Contains(code)) throw new ArgumentOutOfRangeException(nameof(code));
        Directory.CreateDirectory(Path.GetDirectoryName(Preference)!);
        File.WriteAllText(Preference, code);
        Code = code;
    }

    public static string T(string ko, string en, string ja, string zh) =>
        Code switch { "ko" => ko, "ja" => ja, "zh-CN" => zh, _ => en };

    public static string F(string ko, string en, string ja, string zh, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(ko, en, ja, zh), args);
}
