using System.Collections.Generic;
using System.Text.Json.Serialization;
using MyLauncher2.Services;

namespace MyLauncher2.Models;

/// <summary>
/// グローバル起動トリガー設定を表すデータモデルです。
/// </summary>
public sealed class ActionTriggerConfig
{
    #region 定数

    /// <summary>
    /// 連打検知の既定最大間隔（ミリ秒）。
    /// </summary>
    public const int DefaultDoubleTapMaxIntervalMs = 350;

    /// <summary>
    /// 仮想キーコード: Shift。
    /// </summary>
    private const int VkShift = 0x10;

    /// <summary>
    /// 仮想キーコード: Control。
    /// </summary>
    private const int VkControl = 0x11;

    /// <summary>
    /// 仮想キーコード: OEM_AUTO（全角/半角キー系）。
    /// </summary>
    private const uint VkOemAuto = 0xF3;

    /// <summary>
    /// 仮想キーコード: OEM_ENLW（全角/半角キー系）。
    /// </summary>
    private const uint VkOemEnlw = 0xF4;

    /// <summary>
    /// スキャンコード: 全角/半角キー。
    /// </summary>
    private const uint ScanCodeHankakuZenkaku = 0x29;

    #endregion

    #region プロパティ

    /// <summary>
    /// 左右同時押しの対象修飾キーコード群を取得または設定します。
    /// </summary>
    [JsonPropertyName("chordModifiers")]
    public List<int> ChordModifiers { get; set; } = new() { VkShift, VkControl };

    /// <summary>
    /// キー連打の対象仮想キーコードを取得または設定します。
    /// </summary>
    [JsonPropertyName("doubleTapVirtualKey")]
    public int DoubleTapVirtualKey { get; set; } = VkControl;

    /// <summary>
    /// キー連打とみなす最大間隔（ミリ秒）を取得または設定します。
    /// </summary>
    [JsonPropertyName("doubleTapMaxIntervalMs")]
    public int DoubleTapMaxIntervalMs { get; set; } = DefaultDoubleTapMaxIntervalMs;

    /// <summary>
    /// 単一キー検知の対象仮想キーコード群を取得または設定します。
    /// </summary>
    [JsonPropertyName("singleKeyVirtualKeys")]
    public List<uint> SingleKeyVirtualKeys { get; set; } = new() { VkOemAuto, VkOemEnlw };

    /// <summary>
    /// 単一キー検知時の補助スキャンコードを取得または設定します。
    /// </summary>
    [JsonPropertyName("singleKeyFallbackScanCode")]
    public uint? SingleKeyFallbackScanCode { get; set; } = ScanCodeHankakuZenkaku;

    #endregion

    #region メソッド

    /// <summary>
    /// 左右同時押しフック向けのオプションへ変換します。
    /// </summary>
    /// <returns>変換された <see cref="ChordTriggerOptions"/>。</returns>
    public ChordTriggerOptions ToChordTriggerOptions()
    {
        var modifiers = ChordModifiers.Count > 0
            ? ChordModifiers
            : new List<int> { VkShift, VkControl };

        return new ChordTriggerOptions(modifiers);
    }

    /// <summary>
    /// キー連打フック向けのオプションへ変換します。
    /// </summary>
    /// <returns>変換された <see cref="DoubleTapTriggerOptions"/>。</returns>
    public DoubleTapTriggerOptions ToDoubleTapTriggerOptions()
    {
        var interval = DoubleTapMaxIntervalMs > 0
            ? DoubleTapMaxIntervalMs
            : DefaultDoubleTapMaxIntervalMs;

        return new DoubleTapTriggerOptions(DoubleTapVirtualKey, interval);
    }

    /// <summary>
    /// 単一キーフック向けのオプションへ変換します。
    /// </summary>
    /// <returns>変換された <see cref="SingleKeyTriggerOptions"/>。</returns>
    public SingleKeyTriggerOptions ToSingleKeyTriggerOptions()
    {
        var keys = SingleKeyVirtualKeys.Count > 0
            ? SingleKeyVirtualKeys
            : new List<uint> { VkOemAuto, VkOemEnlw };

        return new SingleKeyTriggerOptions(keys, SingleKeyFallbackScanCode);
    }

    #endregion
}