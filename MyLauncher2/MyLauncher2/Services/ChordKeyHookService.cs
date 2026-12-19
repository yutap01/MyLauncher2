using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// 左右同時押し（左右Ctrl／左右Shift／左右Alt）を検知し、ランチャー表示を要求する低レベルキーボードフックサービス。
/// </summary>
public sealed class ChordKeyHookService : IDisposable
{
    #region 定数

    /// <summary>
    /// 低レベルキーボードフックの種別ID。
    /// </summary>
    private const int WH_KEYBOARD_LL = 13;

    /// <summary>
    /// 通常キー押下を示すメッセージ。
    /// </summary>
    private const int WM_KEYDOWN = 0x0100;

    /// <summary>
    /// システムキー（Alt併用等）押下を示すメッセージ。
    /// </summary>
    private const int WM_SYSKEYDOWN = 0x0104;

    /// <summary>
    /// 通常キー解放を示すメッセージ。
    /// </summary>
    private const int WM_KEYUP = 0x0101;

    /// <summary>
    /// システムキー解放を示すメッセージ。
    /// </summary>
    private const int WM_SYSKEYUP = 0x0105;

    /// <summary>
    /// 左 Shift の仮想キーコード。
    /// </summary>
    private const int VK_LSHIFT = 0xA0;

    /// <summary>
    /// 右 Shift の仮想キーコード。
    /// </summary>
    private const int VK_RSHIFT = 0xA1;

    /// <summary>
    /// 左 Ctrl の仮想キーコード。
    /// </summary>
    private const int VK_LCONTROL = 0xA2;

    /// <summary>
    /// 右 Ctrl の仮想キーコード。
    /// </summary>
    private const int VK_RCONTROL = 0xA3;

    /// <summary>
    /// 左 Alt の仮想キーコード。
    /// </summary>
    private const int VK_LMENU = 0xA4;

    /// <summary>
    /// 右 Alt の仮想キーコード。
    /// </summary>
    private const int VK_RMENU = 0xA5;

    #endregion

    #region フィールド

    /// <summary>
    /// UIスレッドへ表示要求をマーシャリングするためのディスパッチャー。
    /// </summary>
    private readonly Dispatcher _dispatcher;

    /// <summary>
    /// 左右同時押し検知時に呼び出すコールバック。
    /// </summary>
    private readonly Action _onChordTriggered;

    /// <summary>
    /// 検知対象の修飾キーペア種別。
    /// </summary>
    private readonly ChordPairKind _pairKind;

    /// <summary>
    /// GCによるデリゲート回収を防ぐため保持するフックコールバック。
    /// </summary>
    private readonly LowLevelKeyboardProc _proc;

    /// <summary>
    /// 登録済みフックハンドル。未登録時は <see cref="IntPtr.Zero"/>。
    /// </summary>
    private IntPtr _hookId = IntPtr.Zero;

    /// <summary>
    /// 左側キーの押下状態。
    /// </summary>
    private bool _isLeftPressed;

    /// <summary>
    /// 右側キーの押下状態。
    /// </summary>
    private bool _isRightPressed;

    /// <summary>
    /// 現在の押下サイクルで既に発火済みかどうか。
    /// </summary>
    private bool _hasTriggeredInCurrentHold;

