using System;
using System.IO;
using System.Text;
using System.Text.Json;
using MyLauncher2.Models;

namespace MyLauncher2.Services;

/// <summary>
/// <see cref="ActionTriggerConfig"/> を1世代バックアップ付きで読み書きするストアサービスです。
/// </summary>
public sealed class TriggerStoreService
{
    #region 定数

    // バックアップとアトミック置換に使う拡張子群
    private const string BackupExtension = ".bak";
    private const string TempExtension = ".tmp";

    #endregion

    #region フィールド

    // 永続化対象と1世代バックアップのパス
    private readonly string _filePath;
    private readonly string _backupFilePath;

    // JSON 入出力の共通設定
    private readonly JsonSerializerOptions _serializerOptions;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="TriggerStoreService"/> の新しいインスタンスを初期化します。
    /// </summary>
    /// <param name="filePath">保存先 <c>Triggers.json</c> のパス。</param>
    public TriggerStoreService(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("保存先パスが指定されていません。", nameof(filePath));
        }

        // 同一ディレクトリ配下に .bak / .tmp を置くためフルパスへ正規化する
        _filePath = Path.GetFullPath(filePath);
        _backupFilePath = _filePath + BackupExtension;
        _serializerOptions = CreateSerializerOptions();
    }

    #endregion

    #region メソッド

    /// <summary>
    /// <c>Triggers.json</c> を読み込みます。破損時は1世代バックアップからの復旧を試み、未存在時は既定値を返します。
    /// </summary>
    /// <returns>読み込んだ（または既定の）<see cref="ActionTriggerConfig"/>。</returns>
    public ActionTriggerConfig Load()
    {
        // 本ファイルが正常なら優先して採用する
        if (TryLoadFromFile(_filePath, out var primaryConfig))
        {
            return primaryConfig;
        }

        // 破損や欠損時は1世代バックアップからの復旧を試みる
        if (TryLoadFromFile(_backupFilePath, out var backupConfig))
        {
            return backupConfig;
        }

        // どちらも読めない場合は既定のトリガー設定へフォールバックする
        return new ActionTriggerConfig();
    }

    /// <summary>
    /// 既存 <c>Triggers.json</c> を1世代バックアップへ退避したうえで、<see cref="ActionTriggerConfig"/> をアトミックに保存します。
    /// </summary>
    /// <param name="config">保存するトリガー設定。</param>
    public void Save(ActionTriggerConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        EnsureDirectoryExists();

        // 一時ファイルへ書き出してから 1 世代退避と差し替えを行う
        var json = JsonSerializer.Serialize(config, _serializerOptions);
        var tempFilePath = _filePath + TempExtension;

        WriteAllTextUtf8(tempFilePath, json);
        RotateBackupIfNeeded();
        ReplaceWithTempFile(tempFilePath);
    }

    /// <summary>
    /// 1世代バックアップから本ファイルへ復元します。
    /// </summary>
    /// <returns>復元に成功した場合は <c>true</c>。</returns>
    public bool TryRestoreFromBackup()
    {
        if (!File.Exists(_backupFilePath))
        {
            return false;
        }

        // 壊れたバックアップで本ファイルを上書きしないよう事前検証する
        if (!TryLoadFromFile(_backupFilePath, out _))
        {
            return false;
        }

        EnsureDirectoryExists();
        File.Copy(_backupFilePath, _filePath, overwrite: true);
        return true;
    }

    /// <summary>
    /// 保存先ディレクトリが存在しない場合に作成します。
    /// </summary>
    private void EnsureDirectoryExists()
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    /// <summary>
    /// 既存の本ファイルを1世代バックアップへ退避します。
    /// </summary>
    private void RotateBackupIfNeeded()
    {
        if (!File.Exists(_filePath))
        {
            return;
        }

        // 世代数は常に最新 1 世代のみ維持する
        File.Copy(_filePath, _backupFilePath, overwrite: true);
    }

    /// <summary>
    /// 一時ファイルで本ファイルを置き換えます。
    /// </summary>
    /// <param name="tempFilePath">一時ファイルパス。</param>
    private void ReplaceWithTempFile(string tempFilePath)
    {
        if (File.Exists(_filePath))
        {
            File.Replace(tempFilePath, _filePath, destinationBackupFileName: null, ignoreMetadataErrors: true);
            return;
        }

        File.Move(tempFilePath, _filePath);
    }

    /// <summary>
    /// 指定ファイルからの JSON 読み込みを試行します。
    /// </summary>
    /// <param name="path">対象ファイルパス。</param>
    /// <param name="config">読み込み成功時の設定。</param>
    /// <returns>成功した場合は <c>true</c>。</returns>
    private bool TryLoadFromFile(string path, out ActionTriggerConfig config)
    {
        config = new ActionTriggerConfig();

        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            // 不完全な JSON や null  deserialization は失敗として扱いフォールバックへ回す
            var json = File.ReadAllText(path, Encoding.UTF8);
            var parsed = JsonSerializer.Deserialize<ActionTriggerConfig>(json, _serializerOptions);
            if (parsed is null)
            {
                return false;
            }

            config = parsed;
            return true;
        } catch
        {
            return false;
        }
    }

    /// <summary>
    /// UTF-8（BOMなし）でテキストファイルを書き込みます。
    /// </summary>
    /// <param name="path">出力先パス。</param>
    /// <param name="content">書き込む文字列。</param>
    private static void WriteAllTextUtf8(string path, string content)
    {
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        File.WriteAllText(path, content, encoding);
    }

    /// <summary>
    /// JSON シリアライザ用のオプションを生成します。
    /// </summary>
    /// <returns>設定済みオプション。</returns>
    private static JsonSerializerOptions CreateSerializerOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };
    }

    #endregion
}