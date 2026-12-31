using System.IO;
using System.Text;
using KazaWheel.Core;

namespace KazaWheel.App;

/// <summary>
/// Persists KazaWheelSettings to %APPDATA%\KazaWheel\settings.json using atomic temp-file replacement,
/// and safely falls back to defaults if the file does not exist or is corrupted.
/// </summary>
internal sealed class SettingsStore
{
    private readonly string _settingsFilePath;

    public SettingsStore(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            _settingsFilePath = customFilePath;
        }
        else
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _settingsFilePath = Path.Combine(appData, "KazaWheel", "settings.json");
        }
    }

    public string SettingsFilePath => _settingsFilePath;

    public KazaWheelSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return new KazaWheelSettings();
            }

            var json = File.ReadAllText(_settingsFilePath, Encoding.UTF8);
            return SettingsSerializer.DeserializeOrDefault(json);
        }
        catch
        {
            return new KazaWheelSettings();
        }
    }

    public void Save(KazaWheelSettings settings)
    {
        try
        {
            var directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = SettingsSerializer.Serialize(settings);
            var tempPath = _settingsFilePath + ".tmp";
            File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, _settingsFilePath, overwrite: true);
        }
        catch
        {
            // Never disrupt resident tray operation on transient filesystem errors.
        }
    }
}
