using System;
using System.IO;
using System.Text.Json;

namespace WindowsEdgeLight;

/// <summary>
/// Application settings that persist across sessions
/// </summary>
public class AppSettings
{
    private static readonly string SettingsFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "WindowsEdgeLight",
        "settings.json");

    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>
    /// When enabled, excludes the edge light from screen capture (Teams, screenshots, etc.)
    /// Note: When enabled, screenshots won't capture the edge light effect
    /// </summary>
    public bool ExcludeFromCapture { get; set; } = true;

    /// <summary>
    /// Whether the edge light is on or off (persisted across restarts)
    /// </summary>
    public bool IsLightOn { get; set; } = true;

    public bool TypingRevealEnabled { get; set; } = true;

    /// <summary>
    /// Brightness/opacity of the edge light, in the range [0.2, 1.0]
    /// </summary>
    public double Brightness { get; set; } = 1.0;

    /// <summary>
    /// Color temperature of the edge light, in the range [0.0, 1.0]
    /// where 0.0 = coolest (blue-white) and 1.0 = warmest (amber)
    /// </summary>
    public double ColorTemperature { get; set; } = 0.5;

    /// <summary>
    /// Width of the light frame in device-independent pixels, in the range [10, 150]
    /// </summary>
    public double FrameThickness { get; set; } = 80;

    /// <summary>
    /// Outer corner radius of the light frame, in the range [0, 200] where 0 = square corners
    /// </summary>
    public double CornerRadius { get; set; } = 100;

    /// <summary>
    /// Empty space between the display border and the light frame, in the range [0, 100]
    /// </summary>
    public double EdgeGap { get; set; } = 20;

    /// <summary>
    /// Whether to show toggle button in the control window
    /// </summary>
    public bool ShowToggleButton { get; set; } = true;

    /// <summary>
    /// Whether to show brightness buttons in the control window
    /// </summary>
    public bool ShowBrightnessButtons { get; set; } = true;

    /// <summary>
    /// Whether to show color temperature buttons in the control window
    /// </summary>
    public bool ShowColorTempButtons { get; set; } = true;

    /// <summary>
    /// Whether to show window control buttons (toggle, switch monitor, all monitors) in the control window
    /// </summary>
    public bool ShowMonitorControlButtons { get; set; } = true;

    /// <summary>
    /// Load settings from disk
    /// </summary>
    public static AppSettings Load() => LoadFrom(SettingsFilePath);

    internal static AppSettings LoadFrom(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                var json = File.ReadAllText(filePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, ReadOptions);

                // Validate deserialized settings
                if (settings != null)
                {
                    settings.Normalize();
                    return settings;
                }
            }
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to parse settings file: {ex.Message}");
            // Delete corrupted settings file
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch { /* Ignore deletion errors */ }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load settings: {ex.Message}");
        }

        return new AppSettings();
    }

    public void Normalize()
    {
        Brightness = NormalizeDouble(Brightness, 0.2, 1.0, 1.0);
        ColorTemperature = NormalizeDouble(ColorTemperature, 0.0, 1.0, 0.5);
        FrameThickness = NormalizeDouble(FrameThickness, 10, 150, 80);
        CornerRadius = NormalizeDouble(CornerRadius, 0, 200, 100);
        EdgeGap = NormalizeDouble(EdgeGap, 0, 100, 20);
    }

    /// <summary>
    /// Save settings to disk
    /// </summary>
    public void Save() => SaveTo(SettingsFilePath);

    internal void SaveTo(string filePath)
    {
        try
        {
            var directory = Path.GetDirectoryName(filePath);
            if (directory != null && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Normalize();
            var json = JsonSerializer.Serialize(this, WriteOptions);
            var tempFilePath = Path.Combine(
                directory ?? Path.GetTempPath(),
                $"{Path.GetFileName(filePath)}.{Guid.NewGuid():N}.tmp");

            try
            {
                File.WriteAllText(tempFilePath, json);
                File.Move(tempFilePath, filePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempFilePath))
                {
                    File.Delete(tempFilePath);
                }
            }
        }
        catch (IOException ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save settings: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save settings: {ex.Message}");
        }
    }

    private static double NormalizeDouble(double value, double min, double max, double fallback)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }
}
