// ファイルパス: Services/SingleKeyHookService.cs

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// 指定された単一キー（既定は全角/半角キー）の押下をグローバルに検知する低レベルキーボードフックサービスです。
/// </summary>
public sealed class SingleKeyHookService : IDisposable
{
    #region 定数・ネイティブ定義

    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;

    private const uint VkOemAuto = 0xF3;
    private const uint VkOemEnlw = 0xF4;
    private const uint ScanCodeHankakuZenkaku = 0x29;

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

    #region フィールド

    private readonly Dispatcher _dispatcher;
    private readonly Action _onTriggered;
    private readonly HashSet<uint> _targetVirtualKeys;
    private readonly uint? _targetScanCode;
    private readonly HashSet<uint> _pressedKeys = new();
    private readonly LowLevelKeyboardProc _hookProc;

    private IntPtr _hookId = IntPtr.Zero;
    private bool _disposed;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="SingleKeyHookService"/> の新しいインスタンスを初期化します。
    /// </summary>
    /// <param name="dispatcher">UIスレッドへの通知に使用する <see cref="Dispatcher"/>。</param>
    /// <param name="onTriggered">対象キー押下時に実行するコールバック。</param>
    /// <param name="targetVirtualKeys">監視対象の仮想キーコード群。省略時は全角/半角キー。</param>
    /// <param name="targetScanCode">仮想キーコードが一致しない場合の補助スキャンコード。省略時は全角/半角（0x29）。</param>
    public SingleKeyHookService(
        Dispatcher dispatcher,
        Action onTriggered,
        IEnumerable<uint>? targetVirtualKeys = null,
        uint? targetScanCode = ScanCodeHankakuZenkaku)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _onTriggered = onTriggered ?? throw new ArgumentNullException(nameof(onTriggered));

        _targetVirtualKeys = targetVirtualKeys is null
            ? new HashSet<uint> { VkOemAuto, VkOemEnlw }
            : new HashSet<uint>(targetVirtualKeys);

        _targetScanCode = targetScanCode;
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
    /// キーボードフックの監視を停止し、リソースを解放します。
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }

        _pressedKeys.Clear();
        _disposed = true;
        GC.SuppressFinalize(this);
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

                if (!IsTargetKey(hookStruct))
                {
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                var keyToken = hookStruct.VkCode != 0 ? hookStruct.VkCode : hookStruct.ScanCode;

                if (message is WmKeyDown or WmSysKeyDown)
                {
                    HandleKeyDown(keyToken);
                } else if (message is WmKeyUp or WmSysKeyUp)
                {
                    _pressedKeys.Remove(keyToken);
                }
            } catch
            {
                // フック内の例外はOSへの波及・フック解除を防ぐため握りつぶす
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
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

        return _targetScanCode.HasValue && hookStruct.ScanCode == _targetScanCode.Value;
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

    #endregion
}