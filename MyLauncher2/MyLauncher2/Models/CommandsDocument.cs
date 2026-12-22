using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MyLauncher2.Models;

/// <summary>
/// <c>Commands.json</c> のルート構造を表すデータモデルです。
/// </summary>
public sealed class CommandsDocument
{
    #region 定数

    /// <summary>
    /// 現行のスキーマバージョン。
    /// </summary>
    public const int CurrentSchemaVersion = 1;

    #endregion

    #region プロパティ

    /// <summary>
    /// スキーマバージョンを取得または設定します。
    /// </summary>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>
    /// 最終更新日時を取得または設定します。
    /// </summary>
    [JsonPropertyName("updatedAt")]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// 大分類定義一覧を取得または設定します。
    /// </summary>
    [JsonPropertyName("majorCategories")]
    public List<CommandMajorCategory> MajorCategories { get; set; } = new();

    /// <summary>
    /// 小分類定義一覧を取得または設定します。
    /// </summary>
    [JsonPropertyName("minorCategories")]
    public List<CommandMinorCategory> MinorCategories { get; set; } = new();

    /// <summary>
    /// 登録済みコマンド一覧を取得または設定します。
    /// </summary>
    [JsonPropertyName("commands")]
    public List<LauncherCommand> Commands { get; set; } = new();

    #endregion
}