using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// 指定された修飾キー（<see cref="ChordTriggerOptions"/>）の左右同時押しをグローバルに検知するフックサービスです。
/// </summary>
public sealed class ChordKeyHookService : IDisposable
{
    #region 定数

    /// <summary>
    /// グローバル低レベルキーボードフック識別子。
    /// </summary>
    private const int WhKeyboardLl = 13;

    /// <summary>
    /// 通常キー押下メッセージ。
    /// </summary>
    private const int WmKeyDown = 0x0100;

    /// <summary>
    /// 通常キー解放メッセージ。
    /// </summary>
    private const int WmKeyUp = 0x0101;

    /// <summary>
    /// システムキー押下メッセージ。
    /// </summary>
    private const int WmSysKeyDown = 0x0104;

    /// <summary>
    /// システムキー解放メッセージ。
    /// </summary>
    private const int WmSysKeyUp = 0x0105;

    /// <summary>
    /// 仮想キーコード: Shift。
    /// </summary>
    private const int VkShift = 0x10;

    /// <summary>
    /// 仮想キーコード: Control。
    /// </summary>
    private const int VkControl = 0x11;

    /// <summary>
    /// 仮想キーコード: Alt（Menu）。
    /// </summary>
    private const int VkMenu = 0x12;

    /// <summary>
    /// 仮想キーコード: 左 Shift。
    /// </summary>
    private const int VkLShift = 0xA0;

    /// <summary>
    /// 仮想キーコード: 右 Shift。
    /// </summary>
    private const int VkRShift = 0xA1;

    /// <summary>
    /// 仮想キーコード: 左 Control。
    /// </summary>
    private const int VkLControl = 0xA2;

    /// <summary>
    /// 仮想キーコード: 右 Control。
    /// </summary>
    private const int VkRControl = 0xA3;

    /// <summary>
    /// 仮想キーコード: 左 Alt。
    /// </summary>
    private const int VkLMenu = 0xA4;

    /// <summary>
    /// 仮想キーコード: 右 Alt。
    /// </summary>
    private const int VkRMenu = 0xA5;

    /// <summary>
    /// 対象外修飾キーを表すセンチネル値。
    /// </summary>
    private const int InvalidModifierKey = 0;

    #endregion

    #region フィールド

    /// <summary>
    /// UIスレッド通知用ディスパッチャ。
    /// </summary>
    private readonly Dispatcher _dispatcher;

    /// <summary>
    /// 同時押し検知時に実行するコールバック。
    /// </summary>
    private readonly Action _onTriggered;

    /// <summary>
    /// GC回収防止のために保持するフックコールバックデリゲート。
    /// </summary>
    private readonly LowLevelKeyboardProc _hookProc;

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

    /// <summary>
    /// 登録済みフックハンドル。
    /// </summary>
    private IntPtr _hookId = IntPtr.Zero;

