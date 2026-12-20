// ファイルパス: Services/CommandUsageStatsStoreService.cs（全文）
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using MyLauncher2.Models;

namespace MyLauncher2.Services;

#region コマンド使用統計永続化サービス

/// <summary>UsageStats.json の読み込み、ダーティ管理、アトミック保存、1世代バックアップを管理するサービス。</summary>
public sealed class CommandUsageStatsStoreService : IDisposable
{
    /// <summary>3段構え保存の既定定期間隔（3分）。</summary>
    public static readonly TimeSpan DefaultSaveInterval = TimeSpan.FromMinutes(3);

    /// <summary>保存先ファイルパス。</summary>
    private readonly string _statsFilePath;

    /// <summary>1世代バックアップファイルパス。</summary>
    private readonly string _backupFilePath;

    /// <summary>排他制御用ロックオブジェクト。</summary>
    private readonly object _syncRoot = new();

    /// <summary>JSON シリアライズ設定。</summary>
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>メモリ上の使用統計データ。</summary>
    private CommandUsageStats _stats = CommandUsageStats.CreateDefault();

    /// <summary>未保存の変更が存在するかを示すダーティフラグ。</summary>
    private bool _isDirty;

    /// <summary>破棄済みフラグ。</summary>
    private bool _isDisposed;

    /// <summary>既定の保存先（%LocalAppData%\MyLauncher2\UsageStats.json）で初期化する。</summary>
    public CommandUsageStatsStoreService()
        : this(GetDefaultStatsPath())
    {
    }

