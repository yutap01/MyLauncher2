// ファイルパス: Models/TriggerConfig.cs（全文）
using System;
using System.Collections.Generic;
using System.Linq;
using MyLauncher2.Services;

namespace MyLauncher2.Models;

#region トリガー設定モデル

/// <summary>呼び出しトリガーの設定を保持するモデル（Triggers.json ルート）。</summary>
public sealed class ActionTriggerConfig
{
    // スキーマバージョン管理
    /// <summary>スキーマバージョン。</summary>
    public int SchemaVersion { get; set; } = 1;

    // Hook クラス名準拠の個別トリガー設定
    /// <summary>デスクトップダブルクリック呼び出し設定（DesktopDoubleClickHook 対応）。</summary>
    public DesktopDoubleClickTriggerConfig DesktopDoubleClickHook { get; set; } = new();

    /// <summary>左右同時押しトリガー設定（ChordKeyHook 対応・複数キー指定可）。</summary>
    public ChordKeyTriggerConfig ChordKeyHook { get; set; } = new();

    /// <summary>連射トリガー設定（DoubleTapKeyHook 対応・2回連続固定・複数キー指定可）。</summary>
    public DoubleTapKeyTriggerConfig DoubleTapKeyHook { get; set; } = new();

    /// <summary>単独キートリガー設定（複数キー指定可）。</summary>
    public SingleKeyTriggerConfig SingleKeys { get; set; } = new();

    #region 既定値生成

    /// <summary>既定のトリガー設定を生成する。</summary>
    public static ActionTriggerConfig CreateDefault()
    {
        // 全トリガー有効・確定済みの初期キー群を設定
        return new ActionTriggerConfig
        {
            SchemaVersion = 1,
            DesktopDoubleClickHook = new DesktopDoubleClickTriggerConfig
            {
                Enabled = true,
                TimeoutMs = 400
            },
            ChordKeyHook = new ChordKeyTriggerConfig
            {
                Enabled = true,
                Keys = new List<string> { "Ctrl", "Shift" }
            },
            DoubleTapKeyHook = new DoubleTapKeyTriggerConfig
            {
                Enabled = true,
                Keys = new List<string> { "Ctrl" }
            },
            SingleKeys = new SingleKeyTriggerConfig
            {
                Enabled = true,
                Keys = new List<string> { "ZenkakuHankaku" }
            }
        };
    }

    #endregion
}

/// <summary>DesktopDoubleClickHook 用の設定。</summary>
public sealed class DesktopDoubleClickTriggerConfig
{
    // 有効化と判定間隔
    /// <summary>有効フラグ。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>ダブルクリック判定の許容間隔（ミリ秒）。</summary>
    public int TimeoutMs { get; set; } = 400;
}

/// <summary>ChordKeyHook 用の設定（左右同時押し・複数指定可）。</summary>
public sealed class ChordKeyTriggerConfig
{
    // 有効化と対象キー一覧
    /// <summary>有効フラグ。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>対象キー名のコレクション。</summary>
    public List<string> Keys { get; set; } = new() { "Ctrl", "Shift" };
}

/// <summary>DoubleTapKeyHook 用の設定（2回連続固定・内部間隔委譲・複数指定可）。</summary>
public sealed class DoubleTapKeyTriggerConfig
{
    // 有効化と対象キー一覧
    /// <summary>有効フラグ。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>対象キー名のコレクション。</summary>
    public List<string> Keys { get; set; } = new() { "Ctrl" };
}

/// <summary>単独キートリガー用の設定（複数指定可）。</summary>
public sealed class SingleKeyTriggerConfig
{
    // 有効化と対象キー一覧
    /// <summary>有効フラグ。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>対象キー名のコレクション。</summary>
    public List<string> Keys { get; set; } = new() { "ZenkakuHankaku" };
}

#endregion

#region Hook オプション変換拡張