    /// <summary>
    /// 破棄済みフラグ。
    /// </summary>
    private bool _disposed;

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
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _onTriggered = onTriggered ?? throw new ArgumentNullException(nameof(onTriggered));
        _hookProc = HookCallback;
        _targetModifiers = NormalizeModifiers(_options.Modifiers);
    }

    #endregion

    #region メソッド

    /// <summary>
    /// キーボードフックの監視を開始します。
    /// </summary>
    public void Start()
    {
        if (_disposed || _hookId != IntPtr.Zero)
        {
            return;
        }

        var moduleHandle = AcquireCurrentModuleHandle();
        _hookId = SetWindowsHookEx(WhKeyboardLl, _hookProc, moduleHandle, 0);
    }

    /// <summary>
    /// 実行中の左右同時押し検知オプションを差し替えます。
    /// </summary>
    /// <param name="options">新しい同時押し検知オプション。</param>
    public void UpdateOptions(ChordTriggerOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _targetModifiers = NormalizeModifiers(_options.Modifiers);
        ResetChordState();
    }

    /// <summary>
    /// フックを解除し、リソースを解放します。
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        UnhookIfNeeded();
        ResetChordState();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// 自プロセスのモジュールハンドルを取得します。
    /// </summary>
    /// <returns>モジュールハンドル。</returns>
    private static IntPtr AcquireCurrentModuleHandle()
    {
        using var currentProcess = Process.GetCurrentProcess();
        using var currentModule = currentProcess.MainModule;
        return GetModuleHandle(currentModule?.ModuleName);
    }

    /// <summary>
    /// フックハンドルが有効な場合のみ解除します。
    /// </summary>
    private void UnhookIfNeeded()
    {
        if (_hookId == IntPtr.Zero)
        {
            return;
        }

        UnhookWindowsHookEx(_hookId);
        _hookId = IntPtr.Zero;
    }

    /// <summary>
    /// 低レベルキーボードフックのコールバック処理です。
    /// </summary>
    /// <param name="nCode">フックコード。</param>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    /// <returns>次のフックプロシージャの戻り値。</returns>
    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                ProcessHookMessage(wParam, lParam);
            } catch
            {
                // フック内の例外はOS波及・フック解除を防ぐため握りつぶす
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    /// <summary>
    /// フックメッセージ種別に応じて押下・解放状態を更新します。
    /// </summary>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    private void ProcessHookMessage(IntPtr wParam, IntPtr lParam)
    {
        var message = wParam.ToInt32();
        var hookStruct = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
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
    /// キー押下時の左右同時押し判定を行います。
    /// </summary>
    /// <param name="vkCode">押下された仮想キーコード。</param>
    private void HandleKeyDown(int vkCode)
    {
        var (isLeft, modifierKey) = ClassifySideModifier(vkCode);
        if (modifierKey == InvalidModifierKey || !_targetModifiers.Contains(modifierKey))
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
            InvokeOnUiThread();
        }
    }

    /// <summary>
    /// キー解放時の押下状態を更新します。
    /// </summary>
    /// <param name="vkCode">解放された仮想キーコード。</param>
    private void HandleKeyUp(int vkCode)
    {
        var (isLeft, modifierKey) = ClassifySideModifier(vkCode);
        if (modifierKey == InvalidModifierKey)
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
    /// UIスレッドでランチャー起動コールバックを非同期実行します。
    /// </summary>
    private void InvokeOnUiThread()
    {
        _dispatcher.BeginInvoke(() =>
        {
            try
            {
                _onTriggered();
            } catch
            {
                // UI側例外による常駐アプリ停止を防止
            }
        });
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

    /// <summary>
    /// 左右の修飾キーを共通修飾キーへ分類します。
    /// </summary>
    /// <param name="vkCode">仮想キーコード。</param>
    /// <returns>左キーかどうかのフラグと共通修飾キーコード（対象外は <c>0</c>）。</returns>
    private static (bool IsLeft, int ModifierKey) ClassifySideModifier(int vkCode)
    {
        return vkCode switch
        {
            VkLShift => (true, VkShift),
            VkRShift => (false, VkShift),
            VkLControl => (true, VkControl),
            VkRControl => (false, VkControl),
            VkLMenu => (true, VkMenu),
            VkRMenu => (false, VkMenu),
            _ => (false, InvalidModifierKey)
        };
    }

    /// <summary>
    /// 外部指定の修飾キー群を共通修飾キーの集合へ正規化します。
    /// </summary>
    /// <param name="modifiers">修飾キーコード群。</param>
    /// <returns>正規化済みの修飾キー集合。</returns>
    private static HashSet<int> NormalizeModifiers(IReadOnlyCollection<int> modifiers)
    {
        var result = new HashSet<int>();
        foreach (var modifier in modifiers)
        {
            var normalized = modifier switch
            {
                VkLShift or VkRShift or VkShift => VkShift,
                VkLControl or VkRControl or VkControl => VkControl,
                VkLMenu or VkRMenu or VkMenu => VkMenu,
                _ => InvalidModifierKey
            };

            if (normalized != InvalidModifierKey)
            {
                result.Add(normalized);
            }
        }

        return result;
    }

    #endregion

    #region 内部クラス

    /// <summary>
    /// 低レベルキーボードフックのコールバックデリゲートです。
    /// </summary>
    /// <param name="nCode">フックコード。</param>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    /// <returns>次のフックプロシージャの戻り値。</returns>
    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// Win32 <c>KBDLLHOOKSTRUCT</c> に対応する構造体です。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        /// <summary>仮想キーコード。</summary>
        public uint VkCode;

        /// <summary>スキャンコード。</summary>
        public uint ScanCode;

        /// <summary>拡張キーフラグ等。</summary>
        public uint Flags;

        /// <summary>タイムスタンプ。</summary>
        public uint Time;

        /// <summary>追加情報。</summary>
        public UIntPtr DwExtraInfo;
    }

    /// <summary>
    /// Win32 フック API 群を保持する内部クラスです。
    /// </summary>
    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    /// <summary>
    /// Win32 フックを解除します。
    /// </summary>
    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    /// <summary>
    /// 次のフックプロシージャへ処理を委譲します。
    /// </summary>
    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// 指定モジュールのハンドルを取得します。
    /// </summary>
    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    #endregion
}