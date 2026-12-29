using System.Text.Json;
using Microsoft.Win32;

namespace WordwellDesktop;

internal sealed class DesktopSettings
{
    public string Theme { get; set; } = "System";
    public List<string> Saved { get; set; } = [];
    private static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Wordwell");
    private static string FilePath => Path.Combine(Folder, "settings.json");

    public static DesktopSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var settings = JsonSerializer.Deserialize<DesktopSettings>(File.ReadAllText(FilePath)) ?? new();
                if (settings.Theme is not ("System" or "Light" or "Dark")) settings.Theme = "System";
                settings.Saved ??= [];
                return settings;
            }
        }
        catch { }
        return new();
    }
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            File.Move(temp, FilePath, true);
            return true;
        }
        catch { return false; }
    }
    public bool IsDark()
    {
        if (Theme == "Dark") return true;
        if (Theme == "Light") return false;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch { return false; }
    }
}

internal sealed record Palette(Color Background, Color Paper, Color Ink, Color Muted,
    Color Accent, Color Line, Color Soft, Color Day, Color Highlight)
{
    public static Palette For(bool dark)
    {
        static Color C(string hex) => ColorTranslator.FromHtml(hex);
        return dark
            ? new(C("#111111"), C("#1c1a18"), C("#F3EEE3"), C("#bdb2a3"), C("#f18a5e"), C("#3e3730"), C("#29241f"), C("#111111"), C("#D9541E"))
            : new(C("#F3EEE3"), C("#fffaf1"), C("#111111"), C("#62584d"), C("#a43a13"), C("#d7cdbd"), C("#e9dfd0"), C("#111111"), C("#D9541E"));
    }
}
