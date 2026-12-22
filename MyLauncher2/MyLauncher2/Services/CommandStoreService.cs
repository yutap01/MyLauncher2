using System;
using System.IO;
using System.Text;
using System.Text.Json;
using MyLauncher2.Models;

namespace MyLauncher2.Services;

/// <summary>
/// <see cref="CommandsDocument"/> を1世代バックアップ付きで読み書きするストアサービスです。
/// </summary>
public sealed class CommandStoreService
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
    /// <see cref="CommandStoreService"/> の新しいインスタンスを初期化します。
    /// </summary>
    /// <param name="filePath">保存先 <c>Commands.json</c> のパス。</param>
    public CommandStoreService(string filePath)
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
    /// <c>Commands.json</c> を読み込みます。破損時は1世代バックアップからの復旧を試み、未存在時は既定ドキュメントを返します。
    /// </summary>
    /// <returns>読み込んだ（または既定の）<see cref="CommandsDocument"/>。</returns>
    public CommandsDocument Load()
    {
        // 本ファイルが正常なら優先して採用する
        if (TryLoadFromFile(_filePath, out var primaryDocument))
        {
            return primaryDocument;
        }

        // 破損や欠損時は1世代バックアップからの復旧を試みる
        if (TryLoadFromFile(_backupFilePath, out var backupDocument))
        {
            return backupDocument;
        }

        // どちらも読めない場合は既定のドキュメントへフォールバックする
        return CreateDefaultDocument();
    }

    /// <summary>
    /// 既存 <c>Commands.json</c> を1世代バックアップへ退避したうえで、<see cref="CommandsDocument"/> をアトミックに保存します。
    /// </summary>
    /// <param name="document">保存するドキュメント。</param>
    public void Save(CommandsDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        EnsureDirectoryExists();

        // スキーマ情報と更新日時を整えてから一時ファイルへ書き出す
        var preparedDocument = PrepareDocumentForSave(document);
        var json = JsonSerializer.Serialize(preparedDocument, _serializerOptions);
        var tempFilePath = _filePath + TempExtension;

        try
        {
            // 1 世代バックアップのローテーション後に本ファイルを差し替える
            WriteAllTextUtf8(tempFilePath, json);
            RotateBackupIfNeeded();
            ReplaceWithTempFile(tempFilePath);
        } catch
        {
            // 失敗時に残留した一時ファイルを掃除する
            TryDeleteFile(tempFilePath);
            throw;
        }
    }

    /// <summary>
    /// 指定ファイルが存在する場合にベストエフォートで削除します。
    /// </summary>
    /// <param name="path">削除対象パス。</param>
    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        } catch
        {
            // 後始末失敗で元の例外を隠蔽しない
        }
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
    /// 保存前にスキーマバージョンと更新日時を正規化します。
    /// </summary>
    /// <param name="document">対象ドキュメント。</param>
    /// <returns>正規化済みドキュメント。</returns>
    private static CommandsDocument PrepareDocumentForSave(CommandsDocument document)
    {
        // 現行スキーマへ揃えて保存時刻を更新する
        document.SchemaVersion = CommandsDocument.CurrentSchemaVersion;
        document.UpdatedAt = DateTimeOffset.UtcNow;
        return document;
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
    /// <param name="document">読み込み成功時のドキュメント。</param>
    /// <returns>成功した場合は <c>true</c>。</returns>
    private bool TryLoadFromFile(string path, out CommandsDocument document)
    {
        document = CreateDefaultDocument();

        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            // 不完全な JSON や null デシリアライズは失敗としてフォールバックへ回す
            var json = File.ReadAllText(path, Encoding.UTF8);
            var parsed = JsonSerializer.Deserialize<CommandsDocument>(json, _serializerOptions);
            if (parsed is null)
            {
                return false;
            }

            document = parsed;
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
    /// 既定の空ドキュメントを生成します。
    /// </summary>
    /// <returns>初期化済みの <see cref="CommandsDocument"/>。</returns>
    private static CommandsDocument CreateDefaultDocument()
    {
        // 初回や全滅時でも安全に扱える最小ドキュメントを返す
        return new CommandsDocument
        {
            SchemaVersion = CommandsDocument.CurrentSchemaVersion,
            UpdatedAt = DateTimeOffset.UtcNow
        };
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