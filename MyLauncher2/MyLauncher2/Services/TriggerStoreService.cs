// ファイルパス: Services/TriggerStoreService.cs（全文）
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using MyLauncher2.Models;

namespace MyLauncher2.Services;

#region トリガー設定永続化サービス

/// <summary>Triggers.json の読み込み、正規化、アトミック保存、1世代バックアップを管理するサービス。</summary>
public sealed class TriggerStoreService
{
    // 保存先パス、排他制御、シリアライズ設定
    private readonly string _configFilePath;
    private readonly string _backupFilePath;
    private readonly object _syncRoot = new();
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>既定の保存先（%LocalAppData%\MyLauncher2\Triggers.json）で初期化する。</summary>
    public TriggerStoreService()
        : this(GetDefaultConfigPath())
    {
    }

    /// <summary>保存先ファイルパスを指定して初期化する。</summary>
    /// <param name="configFilePath">Triggers.json のフルパス。</param>
    public TriggerStoreService(string configFilePath)
    {
        // 主ファイルと 1 世代バックアップパスを確定
        _configFilePath = configFilePath;
        _backupFilePath = configFilePath + ".bak";

        // キャメルケースかつ可読性の高い JSON 設定
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };
    }

    /// <summary>現在の設定ファイルパスを取得する。</summary>
    public string ConfigFilePath => _configFilePath;

    #region 読み込み・適用

    /// <summary>Triggers.json を読み込む（既存呼び出し側との互換用）。</summary>
    public ActionTriggerConfig Load()
    {
        // App.xaml.cs 側の移行が終わるまでの互換入口
        return LoadOrCreateDefault();
    }

    /// <summary>Triggers.json を保存する（既存呼び出し側との互換用）。</summary>
    /// <param name="config">保存するトリガー設定。</param>
    public void Save(ActionTriggerConfig config)
    {
        // App.xaml.cs 側の移行が終わるまでの互換入口
        ApplyTriggerConfig(config);
    }

    /// <summary>Triggers.json を読み込み、破損時は .bak へフォールバックし、未存在時は既定値を生成する。</summary>
    public ActionTriggerConfig LoadOrCreateDefault()
    {
        lock (_syncRoot)
        {
            // 主ファイル → .bak → 既定値生成の順で解決
            var loaded = TryReadConfig(_configFilePath);
            if (loaded is null && File.Exists(_backupFilePath))
            {
                loaded = TryReadConfig(_backupFilePath);
            }

            if (loaded is null)
            {
                var defaultConfig = NormalizeConfig(ActionTriggerConfig.CreateDefault());
                ApplyTriggerConfig(defaultConfig);
                return defaultConfig;
            }

            return NormalizeConfig(loaded);
        }
    }

    /// <summary>トリガー設定を正規化し、Triggers.json と .bak をアトミック更新する。</summary>
    /// <param name="config">適用するトリガー設定。</param>
    public void ApplyTriggerConfig(ActionTriggerConfig config)
    {
        // 保存前に欠損や下限値を正規化
        var normalized = NormalizeConfig(config);

        lock (_syncRoot)
        {
            // 保存先ディレクトリを作成
            var directory = Path.GetDirectoryName(_configFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // .tmp へ書き出してからアトミック置換
            var tempFilePath = _configFilePath + ".tmp";
            var json = JsonSerializer.Serialize(normalized, _jsonOptions);
            File.WriteAllText(tempFilePath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            if (File.Exists(_configFilePath))
            {
                File.Replace(
                    sourceFileName: tempFilePath,
                    destinationFileName: _configFilePath,
                    destinationBackupFileName: _backupFilePath,
                    ignoreMetadataErrors: true);
            } else
            {
                File.Move(tempFilePath, _configFilePath, overwrite: true);
            }
        }
    }

    #endregion

    #region 内部補助

    /// <summary>既定の Triggers.json パスを返す。</summary>
    private static string GetDefaultConfigPath()
    {
        // %LocalAppData%\MyLauncher2\Triggers.json を構築
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "MyLauncher2", "Triggers.json");
    }

    /// <summary>指定パスの JSON を読み込み、失敗時は null を返す。</summary>
    private ActionTriggerConfig? TryReadConfig(string filePath)
    {
        // 未存在時はフォールバック元として扱わない
        if (!File.Exists(filePath))
        {
            return null;
        }

        try
        {
            // JSON を読み込んでデシリアライズ
            var json = File.ReadAllText(filePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<ActionTriggerConfig>(json, _jsonOptions);
        } catch
        {
            // 破損やロック時は呼び出し元でフォールバックさせる
            return null;
        }
    }

    /// <summary>読み込み・保存後の設定を正規化し、null 補完と下限補正を行う。</summary>
    private static ActionTriggerConfig NormalizeConfig(ActionTriggerConfig? config)
    {
        // null 時は既定値へフォールバック
        if (config is null)
        {
            return ActionTriggerConfig.CreateDefault();
        }

        // ネスト設定の null 補完
        config.DesktopDoubleClickHook ??= new DesktopDoubleClickTriggerConfig();
        config.ChordKeyHook ??= new ChordKeyTriggerConfig();
        config.DoubleTapKeyHook ??= new DoubleTapKeyTriggerConfig();
        config.SingleKeys ??= new SingleKeyTriggerConfig();

        // キー一覧の null 補完
        config.ChordKeyHook.Keys ??= new List<string>();
        config.DoubleTapKeyHook.Keys ??= new List<string>();
        config.SingleKeys.Keys ??= new List<string>();

        // スキーマバージョンとダブルクリック間隔の下限補正
        if (config.SchemaVersion <= 0)
        {
            config.SchemaVersion = 1;
        }

        if (config.DesktopDoubleClickHook.TimeoutMs <= 0)
        {
            config.DesktopDoubleClickHook.TimeoutMs = 400;
        }

        return config;
    }

    #endregion
}

#endregion