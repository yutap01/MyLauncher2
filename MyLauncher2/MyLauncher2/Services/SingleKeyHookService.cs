using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// 外部指定の <see cref="SingleKeyTriggerOptions"/> に基づいて単一キー押下をグローバルに検知するフックサービスです。
/// </summary>
public sealed class SingleKeyHookService : IDisposable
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
    /// 仮想キーコード未指定時の識別フォールバック値。
    /// </summary>
    private const uint ZeroKeyCode = 0;

    #endregion

    #region フィールド

    /// <summary>
    /// UIスレッド通知用ディスパッチャ。
    /// </summary>
    private readonly Dispatcher _dispatcher;

    /// <summary>
    /// キー検知時に実行するコールバック。
    /// </summary>
    private readonly Action _onTriggered;

    /// <summary>
    /// GC回収防止のために保持するフックコールバックデリゲート。
    /// </summary>
    private readonly LowLevelKeyboardProc _hookProc;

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
    /// <see cref="SingleKeyHookService"/> の新しいインスタンスを初期化します。
    /// </summary>
    /// <param name="dispatcher">UIスレッド通知用の <see cref="Dispatcher"/>。</param>
    /// <param name="options">外部から注入する単一キー検知オプション。</param>
    /// <param name="onTriggered">キー検知時に実行するコールバック。</param>
    public SingleKeyHookService(
        Dispatcher dispatcher,
        SingleKeyTriggerOptions options,
        Action onTriggered)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _onTriggered = onTriggered ?? throw new ArgumentNullException(nameof(onTriggered));
        _hookProc = HookCallback;
        _targetVirtualKeys = new HashSet<uint>(_options.TargetVirtualKeys);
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
    /// フックメッセージ種別に応じて対象キーの押下・解放を処理します。
    /// </summary>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    private void ProcessHookMessage(IntPtr wParam, IntPtr lParam)
    {
        var message = wParam.ToInt32();
        var hookStruct = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);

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
    /// 入力されたキーが監視対象かどうかを判定します。
    /// </summary>
    /// <param name="hookStruct">フック構造体。</param>
    /// <returns>監視対象の場合は <c>true</c>。</returns>
    private bool IsTargetKey(in KbdLlHookStruct hookStruct)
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
    private static uint ResolveKeyToken(in KbdLlHookStruct hookStruct)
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

        InvokeOnUiThread();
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