/// <summary>ActionTriggerConfig から MyLauncher2.Services の Hook オプションへ変換する拡張メソッド群。</summary>
public static class ActionTriggerConfigExtensions
{
    // Win32 仮想キーコード定数（必要に応じて既存ヘルパーへ置換）
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkKanji = 0x19;
    private const int VkOemAuto = 0xF3;
    private const int VkOemEnlw = 0xF4;

    /// <summary>ChordKeyHook 用のオプションへ変換する。</summary>
    public static ChordTriggerOptions ToChordTriggerOptions(this ActionTriggerConfig config)
    {
        // 無効時または未指定時は空コレクションで初期化
        if (config?.ChordKeyHook is not { Enabled: true } || config.ChordKeyHook.Keys is null)
        {
            return new ChordTriggerOptions(Array.Empty<int>());
        }

        // キー名を仮想キーコード（int）へ変換して重複除去
        var modifiers = config.ChordKeyHook.Keys
            .Select(TryParseVirtualKey)
            .Where(vk => vk.HasValue)
            .Select(vk => vk!.Value)
            .Distinct()
            .ToArray();

        return new ChordTriggerOptions(modifiers);
    }

    /// <summary>DoubleTapKeyHook 用のオプションへ変換する。</summary>
    /// <param name="config">トリガー設定。</param>
    /// <param name="timeoutMs">ダブルクリック／連射判定の許容間隔（ミリ秒）。</param>
    public static DoubleTapTriggerOptions ToDoubleTapTriggerOptions(this ActionTriggerConfig config, int timeoutMs = 400)
    {
        // 無効時または未指定時は 0 で無効化相当のオプションを返す
        if (config?.DoubleTapKeyHook is not { Enabled: true } || config.DoubleTapKeyHook.Keys is null)
        {
            return new DoubleTapTriggerOptions(0, timeoutMs);
        }

        // 先頭の有効キーをターゲット仮想キーとして解決
        var targetVk = config.DoubleTapKeyHook.Keys
            .Select(TryParseVirtualKey)
            .FirstOrDefault(vk => vk.HasValue)
            ?? VkControl;

        return new DoubleTapTriggerOptions(targetVk, timeoutMs);
    }

    /// <summary>SingleKeyHook 用のオプションへ変換する。</summary>
    /// <param name="config">トリガー設定。</param>
    /// <param name="suppressVirtualKey">抑止対象の仮想キーコード（任意）。</param>
    public static SingleKeyTriggerOptions ToSingleKeyTriggerOptions(this ActionTriggerConfig config, uint? suppressVirtualKey = null)
    {
        // 無効時または未指定時は空コレクションで初期化
        if (config?.SingleKeys is not { Enabled: true } || config.SingleKeys.Keys is null)
        {
            return new SingleKeyTriggerOptions(Array.Empty<uint>(), suppressVirtualKey);
        }

        // キー名を仮想キーコード（uint）へ変換して重複除去
        var targetKeys = config.SingleKeys.Keys
            .Select(TryParseVirtualKey)
            .Where(vk => vk.HasValue)
            .Select(vk => (uint)vk!.Value)
            .Distinct()
            .ToArray();

        return new SingleKeyTriggerOptions(targetKeys, suppressVirtualKey);
    }

    /// <summary>キー名表記を Win32 仮想キーコードへ変換する。</summary>
    private static int? TryParseVirtualKey(string? keyName)
    {
        // 空白や null は未解決として扱う
        if (string.IsNullOrWhiteSpace(keyName))
        {
            return null;
        }

        return keyName.Trim().ToUpperInvariant() switch
        {
            "CTRL" or "CONTROL" or "VK_CONTROL" => VkControl,
            "SHIFT" or "VK_SHIFT" => VkShift,
            "ALT" or "MENU" or "VK_MENU" => VkMenu,
            "ZENKAKUHANKAKU" or "KANJI" or "VK_KANJI" => VkKanji,
            "OEM_AUTO" => VkOemAuto,
            "OEM_ENLW" => VkOemEnlw,
            _ => null
        };
    }
}

#endregion