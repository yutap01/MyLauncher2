using MyLauncher2.Helpers;
using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// 指定された修飾キー（<see cref="ChordTriggerOptions"/>）の左右同時押しをグローバルに検知するフックサービスです。
/// </summary>
public sealed class ChordKeyHookService : NativeHookBase
{
    #region フィールド

    /// <summary>
    /// 同時押し検知時に実行するコールバック。
    /// </summary>
    private readonly Action _onTriggered;

    /// <summary>
    /// 現在押下中の左修飾キー集合。
    /// </summary>
    private readonly HashSet<int> _leftDown = new();

    /// <summary>
    /// 現在押下中の右修飾キー集合。
    /// </summary>
    private readonly HashSet<int> _rightDown = new();

    /// <summary>
    /// すでに発火済みの同時押し修飾キー集合。
    /// </summary>
    private readonly HashSet<int> _triggeredChords = new();

    /// <summary>
    /// 現在の同時押し検知オプション。
    /// </summary>
    private ChordTriggerOptions _options;

    /// <summary>
    /// 正規化済みの監視対象修飾キー集合。
    /// </summary>
    private HashSet<int> _targetModifiers;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="ChordKeyHookService"/> の新しいインスタンスを初期化します。
    /// </summary>
    /// <param name="dispatcher">UIスレッド通知用の <see cref="Dispatcher"/>。</param>
    /// <param name="options">外部から注入する左右同時押し検知オプション。</param>
    /// <param name="onTriggered">同時押し検知時に実行するコールバック。</param>
    public ChordKeyHookService(
        Dispatcher dispatcher,
        ChordTriggerOptions options,
        Action onTriggered)
        : base(WhKeyboardLl, dispatcher)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _onTriggered = onTriggered ?? throw new ArgumentNullException(nameof(onTriggered));
        _targetModifiers = KeyboardHookHelper.NormalizeModifiers(_options.Modifiers);
    }

    #endregion

    #region メソッド

    /// <summary>
    /// 実行中の左右同時押し検知オプションを差し替えます。
    /// </summary>
    /// <param name="options">新しい同時押し検知オプション。</param>
    public void UpdateOptions(ChordTriggerOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _targetModifiers = KeyboardHookHelper.NormalizeModifiers(_options.Modifiers);
        ResetChordState();
    }

    /// <summary>
    /// フックイベント発生時の左右同時押し判定を行います。
    /// </summary>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    protected override void OnHookEvent(IntPtr wParam, IntPtr lParam)
    {
        var message = wParam.ToInt32();
        var hookStruct = KeyboardHookHelper.ReadHookStruct(lParam);
        var vkCode = (int)hookStruct.VkCode;

        if (message is WmKeyDown or WmSysKeyDown)
        {
            HandleKeyDown(vkCode);
        } else if (message is WmKeyUp or WmSysKeyUp)
        {
            HandleKeyUp(vkCode);
        }
    }

    /// <summary>
    /// 解放時に左右押下および発火済み状態をクリアします。
    /// </summary>
    protected override void OnDisposed()
    {
        ResetChordState();
    }

    /// <summary>
    /// キー押下時の左右同時押し判定を行います。
    /// </summary>
    /// <param name="vkCode">押下された仮想キーコード。</param>
    private void HandleKeyDown(int vkCode)
    {
        var (isLeft, modifierKey) = KeyboardHookHelper.ClassifySideModifier(vkCode);
        if (modifierKey == KeyboardHookHelper.InvalidModifierKey || !_targetModifiers.Contains(modifierKey))
        {
            return;
        }

        RecordKeyDown(isLeft, modifierKey);
        TryTriggerChord(modifierKey);
    }

    /// <summary>
    /// 左右どちらかの修飾キー押下を記録します。
    /// </summary>
    /// <param name="isLeft">左キーの場合は <c>true</c>。</param>
    /// <param name="modifierKey">共通修飾キーコード。</param>
    private void RecordKeyDown(bool isLeft, int modifierKey)
    {
        if (isLeft)
        {
            _leftDown.Add(modifierKey);
        } else
        {
            _rightDown.Add(modifierKey);
        }
    }

    /// <summary>
    /// 左右同時押し成立時にUIスレッドへ通知します。
    /// </summary>
    /// <param name="modifierKey">共通修飾キーコード。</param>
    private void TryTriggerChord(int modifierKey)
    {
        var isBothDown = _leftDown.Contains(modifierKey) && _rightDown.Contains(modifierKey);
        if (isBothDown && _triggeredChords.Add(modifierKey))
        {
            DispatchOnUiThread(_onTriggered);
        }
    }

    /// <summary>
    /// キー解放時の押下状態を更新します。
    /// </summary>
    /// <param name="vkCode">解放された仮想キーコード。</param>
    private void HandleKeyUp(int vkCode)
    {
        var (isLeft, modifierKey) = KeyboardHookHelper.ClassifySideModifier(vkCode);
        if (modifierKey == KeyboardHookHelper.InvalidModifierKey)
        {
            return;
        }

        if (isLeft)
        {
            _leftDown.Remove(modifierKey);
        } else
        {
            _rightDown.Remove(modifierKey);
        }

        if (!_leftDown.Contains(modifierKey) || !_rightDown.Contains(modifierKey))
        {
            _triggeredChords.Remove(modifierKey);
        }
    }

    /// <summary>
    /// 左右押下および発火済みの同時押し状態を初期化します。
    /// </summary>
    private void ResetChordState()
    {
        _leftDown.Clear();
        _rightDown.Clear();
        _triggeredChords.Clear();
    }

    #endregion
}