    /// <summary>
    /// 破棄済みフラグ。
    /// </summary>
    private bool _disposed;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="ChordKeyHookService"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="dispatcher">UIスレッド通知用のディスパッチャー。</param>
    /// <param name="onChordTriggered">左右同時押し成立時に実行する処理。</param>
    /// <param name="pairKind">検知対象の左右修飾キーペア。</param>
    public ChordKeyHookService(
        Dispatcher dispatcher,
        Action onChordTriggered,
        ChordPairKind pairKind = ChordPairKind.Shift)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _onChordTriggered = onChordTriggered ?? throw new ArgumentNullException(nameof(onChordTriggered));
        _pairKind = pairKind;
        _proc = OnLowLevelKeyboardHook;
    }

    #endregion

    #region イベントハンドラ

    /// <summary>
    /// 低レベルキーボードフックのコールバックハンドラ。
    /// </summary>
    /// <param name="nCode">フックコード。</param>
    /// <param name="wParam">キーボードメッセージ種別。</param>
    /// <param name="lParam">KBDLLHOOKSTRUCT へのポインタ。</param>
    /// <returns>次のフックプロシージャの戻り値。</returns>
    private IntPtr OnLowLevelKeyboardHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                var msg = wParam.ToInt32();
                var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                ProcessKeyEvent(msg, unchecked((int)info.vkCode));
            }
        } catch
        {
            // フック例外でOS全体のキーボード入力が止まらないよう握りつぶす
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    #endregion

    #region メソッド

    /// <summary>
    /// 低レベルキーボードフックを開始する。
    /// </summary>
    public void Start()
    {
        if (_hookId != IntPtr.Zero || _disposed)
        {
            return;
        }

        var moduleHandle = GetCurrentModuleHandle();
        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, moduleHandle, 0);
    }

    /// <summary>
    /// フックを解除し、リソースを解放する。
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ResetState();
        UnhookSafely();
    }

    /// <summary>
    /// 現在の実行モジュールのハンドルを取得する。
    /// </summary>
    /// <returns>モジュールハンドル。取得できない場合は <see cref="IntPtr.Zero"/>。</returns>
    private static IntPtr GetCurrentModuleHandle()
    {
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        return curModule != null ? GetModuleHandle(curModule.ModuleName) : IntPtr.Zero;
    }

    /// <summary>
    /// キー押下・解放イベントを評価し、左右同時押し成立時に通知する。
    /// </summary>
    /// <param name="message">ウィンドウメッセージ種別。</param>
    /// <param name="vkCode">仮想キーコード。</param>
    private void ProcessKeyEvent(int message, int vkCode)
    {
        var (leftVk, rightVk) = GetTargetVirtualKeys(_pairKind);
        var isKeyDown = message is WM_KEYDOWN or WM_SYSKEYDOWN;
        var isKeyUp = message is WM_KEYUP or WM_SYSKEYUP;

        if (!isKeyDown && !isKeyUp)
        {
            return;
        }

        if (vkCode == leftVk)
        {
            _isLeftPressed = isKeyDown;
        } else if (vkCode == rightVk)
        {
            _isRightPressed = isKeyDown;
        } else
        {
            return;
        }

        if (isKeyUp && (!_isLeftPressed || !_isRightPressed))
        {
            _hasTriggeredInCurrentHold = false;
            return;
        }

        if (_isLeftPressed && _isRightPressed && !_hasTriggeredInCurrentHold)
        {
            _hasTriggeredInCurrentHold = true;
            _dispatcher.BeginInvoke(_onChordTriggered);
        }
    }

    /// <summary>
    /// 対象ペアに対応する左右の仮想キーコードを取得する。
    /// </summary>
    /// <param name="pairKind">修飾キーペア種別。</param>
    /// <returns>左キー・右キーの仮想キーコードタプル。</returns>
    private static (int LeftVk, int RightVk) GetTargetVirtualKeys(ChordPairKind pairKind)
    {
        return pairKind switch
        {
            ChordPairKind.Control => (VK_LCONTROL, VK_RCONTROL),
            ChordPairKind.Alt => (VK_LMENU, VK_RMENU),
            _ => (VK_LSHIFT, VK_RSHIFT)
        };
    }

    /// <summary>
    /// キー押下状態と発火フラグを初期化する。
    /// </summary>
    private void ResetState()
    {
        _isLeftPressed = false;
        _isRightPressed = false;
        _hasTriggeredInCurrentHold = false;
    }

    /// <summary>
    /// 登録済みフックを安全に解除する。
    /// </summary>
    private void UnhookSafely()
    {
        if (_hookId == IntPtr.Zero)
        {
            return;
        }

        UnhookWindowsHookEx(_hookId);
        _hookId = IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    #endregion

    #region 内部クラス

    /// <summary>
    /// 検知対象の左右同時押しキーペア種別。
    /// </summary>
    public enum ChordPairKind
    {
        /// <summary>左右 Shift の同時押し。</summary>
        Shift,

        /// <summary>左右 Ctrl の同時押し。</summary>
        Control,

        /// <summary>左右 Alt の同時押し。</summary>
        Alt
    }

    /// <summary>
    /// 低レベルキーボードフックコールバックのデリゲート。
    /// </summary>
    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// 低レベルキーボードフックで渡されるイベント情報構造体。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        /// <summary>仮想キーコード。</summary>
        public uint vkCode;

        /// <summary>スキャンコード。</summary>
        public uint scanCode;

        /// <summary>イベントフラグ。</summary>
        public uint flags;

        /// <summary>タイムスタンプ。</summary>
        public uint time;

        /// <summary>拡張情報。</summary>
        public IntPtr dwExtraInfo;
    }

    #endregion
}