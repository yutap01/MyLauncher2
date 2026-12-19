using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// 指定されたキー（<see cref="DoubleTapTriggerOptions"/>）の連打（ダブルタップ）をグローバルに検知するフックサービスです。
/// </summary>
public sealed class DoubleTapKeyHookService : IDisposable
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
    /// UIスレッド通知用ディスパッチャ。
    /// </summary>
    private readonly Dispatcher _dispatcher;

    /// <summary>
    /// 連打検知時に実行するコールバック。
    /// </summary>
    private readonly Action _onTriggered;

    /// <summary>
    /// GC回収防止のために保持するフックコールバックデリゲート。
    /// </summary>
    private readonly LowLevelKeyboardProc _hookProc;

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
    /// 登録済みフックハンドル。
    /// </summary>
    private IntPtr _hookId = IntPtr.Zero;

    /// <summary>
    /// 直前にタップされたキーコード。
    /// </summary>
    private int _lastTapKey = UnsetKeyCode;

    /// <summary>
    /// 直前のタップ時刻（TickCount64）。
    /// </summary>
    private long _lastTapTimestamp;

    /// <summary>
    /// 破棄済みフラグ。
    /// </summary>
    private bool _disposed;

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
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _onTriggered = onTriggered ?? throw new ArgumentNullException(nameof(onTriggered));
        _hookProc = HookCallback;
        _normalizedTargetKey = NormalizeVirtualKey(_options.TargetVirtualKey);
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
    /// 実行中の連打検知オプションを差し替えます。
    /// </summary>
    /// <param name="options">新しい連打検知オプション。</param>
    public void UpdateOptions(DoubleTapTriggerOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _normalizedTargetKey = NormalizeVirtualKey(_options.TargetVirtualKey);
        ResetTapState();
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
        _pressedKeys.Clear();
        ResetTapState();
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
    /// フックメッセージ種別に応じて押下・解放状態を処理します。
    /// </summary>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    private void ProcessHookMessage(IntPtr wParam, IntPtr lParam)
    {
        var message = wParam.ToInt32();
        var hookStruct = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
        var normalizedKey = NormalizeVirtualKey((int)hookStruct.VkCode);

        if (message is WmKeyDown or WmSysKeyDown)
        {
            HandleKeyDown(normalizedKey);
        } else if (message is WmKeyUp or WmSysKeyUp)
        {
            _pressedKeys.Remove(normalizedKey);
        }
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
            InvokeOnUiThread();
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
    /// 連打判定の状態をリセットします。
    /// </summary>
    private void ResetTapState()
    {
        _lastTapKey = UnsetKeyCode;
        _lastTapTimestamp = 0;
    }

    /// <summary>
    /// 左右の修飾キーを共通の仮想キーコードへ正規化します。
    /// </summary>
    /// <param name="virtualKey">元の仮想キーコード。</param>
    /// <returns>正規化後の仮想キーコード。</returns>
    private static int NormalizeVirtualKey(int virtualKey)
    {
        return virtualKey switch
        {
            VkLShift or VkRShift => VkShift,
            VkLControl or VkRControl => VkControl,
            VkLMenu or VkRMenu => VkMenu,
            _ => virtualKey
        };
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