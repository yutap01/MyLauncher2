using MyLauncher2.Helpers;
using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// 外部指定の <see cref="SingleKeyTriggerOptions"/> に基づいて単一キー押下をグローバルに検知するフックサービスです。
/// </summary>
public sealed class SingleKeyHookService : NativeHookBase
{
    #region 定数

    /// <summary>
    /// 仮想キーコード未指定時の識別フォールバック値。
    /// </summary>
    private const uint ZeroKeyCode = 0;

    #endregion

    #region フィールド

    /// <summary>
    /// キー検知時に実行するコールバック。
    /// </summary>
    private readonly Action _onTriggered;

    /// <summary>
    /// キーリピート除外のために保持する押下中キー集合。
    /// </summary>
    private readonly HashSet<uint> _pressedKeys = new();

    /// <summary>
    /// 現在の単一キー検知オプション。
    /// </summary>
    private SingleKeyTriggerOptions _options;

    /// <summary>
    /// 監視対象の仮想キーコード集合。
    /// </summary>
    private HashSet<uint> _targetVirtualKeys;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="SingleKeyHookService"/> の新しいインスタンスを初期化します。
    /// </summary>
    /// <param name="dispatcher">UIスレッド通知用の <see cref="Dispatcher"/>。</param>
    /// <param name="options">外部から注入する単一キー検知オプション。</param>
    /// <param name="onTriggered">キー検知時に実行するコールバック。</param>
    public SingleKeyHookService(
        Dispatcher dispatcher,
        SingleKeyTriggerOptions options,
        Action onTriggered)
        : base(WhKeyboardLl, dispatcher)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _onTriggered = onTriggered ?? throw new ArgumentNullException(nameof(onTriggered));
        _targetVirtualKeys = new HashSet<uint>(_options.TargetVirtualKeys);
    }

    #endregion

    #region メソッド

    /// <summary>
    /// 実行中の単一キー検知オプションを差し替えます。
    /// </summary>
    /// <param name="options">新しい単一キー検知オプション。</param>
    public void UpdateOptions(SingleKeyTriggerOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _targetVirtualKeys = new HashSet<uint>(_options.TargetVirtualKeys);
        _pressedKeys.Clear();
    }

    /// <summary>
    /// フックイベント発生時の単一キー判定を行います。
    /// </summary>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    protected override void OnHookEvent(IntPtr wParam, IntPtr lParam)
    {
        var message = wParam.ToInt32();
        var hookStruct = KeyboardHookHelper.ReadHookStruct(lParam);

        if (!IsTargetKey(hookStruct))
        {
            return;
        }

        var keyToken = ResolveKeyToken(hookStruct);
        if (message is WmKeyDown or WmSysKeyDown)
        {
            HandleKeyDown(keyToken);
        } else if (message is WmKeyUp or WmSysKeyUp)
        {
            _pressedKeys.Remove(keyToken);
        }
    }

    /// <summary>
    /// 解放時に押下中キー状態をクリアします。
    /// </summary>
    protected override void OnDisposed()
    {
        _pressedKeys.Clear();
    }

    /// <summary>
    /// 入力されたキーが監視対象かどうかを判定します。
    /// </summary>
    /// <param name="hookStruct">フック構造体。</param>
    /// <returns>監視対象の場合は <c>true</c>。</returns>
    private bool IsTargetKey(in KeyboardHookHelper.KbdLlHookStruct hookStruct)
    {
        if (_targetVirtualKeys.Contains(hookStruct.VkCode))
        {
            return true;
        }

        var fallbackScanCode = _options.FallbackScanCode;
        return fallbackScanCode.HasValue && hookStruct.ScanCode == fallbackScanCode.Value;
    }

    /// <summary>
    /// 押下管理用のキー識別トークンを解決します。
    /// </summary>
    /// <param name="hookStruct">フック構造体。</param>
    /// <returns>キー識別トークン。</returns>
    private static uint ResolveKeyToken(in KeyboardHookHelper.KbdLlHookStruct hookStruct)
    {
        return hookStruct.VkCode != ZeroKeyCode ? hookStruct.VkCode : hookStruct.ScanCode;
    }

    /// <summary>
    /// キー押下時の処理を行います（キーリピート除外）。
    /// </summary>
    /// <param name="keyToken">押下を識別するキー値。</param>
    private void HandleKeyDown(uint keyToken)
    {
        if (!_pressedKeys.Add(keyToken))
        {
            return;
        }

        DispatchOnUiThread(_onTriggered);
    }

    #endregion
}