using System.Text.Json.Serialization;

namespace MyLauncher2.Models;

/// <summary>
/// ランチャー一覧の表示列設定を保持します。
/// </summary>
public sealed class LauncherViewSettings
{
    /// <summary>
    /// スキーマバージョンを取得または設定します。
    /// </summary>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    /// <summary>
    /// コマンド種別列の表示有無を取得または設定します。
    /// </summary>
    [JsonPropertyName("showCommandTypeColumn")]
    public bool ShowCommandTypeColumn { get; set; } = true;

    /// <summary>
    /// 実行回数列の表示有無を取得または設定します。
    /// </summary>
    [JsonPropertyName("showUsageCountColumn")]
    public bool ShowUsageCountColumn { get; set; } = true;

    /// <summary>
    /// 最終実行日時列の表示有無を取得または設定します。
    /// </summary>
    [JsonPropertyName("showLastUsedAtColumn")]
    public bool ShowLastUsedAtColumn { get; set; } = true;

    /// <summary>
    /// 既定設定を作成します。
    /// </summary>
    public static LauncherViewSettings CreateDefault()
    {
        return new LauncherViewSettings();
    }
}