    /// <summary>保存先ファイルパスを指定して初期化する。</summary>
    /// <param name="statsFilePath">UsageStats.json のフルパス。</param>
    public CommandUsageStatsStoreService(string statsFilePath)
    {
        // 主ファイルと 1 世代バックアップパスを確定
        _statsFilePath = statsFilePath;
        _backupFilePath = statsFilePath + ".bak";

        // キャメルケースかつ可読性の高い JSON 設定
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };
    }

    /// <summary>現在の統計ファイルパスを取得する。</summary>
    public string StatsFilePath => _statsFilePath;

    /// <summary>未保存の変更が存在するかを取得する。</summary>
    public bool IsDirty
    {
        get
        {
            lock (_syncRoot)
            {
                // ダーティフラグをスレッドセーフに参照
                return _isDirty;
            }
        }
    }

    #region 読み込み・参照・更新・削除

    /// <summary>UsageStats.json を読み込み、破損時は .bak へフォールバックし、未存在時は空統計を返す。</summary>
    public CommandUsageStats LoadOrCreateDefault()
    {
        lock (_syncRoot)
        {
            // 主ファイル → .bak → 空統計の順で解決
            var loaded = TryReadStats(_statsFilePath);
            if (loaded is null && File.Exists(_backupFilePath))
            {
                loaded = TryReadStats(_backupFilePath);
            }

            _stats = NormalizeStats(loaded);
            _isDirty = false;
            return _stats;
        }
    }

    /// <summary>指定コマンドIDの統計エントリを取得する（存在しない場合は null）。</summary>
    /// <param name="commandId">コマンドID（Guid文字列）。</param>
    public CommandUsageEntry? TryGetEntry(string commandId)
    {
        // 空IDは対象外
        if (string.IsNullOrWhiteSpace(commandId))
        {
            return null;
        }

        lock (_syncRoot)
        {
            // メモリ上の辞書から参照
            return _stats.Entries.TryGetValue(commandId, out var entry) ? entry : null;
        }
    }

    /// <summary>コマンド実行成功時にメモリ上の UsageCount と LastUsedAt を更新し、ダーティ化する。</summary>
    /// <param name="commandId">コマンドID（Guid文字列）。</param>
    /// <param name="executedAt">実行日時（省略時はローカル時刻）。</param>
    public void RecordExecution(string commandId, DateTimeOffset? executedAt = null)
    {
        // 空IDは記録しない
        if (string.IsNullOrWhiteSpace(commandId))
        {
            return;
        }

        var localTimestamp = (executedAt ?? DateTimeOffset.Now).ToLocalTime();

        lock (_syncRoot)
        {
            // 既存エントリ取得または新規作成（孤立ID整理は行わない）
            if (!_stats.Entries.TryGetValue(commandId, out var entry) || entry is null)
            {
                entry = new CommandUsageEntry();
                _stats.Entries[commandId] = entry;
            }

            entry.UsageCount++;
            entry.LastUsedAt = localTimestamp;
            _isDirty = true;
        }
    }

    /// <summary>指定コマンドIDに紐づく統計エントリを削除し、必要に応じて即時保存する。</summary>
    /// <param name="commandId">削除対象コマンドID。</param>
    /// <param name="flushImmediately">即座にディスクへ書き込む場合は true。</param>
    /// <returns>1件以上削除された場合は true。</returns>
    public bool RemoveByCommandId(string commandId, bool flushImmediately = false)
    {
        if (string.IsNullOrWhiteSpace(commandId))
        {
            return false;
        }

        // 現行ID・互換プレフィックス・万が一の関連サブキー候補を収集
        var candidateKeys = new[]
        {
            commandId,
            $"cmd:{commandId}"
        };
        var subPrefix = $"sub:{commandId}:";
        var removedCount = 0;

        lock (_syncRoot)
        {
            if (_isDisposed)
            {
                return false;
            }

            _stats.Entries ??= new Dictionary<string, CommandUsageEntry>(StringComparer.OrdinalIgnoreCase);

            foreach (var key in candidateKeys)
            {
                if (_stats.Entries.Remove(key))
                {
                    removedCount++;
                }
            }

            if (_stats.Entries.Count > 0)
            {
                var subKeys = new List<string>();
                foreach (var key in _stats.Entries.Keys)
                {
                    if (key.StartsWith(subPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        subKeys.Add(key);
                    }
                }

                foreach (var key in subKeys)
                {
                    if (_stats.Entries.Remove(key))
                    {
                        removedCount++;
                    }
                }
            }

            if (removedCount == 0)
            {
                return false;
            }

            _isDirty = true;

            if (flushImmediately)
            {
                SaveCoreLocked();
                _isDirty = false;
            }
        }

        return true;
    }

    #endregion

    #region 保存（3段構え呼び出し用）

    /// <summary>ダーティフラグが立っている場合のみ UsageStats.json をアトミック保存する。</summary>
    /// <returns>実際にディスクへ書き込んだ場合は true。</returns>
    public bool FlushIfDirty()
    {
        lock (_syncRoot)
        {
            // 未変更または破棄済みなら I/O をスキップ
            if (_isDisposed || !_isDirty)
            {
                return false;
            }

            SaveCoreLocked();
            _isDirty = false;
            return true;
        }
    }

    /// <summary>ダーティ状態に関わらず現在の統計を即時保存する。</summary>
    public void SaveNow()
    {
        lock (_syncRoot)
        {
            // 破棄済みガード
            if (_isDisposed)
            {
                return;
            }

            SaveCoreLocked();
            _isDirty = false;
        }
    }

    #endregion

    #region 内部補助

    /// <summary>既定の UsageStats.json パスを返す。</summary>
    private static string GetDefaultStatsPath()
    {
        // %LocalAppData%\MyLauncher2\UsageStats.json を構築
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "MyLauncher2", "UsageStats.json");
    }

    /// <summary>指定パスの JSON を読み込み、失敗時は null を返す。</summary>
    private CommandUsageStats? TryReadStats(string filePath)
    {
        // ファイル未存在時は null を返す
        if (!File.Exists(filePath))
        {
            return null;
        }

        try
        {
            // JSON を読み込んでデシリアライズ
            var json = File.ReadAllText(filePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<CommandUsageStats>(json, _jsonOptions);
        } catch
        {
            // 破損・ロック時は呼び出し元でフォールバックさせる
            return null;
        }
    }

    /// <summary>読み込み後の統計を正規化し、null 補完を行う。</summary>
    private static CommandUsageStats NormalizeStats(CommandUsageStats? stats)
    {
        // 破損・未存在時は空統計で復旧
        if (stats is null)
        {
            return CommandUsageStats.CreateDefault();
        }

        if (stats.SchemaVersion <= 0)
        {
            stats.SchemaVersion = 1;
        }

        // 辞書の null 補完と大文字小文字無視のキー比較を維持
        var normalizedEntries = new Dictionary<string, CommandUsageEntry>(StringComparer.OrdinalIgnoreCase);
        if (stats.Entries is not null)
        {
            foreach (var pair in stats.Entries)
            {
                if (string.IsNullOrWhiteSpace(pair.Key))
                {
                    continue;
                }

                var entry = pair.Value ?? new CommandUsageEntry();
                if (entry.UsageCount < 0)
                {
                    entry.UsageCount = 0;
                }

                normalizedEntries[pair.Key] = entry;
            }
        }

        stats.Entries = normalizedEntries;
        return stats;
    }

    /// <summary>ロック取得済みの状態で .tmp 置換と 1 世代 .bak 更新を実行する。</summary>
    private void SaveCoreLocked()
    {
        // 現在のメモリ状態を正規化
        _stats = NormalizeStats(_stats);

        // 保存先ディレクトリを確保
        var directory = Path.GetDirectoryName(_statsFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // 一時ファイルへ UTF-8（BOMなし）で書き出し
        var tempFilePath = _statsFilePath + ".tmp";
        var json = JsonSerializer.Serialize(_stats, _jsonOptions);
        File.WriteAllText(tempFilePath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        // 既存ファイルがある場合は 1 世代 .bak を更新しつつ置換
        if (File.Exists(_statsFilePath))
        {
            File.Replace(
                sourceFileName: tempFilePath,
                destinationFileName: _statsFilePath,
                destinationBackupFileName: _backupFilePath,
                ignoreMetadataErrors: true);
        } else
        {
            File.Move(tempFilePath, _statsFilePath, overwrite: true);
        }
    }

    #endregion

    #region Dispose

    /// <summary>リソースを解放する。</summary>
    public void Dispose()
    {
        lock (_syncRoot)
        {
            // 二重解放防止
            _isDisposed = true;
        }
    }

    #endregion
}

#endregion