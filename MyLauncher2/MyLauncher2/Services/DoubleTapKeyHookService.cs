// ファイルパス: Services/DoubleTapKeyHookService.cs

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// 指定されたキーの連打（ダブルタップ）をグローバルに検知する低レベルキーボードフックサービスです。
/// </summary>
public sealed class DoubleTapKeyHookService : IDisposable
{
    #region 定数・ネイティブ定義

    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;

    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;

    private const int VkLShift = 0xA0;
    private const int VkRShift = 0xA1;
    private const int VkLControl = 0xA2;
    private const int VkRControl = 0xA3;
    private const int VkLMenu = 0xA4;
    private const int VkRMenu = 0xA5;

    /// <summary>
    /// 低レベルキーボードフックのコールバックデリゲートです。
    /// </summary>
    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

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

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    #endregion

    #region フィールド・イベント

    private readonly Dispatcher _dispatcher;
    private readonly Action _onTriggered;
    private readonly int _targetVirtualKey;
    private readonly int _maxIntervalMs;
    private readonly LowLevelKeyboardProc _hookProc;
    private readonly HashSet<int> _pressedKeys = new();

    private IntPtr _hookId = IntPtr.Zero;
    private int _lastTapKey = -1;
    private long _lastTapTimestamp;
    private bool _disposed;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="DoubleTapKeyHookService"/> の新しいインスタンスを初期化します。
    /// </summary>
    /// <param name="dispatcher">UIスレッドへの通知に使用する <see cref="Dispatcher"/>。</param>
    /// <param name="onTriggered">連打検知時に実行するコールバック。</param>
    /// <param name="targetVirtualKey">
    /// 監視対象の仮想キーコード（例: Control は <c>0x11</c>、Shift は <c>0x10</c>、Alt は <c>0x12</c>）。
    /// 左右の修飾キー（VK_LCONTROL / VK_RCONTROL 等）は自動的に共通キーへ正規化されます。
    /// </param>
    /// <param name="maxIntervalMs">2回目の押下を連打とみなす最大間隔（ミリ秒）。</param>
    public DoubleTapKeyHookService(
        Dispatcher dispatcher,
        Action onTriggered,
        int targetVirtualKey = VkControl,
        int maxIntervalMs = 350)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _onTriggered = onTriggered ?? throw new ArgumentNullException(nameof(onTriggered));
        _targetVirtualKey = NormalizeVirtualKey(targetVirtualKey);
        _maxIntervalMs = maxIntervalMs > 0 ? maxIntervalMs : 350;
        _hookProc = HookCallback;
    }

    #endregion

    #region 公開メソッド

    /// <summary>
    /// キーボードフックの監視を開始します。
    /// </summary>
    public void Start()
    {
        if (_disposed || _hookId != IntPtr.Zero)
        {
            return;
        }

        using var currentProcess = Process.GetCurrentProcess();
        using var currentModule = currentProcess.MainModule;
        var moduleHandle = GetModuleHandle(currentModule?.ModuleName);

        _hookId = SetWindowsHookEx(WhKeyboardLl, _hookProc, moduleHandle, 0);
    }

    /// <summary>
    /// キーボードフックの監視を停止します。
    /// </summary>
    public void Stop()
    {
        if (_hookId == IntPtr.Zero)
        {
            return;
        }

        UnhookWindowsHookEx(_hookId);
        _hookId = IntPtr.Zero;
        _pressedKeys.Clear();
        ResetTapState();
    }

    /// <summary>
    /// リソースを解放し、フックを解除します。
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop();
        _disposed = true;
    }

    #endregion

    #region 内部処理

    /// <summary>
    /// 低レベルキーボードフックのコールバック処理です。
    /// </summary>
    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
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
            } catch
            {
                // フック内の例外はOSへの波及・フック解除を防ぐため握りつぶす
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    /// <summary>
    /// キー押下時の連打判定を行います。
    /// </summary>
    /// <param name="normalizedKey">正規化済みの仮想キーコード。</param>
    private void HandleKeyDown(int normalizedKey)
    {
        // キーリピート（押下しっぱなし）は除外する
        if (!_pressedKeys.Add(normalizedKey))
        {
            return;
        }

        // 対象外のキーが挟まったら誤爆防止のため連打状態をリセットする
        if (normalizedKey != _targetVirtualKey)
        {
            ResetTapState();
            return;
        }

        var now = Environment.TickCount64;
        var elapsed = now - _lastTapTimestamp;

        if (_lastTapKey == normalizedKey && elapsed > 0 && elapsed <= _maxIntervalMs)
        {
            ResetTapState();
            InvokeOnUiThread();
            return;
        }

        _lastTapKey = normalizedKey;
        _lastTapTimestamp = now;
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
                // UIコールバック側の予期しない例外でアプリが落ちるのを防止
            }
        });
    }

    /// <summary>
    /// 連打の記録状態を初期化します。
    /// </summary>
    private void ResetTapState()
    {
        _lastTapKey = -1;
        _lastTapTimestamp = 0;
    }

    /// <summary>
    /// 左右の修飾キーコードを共通の仮想キーコードに正規化します。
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
}