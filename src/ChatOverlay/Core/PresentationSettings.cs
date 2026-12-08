using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChatOverlay.Core;

public sealed record PresentationSettings
{
    public const double ExpandedOpacity = 1.0;
    public const double DefaultExpandedWidth = 480;
    public const double DefaultExpandedHeight = 720;

    public int Version { get; init; } = 3;
    public bool AlwaysOnTop { get; init; } = true;
    public bool CaptureProtectionEnabled { get; init; }
    public bool GlobalShortcutEnabled { get; init; } = true;
    public int GlobalShortcutModifiers { get; init; } = (int)ChatOverlay.Core.GlobalShortcutModifiers.Control
        | (int)ChatOverlay.Core.GlobalShortcutModifiers.Alt;
    public int GlobalShortcutVirtualKey { get; init; } = 0x20;

    public static PresentationSettings Defaults { get; } = new();

    [JsonIgnore]
    public GlobalShortcutCombination ShortcutCombination => new(
        (ChatOverlay.Core.GlobalShortcutModifiers)GlobalShortcutModifiers,
        GlobalShortcutVirtualKey);

    public static (double Width, double Height) GetStartupSize(double workAreaWidth, double workAreaHeight) =>
        (Math.Max(320, Math.Min(DefaultExpandedWidth, workAreaWidth)),
         Math.Max(500, Math.Min(DefaultExpandedHeight, workAreaHeight)));
}

public sealed class PresentationSettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string FilePath { get; }

    public PresentationSettingsStore(string? localApplicationData = null)
    {
        var root = localApplicationData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
            throw new InvalidOperationException("A fully qualified local application data directory is required.");
        FilePath = Path.GetFullPath(Path.Combine(root, "ChatOverlay", "presentation-settings.json"));
    }

    public PresentationSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return PresentationSettings.Defaults;
            var loaded = JsonSerializer.Deserialize<PresentationSettings>(File.ReadAllText(FilePath));
            if (loaded is not { Version: 1 or 2 or 3 }) return PresentationSettings.Defaults;
            var combination = loaded.ShortcutCombination;
            if (!GlobalShortcutPolicy.IsValid(combination)) combination = GlobalShortcutPolicy.Default;
            return loaded with
            {
                Version = 3,
                CaptureProtectionEnabled = loaded.Version == 3 && loaded.CaptureProtectionEnabled,
                GlobalShortcutModifiers = (int)combination.Modifiers,
                GlobalShortcutVirtualKey = combination.VirtualKey
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return PresentationSettings.Defaults;
        }
    }

    public void Save(PresentationSettings settings)
    {
        var directory = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = FilePath + $".{Guid.NewGuid():N}.tmp";
        var combination = GlobalShortcutPolicy.IsValid(settings.ShortcutCombination)
            ? settings.ShortcutCombination
            : GlobalShortcutPolicy.Default;
        var normalized = settings with
        {
            Version = 3,
            GlobalShortcutModifiers = (int)combination.Modifiers,
            GlobalShortcutVirtualKey = combination.VirtualKey
        };
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(normalized, Options));
            File.Move(temporaryPath, FilePath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
