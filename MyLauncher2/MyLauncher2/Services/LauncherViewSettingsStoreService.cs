using System;
using System.IO;
using System.Text;
using System.Text.Json;
using MyLauncher2.Models;

namespace MyLauncher2.Services;

/// <summary>
/// LauncherViewSettings.json の読み書きを管理します。
/// </summary>
public sealed class LauncherViewSettingsStoreService
{
    private readonly string _configFilePath;
    private readonly string _backupFilePath;
    private readonly object _syncRoot = new();
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>
    /// ストアを初期化します。
    /// </summary>
    public LauncherViewSettingsStoreService(string configFilePath)
    {
        _configFilePath = configFilePath;
        _backupFilePath = configFilePath + ".bak";
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };
    }

    /// <summary>
    /// 設定を読み込みます。
    /// </summary>
    public LauncherViewSettings LoadOrCreateDefault()
    {
        lock (_syncRoot)
        {
            var loaded = TryReadConfig(_configFilePath);
            if (loaded is null && File.Exists(_backupFilePath))
            {
                loaded = TryReadConfig(_backupFilePath);
            }

            if (loaded is null)
            {
                var defaultSettings = Normalize(LauncherViewSettings.CreateDefault());
                Save(defaultSettings);
                return defaultSettings;
            }

            return Normalize(loaded);
        }
    }

    /// <summary>
    /// 設定を保存します。
    /// </summary>
    public void Save(LauncherViewSettings settings)
    {
        var normalized = Normalize(settings);

        lock (_syncRoot)
        {
            var directory = Path.GetDirectoryName(_configFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = _configFilePath + ".tmp";
            try
            {
                var json = JsonSerializer.Serialize(normalized, _jsonOptions);
                File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

                if (File.Exists(_configFilePath))
                {
                    File.Replace(tempPath, _configFilePath, _backupFilePath, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(tempPath, _configFilePath, overwrite: true);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }
    }

    private LauncherViewSettings? TryReadConfig(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            return JsonSerializer.Deserialize<LauncherViewSettings>(json, _jsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static LauncherViewSettings Normalize(LauncherViewSettings? settings)
    {
        if (settings is null)
        {
            return LauncherViewSettings.CreateDefault();
        }

        if (settings.SchemaVersion <= 0)
        {
            settings.SchemaVersion = 1;
        }

        return settings;
    }
}
