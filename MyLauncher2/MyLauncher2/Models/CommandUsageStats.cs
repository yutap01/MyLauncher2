// ファイルパス: Models/CommandUsageStats.cs（全文）
using System;
using System.Collections.Generic;

namespace MyLauncher2.Models;

#region コマンド使用統計モデル

/// <summary>コマンドごとの実行メタデータを保持するモデル。</summary>
public sealed class CommandUsageEntry
{
    // 累計実行回数と最終実行日時（ローカル時刻）
    /// <summary>累計実行回数。</summary>
    public long UsageCount { get; set; }

    /// <summary>最終実行日時（ローカル時刻）。</summary>
    public DateTimeOffset? LastUsedAt { get; set; }
}

/// <summary>UsageStats.json のルート使用統計モデル。</summary>
public sealed class CommandUsageStats
{
    // スキーマバージョンとコマンドID別集計辞書
    /// <summary>スキーマバージョン。</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>コマンドID（Guid文字列）をキーとした実行統計辞書。</summary>
    public Dictionary<string, CommandUsageEntry> Entries { get; set; } = new();

    #region 既定値生成

    /// <summary>既定の空の使用統計を生成する。</summary>
    public static CommandUsageStats CreateDefault()
    {
        // 初期状態は空辞書で生成
        return new CommandUsageStats
        {
            SchemaVersion = 1,
            Entries = new Dictionary<string, CommandUsageEntry>(StringComparer.OrdinalIgnoreCase)
        };
    }

    #endregion
}

#endregion