using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// Win32グローバルフックの登録・解除・例外境界・UIスレッド通知を共通化する基底クラスです。
/// </summary>
public abstract class NativeHookBase : IDisposable
{
    #region 定数

    /// <summary>
    /// グローバル低レベルキーボードフック識別子。
    /// </summary>
    protected const int WhKeyboardLl = 13;

    /// <summary>
    /// グローバル低レベルマウスフック識別子。
    /// </summary>
    protected const int WhMouseLl = 14;

    /// <summary>
    /// 通常キー押下メッセージ。
    /// </summary>
    protected const int WmKeyDown = 0x0100;

    /// <summary>
    /// 通常キー解放メッセージ。
    /// </summary>
    protected const int WmKeyUp = 0x0101;

    /// <summary>
    /// システムキー押下メッセージ。
    /// </summary>
    protected const int WmSysKeyDown = 0x0104;

    /// <summary>
    /// システムキー解放メッセージ。
    /// </summary>
    protected const int WmSysKeyUp = 0x0105;

    #endregion

    #region フィールド

    /// <summary>
    /// 登録するフック種別（<see cref="WhKeyboardLl"/> または <see cref="WhMouseLl"/>）。
    /// </summary>
    private readonly int _hookType;

    /// <summary>
    /// UIスレッド通知用ディスパッチャ。
    /// </summary>
    private readonly Dispatcher _dispatcher;

    /// <summary>
    /// GC回収防止のために保持するフックコールバックデリゲート。
    /// </summary>
    private readonly LowLevelHookProc _hookProc;

    /// <summary>
    /// 登録済みフックハンドル。
    /// </summary>
    private IntPtr _hookHandle = IntPtr.Zero;

    /// <summary>
    /// 破棄済みフラグ。
    /// </summary>
    private bool _disposed;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="NativeHookBase"/> の新しいインスタンスを初期化します。
    /// </summary>
    /// <param name="hookType">登録するフック種別。</param>
    /// <param name="dispatcher">UIスレッド通知用の <see cref="Dispatcher"/>。</param>
    protected NativeHookBase(int hookType, Dispatcher dispatcher)
    {
        _hookType = hookType;
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _hookProc = HookCallbackInternal;
    }

    #endregion

    #region メソッド

    /// <summary>
    /// グローバルフックの監視を開始します。
    /// </summary>
    public void Start()
    {
        if (_disposed || _hookHandle != IntPtr.Zero)
        {
            return;
        }

        var moduleHandle = AcquireCurrentModuleHandle();
        _hookHandle = NativeMethods.SetWindowsHookEx(_hookType, _hookProc, moduleHandle, 0);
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
        OnDisposed();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// フックイベント発生時の判定処理を派生クラスで実装します。
    /// </summary>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    protected abstract void OnHookEvent(IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// 解放時に派生クラスで状態をクリアするためのフックです。
    /// </summary>
    protected virtual void OnDisposed()
    {
    }

    /// <summary>
    /// UIスレッドへ非同期でコールバックをディスパッチします。
    /// </summary>
    /// <param name="callback">実行する処理。</param>
    protected void DispatchOnUiThread(Action callback)
    {
        _dispatcher.BeginInvoke(() =>
        {
            try
            {
                callback();
            } catch
            {
                // UI側例外による常駐アプリ停止を防止
            }
        });
    }

    /// <summary>
    /// 自プロセスのモジュールハンドルを取得します。
    /// </summary>
    /// <returns>モジュールハンドル。</returns>
    private static IntPtr AcquireCurrentModuleHandle()
    {
        using var currentProcess = Process.GetCurrentProcess();
        using var currentModule = currentProcess.MainModule;
        return NativeMethods.GetModuleHandle(currentModule?.ModuleName);
    }

    /// <summary>
    /// フックハンドルが有効な場合のみ解除します。
    /// </summary>
    private void UnhookIfNeeded()
    {
        if (_hookHandle == IntPtr.Zero)
        {
            return;
        }

        NativeMethods.UnhookWindowsHookEx(_hookHandle);
        _hookHandle = IntPtr.Zero;
    }

    /// <summary>
    /// 共通フックコールバックの内部エントリポイントです。
    /// </summary>
    /// <param name="nCode">フックコード。</param>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    /// <returns>次のフックプロシージャの戻り値。</returns>
    private IntPtr HookCallbackInternal(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                OnHookEvent(wParam, lParam);
            } catch
            {
                // フック内の例外はOS波及・フック解除を防ぐため握りつぶす
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    #endregion

    #region 内部クラス

    /// <summary>
    /// 低レベルフックのコールバックデリゲートです。
    /// </summary>
    /// <param name="nCode">フックコード。</param>
    /// <param name="wParam">メッセージ種別。</param>
    /// <param name="lParam">フック構造体ポインタ。</param>
    /// <returns>次のフックプロシージャの戻り値。</returns>
    private delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// Win32 フック API 群を保持する内部クラスです。
    /// </summary>
    private static class NativeMethods
    {
        /// <summary>
        /// グローバルフックを登録します。
        /// </summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        internal static extern IntPtr SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, IntPtr hMod, uint dwThreadId);

        /// <summary>
        /// グローバルフックを解除します。
        /// </summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnhookWindowsHookEx(IntPtr hhk);

        /// <summary>
        /// 次のフックプロシージャへ処理を委譲します。
        /// </summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        internal static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        /// <summary>
        /// 指定モジュールのハンドルを取得します。
        /// </summary>
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        internal static extern IntPtr GetModuleHandle(string? lpModuleName);
    }

    #endregion
}