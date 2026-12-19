using MyLauncher2.Helpers;
using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// 指定されたキー（<see cref="DoubleTapTriggerOptions"/>）の連打（ダブルタップ）をグローバルに検知するフックサービスです。
/// </summary>
public sealed class DoubleTapKeyHookService : NativeHookBase
{
    #region 定数

    /// <summary>
    /// 未押下キーを表すセンチネル値。
    /// </summary>
    private const int UnsetKeyCode = -1;

    /// <summary>
    /// 連打間隔が不正・未指定の場合の既定最大間隔（ミリ秒）。
    /// </summary>
    private const int FallbackMaxIntervalMs = 350;

    #endregion

    #region フィールド

    /// <summary>
    /// 連打検知時に実行するコールバック。
    /// </summary>
    private readonly Action _onTriggered;

    /// <summary>
    /// キーリピート除外のために保持する押下中キー集合。
    /// </summary>
    private readonly HashSet<int> _pressedKeys = new();

    /// <summary>
    /// 現在の連打検知オプション。
    /// </summary>
    private DoubleTapTriggerOptions _options;

    /// <summary>
    /// 正規化済みの監視対象仮想キーコード。
    /// </summary>
    private int _normalizedTargetKey;

    /// <summary>
    /// 直前にタップされたキーコード。
    /// </summary>
    private int _lastTapKey = UnsetKeyCode;

    /// <summary>
    /// 直前のタップ時刻（TickCount64）。
    /// </summary>
    private long _lastTapTimestamp;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="DoubleTapKeyHookService"/> の新しいインスタンスを初期化します。
    /// </summary>
    /// <param name="dispatcher">UIスレッド通知用の <see cref="Dispatcher"/>。</param>
    /// <param name="options">外部から注入する連打検知オプション。</param>
    /// <param name="onTriggered">連打検知時に実行するコールバック。</param>
    public DoubleTapKeyHookService(
        Dispatcher dispatcher,
        DoubleTapTriggerOptions options,
        Action onTriggered)
        : base(WhKeyboardLl, dispatcher)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _onTriggered = onTriggered ?? throw new ArgumentNullException(nameof(onTriggered));
        _normalizedTargetKey = KeyboardHookHelper.NormalizeVirtualKey(_options.TargetVirtualKey);
    }

    #endregion

    #region メソッド

    /// <summary>
    /// 実行中の連打検知オプションを差し替えます。
    /// </summary>
    /// <param name="options">新しい連打検知オプション。</param>
    public void UpdateOptions(DoubleTapTriggerOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _normalizedTargetKey = KeyboardHookHelper.NormalizeVirtualKey(_options.TargetVirtualKey);
        ResetTapState();
    }

    /// <summary>
    /// フックイベント発生時の連打判定を行います。
    /// </summary>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    protected override void OnHookEvent(IntPtr wParam, IntPtr lParam)
    {
        var message = wParam.ToInt32();
        var hookStruct = KeyboardHookHelper.ReadHookStruct(lParam);
        var normalizedKey = KeyboardHookHelper.NormalizeVirtualKey((int)hookStruct.VkCode);

        if (message is WmKeyDown or WmSysKeyDown)
        {
            HandleKeyDown(normalizedKey);
        } else if (message is WmKeyUp or WmSysKeyUp)
        {
            _pressedKeys.Remove(normalizedKey);
        }
    }

    /// <summary>
    /// 解放時に押下中キーおよび連打状態をクリアします。
    /// </summary>
    protected override void OnDisposed()
    {
        _pressedKeys.Clear();
        ResetTapState();
    }

    /// <summary>
    /// キー押下時の連打判定を行います。
    /// </summary>
    /// <param name="normalizedKey">正規化済みの仮想キーコード。</param>
    private void HandleKeyDown(int normalizedKey)
    {
        if (!_pressedKeys.Add(normalizedKey))
        {
            return;
        }

        if (normalizedKey != _normalizedTargetKey)
        {
            ResetTapState();
            return;
        }

        if (IsDoubleTapMatched(normalizedKey))
        {
            ResetTapState();
            DispatchOnUiThread(_onTriggered);
            return;
        }

        RecordTap(normalizedKey);
    }

    /// <summary>
    /// 前回タップとの間隔が連打条件を満たすか判定します。
    /// </summary>
    /// <param name="normalizedKey">正規化済みの仮想キーコード。</param>
    /// <returns>連打成立の場合は <c>true</c>。</returns>
    private bool IsDoubleTapMatched(int normalizedKey)
    {
        if (_lastTapKey != normalizedKey)
        {
            return false;
        }

        var maxIntervalMs = ResolveMaxIntervalMs();
        var elapsed = Environment.TickCount64 - _lastTapTimestamp;
        return elapsed > 0 && elapsed <= maxIntervalMs;
    }

    /// <summary>
    /// 有効な最大連打間隔（ミリ秒）を解決します。
    /// </summary>
    /// <returns>最大間隔（ミリ秒）。</returns>
    private int ResolveMaxIntervalMs()
    {
        var interval = _options.MaxIntervalMs;
        return interval > 0 ? interval : FallbackMaxIntervalMs;
    }

    /// <summary>
    /// 今回のタップ情報を記録します。
    /// </summary>
    /// <param name="normalizedKey">正規化済みの仮想キーコード。</param>
    private void RecordTap(int normalizedKey)
    {
        _lastTapKey = normalizedKey;
        _lastTapTimestamp = Environment.TickCount64;
    }

    /// <summary>
    /// 連打判定の状態をリセットします。
    /// </summary>
    private void ResetTapState()
    {
        _lastTapKey = UnsetKeyCode;
        _lastTapTimestamp = 0;
    }

    #endregion
}