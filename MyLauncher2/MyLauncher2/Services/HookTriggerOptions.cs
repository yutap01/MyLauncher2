using System;
using System.Collections.Generic;

namespace MyLauncher2.Services;

/// <summary>
/// 左右修飾キー同時押しの検知設定を表します。
/// </summary>
/// <param name="Modifiers">対象とする修飾キー群（例: Control, Shift, Alt）。</param>
public sealed record ChordTriggerOptions(IReadOnlyCollection<int> Modifiers);

/// <summary>
/// キー連打（ダブルタップ）の検知設定を表します。
/// </summary>
/// <param name="TargetVirtualKey">監視対象の仮想キーコード。</param>
/// <param name="MaxIntervalMs">連打とみなす最大間隔（ミリ秒）。</param>
public sealed record DoubleTapTriggerOptions(int TargetVirtualKey, int MaxIntervalMs = 350);

/// <summary>
/// 単一キー押下の検知設定を表します。
/// </summary>
/// <param name="TargetVirtualKeys">監視対象の仮想キーコード群。</param>
/// <param name="FallbackScanCode">仮想キーコードが一致しない場合の補助スキャンコード。</param>
public sealed record SingleKeyTriggerOptions(
    IReadOnlyCollection<uint> TargetVirtualKeys,
    uint? FallbackScanCode = null);