using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace MyLauncher2.Models;

/// <summary>
/// ランチャーに登録される単一コマンドと複合実行ステップを表します。
/// </summary>
public sealed class LauncherCommand
{
    #region プロパティ

    /// <summary>
    /// コマンドを一意に識別する ID を取得または設定します。
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// コマンド一覧に表示するタイトルを取得または設定します。
    /// </summary>
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// コマンドの実行種別を取得または設定します。
    /// </summary>
    [JsonPropertyName("kind")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public LauncherCommandKind Kind { get; set; } = LauncherCommandKind.Application;

    /// <summary>
    /// 実行対象パス、URL、またはクリップボード文字列を取得または設定します。
    /// </summary>
    [JsonPropertyName("target")]
    public string Target { get; set; } = string.Empty;

    /// <summary>
    /// 起動時引数（該当種別のみ）を取得または設定します。
    /// </summary>
    [JsonPropertyName("arguments")]
    public string Arguments { get; set; } = string.Empty;

    /// <summary>
    /// 登録時に抽出したアイコン画像の相対または絶対パスを取得または設定します。
    /// </summary>
    [JsonPropertyName("iconPath")]
    public string? IconPath { get; set; }

    /// <summary>
    /// 動的に割り当てられる文字ショートカットのヒントを取得または設定します。
    /// </summary>
    [JsonPropertyName("shortcutHint")]
    public string? ShortcutHint { get; set; }

    /// <summary>
    /// 大分類 ID を取得または設定します。
    /// </summary>
    [JsonPropertyName("majorCategoryId")]
    public string? MajorCategoryId { get; set; }

    /// <summary>
    /// 大分類名を取得または設定します。
    /// </summary>
    [JsonPropertyName("majorCategoryName")]
    public string? MajorCategoryName { get; set; }

    /// <summary>
    /// 小分類 ID 一覧を取得または設定します。
    /// </summary>
    [JsonPropertyName("minorCategoryIds")]
    public List<string> MinorCategoryIds { get; set; } = new();

    /// <summary>
    /// 小分類名一覧を取得または設定します。
    /// </summary>
    [JsonPropertyName("minorCategoryNames")]
    public List<string> MinorCategoryNames { get; set; } = new();

    /// <summary>
    /// 小分類名の表示用文字列を取得します。
    /// </summary>
    [JsonIgnore]
    public string MinorCategoryDisplay => string.Join(", ", MinorCategoryNames.Where(name => !string.IsNullOrWhiteSpace(name)));

    /// <summary>
    /// 実行回数（ソート・並び替え用）を取得または設定します。
    /// </summary>
    [JsonPropertyName("usageCount")]
    public int UsageCount { get; set; }

    /// <summary>
    /// 最終実行日時を取得または設定します。
    /// </summary>
    [JsonPropertyName("lastUsedAt")]
    public DateTimeOffset? LastUsedAt { get; set; }

    /// <summary>
    /// 旧データ互換のために保持する付随サブコマンド一覧を取得または設定します。
    /// 実行時は <see cref="LauncherCommandKind"/> ごとの固定サブコマンド定義が優先されます。
    /// </summary>
    [JsonPropertyName("subCommands")]
    public List<LauncherSubCommand> SubCommands { get; set; } = new();

    /// <summary>
    /// <see cref="LauncherCommandKind.Composite"/> 時に順次実行するステップ一覧を取得または設定します。
    /// </summary>
    [JsonPropertyName("steps")]
    public List<LauncherCommandStep> Steps { get; set; } = new();

    #endregion
}

/// <summary>
/// 旧データ互換として保持する付随サブコマンド定義を表します。
/// </summary>
public sealed class LauncherSubCommand
{
    #region プロパティ

    /// <summary>
    /// サブコマンドを一意に識別する ID を取得または設定します。
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// サブコマンドの表示名を取得または設定します。
    /// </summary>
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// サブコマンドの実行種別を取得または設定します。
    /// </summary>
    [JsonPropertyName("kind")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public LauncherCommandKind Kind { get; set; } = LauncherCommandKind.Clipboard;

    /// <summary>
    /// 実行対象またはコピー内容を取得または設定します。
    /// </summary>
    [JsonPropertyName("target")]
    public string Target { get; set; } = string.Empty;

    /// <summary>
    /// 起動時引数（該当種別のみ）を取得または設定します。
    /// </summary>
    [JsonPropertyName("arguments")]
    public string Arguments { get; set; } = string.Empty;

    #endregion
}

/// <summary>
/// <see cref="LauncherCommandKind.Composite"/> で順次実行される単一ステップを表します。
/// </summary>
public sealed class LauncherCommandStep
{
    #region プロパティ

    /// <summary>
    /// ステップを一意に識別する ID を取得または設定します。
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// ステップの実行種別を取得または設定します。
    /// </summary>
    [JsonPropertyName("kind")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public LauncherCommandKind Kind { get; set; } = LauncherCommandKind.Application;

    /// <summary>
    /// 実行対象パス、URL、またはクリップボード文字列を取得または設定します。
    /// </summary>
    [JsonPropertyName("target")]
    public string Target { get; set; } = string.Empty;

    /// <summary>
    /// 起動時引数（該当種別のみ）を取得または設定します。
    /// </summary>
    [JsonPropertyName("arguments")]
    public string Arguments { get; set; } = string.Empty;

    #endregion
}