// Services/SettingsService.cs
using MediaEditWPF.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;

namespace MediaEditWPF.Services;

public class SettingsService
{
    private readonly string _iniFilePath;
    private static readonly Mutex _mutex = new(false, "MediaEditWPF.SettingsMutex");

    public SettingsService()
    { // Place INI file next to the application's executable
        _iniFilePath = Path.Combine(AppContext.BaseDirectory, "MediaEditWPF.settings.ini");
    }

    public ApplicationSettings Load()
    {
        var settings = new ApplicationSettings();
        if (!File.Exists(_iniFilePath))
        {
            return settings; // Return defaults if file doesn't exist
        }

        var settingsDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var lines = File.ReadAllLines(_iniFilePath);
            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();
                if (trimmedLine.StartsWith(';') || trimmedLine.StartsWith('#') || !trimmedLine.Contains('='))
                    continue;

                var parts = trimmedLine.Split('=', 2);
                if (parts.Length == 2)
                {
                    settingsDict[parts[0].Trim()] = parts[1].Trim();
                }
            }

            // Use reflection to set properties
            foreach (var prop in typeof(ApplicationSettings).GetProperties())
            {
                if (settingsDict.TryGetValue(prop.Name, out var value))
                {
                    try
                    {
                        if (prop.PropertyType.IsEnum)
                        {
                            prop.SetValue(settings, Enum.Parse(prop.PropertyType, value, true));
                        }
                        else
                        {
                            prop.SetValue(settings, Convert.ChangeType(value, prop.PropertyType));
                        }
                    }
                    catch { /* Ignore conversion errors, keep default */ }
                }
            }
        }
        catch (IOException)
        {
            // Failed to read file, return defaults
        }

        return settings;
    }

    public void Save(ApplicationSettings settings)
    {
        if (!_mutex.WaitOne(TimeSpan.FromSeconds(2)))
        {
            // TODO: notify user about lock
            return;
        }

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("; MediaEditWPF Settings");
            sb.AppendLine($"; Last saved on {DateTime.Now}");
            sb.AppendLine();

            foreach (var prop in typeof(ApplicationSettings).GetProperties())
            {
                var value = prop.GetValue(settings)?.ToString() ?? string.Empty;
                sb.AppendLine($"{prop.Name}={value}");
            }

            File.WriteAllText(_iniFilePath, sb.ToString());
        }
        finally
        {
            _mutex.ReleaseMutex();
        }
    }
}