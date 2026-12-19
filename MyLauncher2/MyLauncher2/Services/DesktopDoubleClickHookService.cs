using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace MyLauncher2.Services;

/// <summary>
/// デスクトップ上の空き背景での左ダブルクリックを検知し、ランチャー表示を要求する低レベルマウスフックサービス。
/// アイコン上のダブルクリックは除外し、フック内では重い処理や例外漏洩を避ける。
/// </summary>
public sealed class DesktopDoubleClickHookService : IDisposable
{
    #region 定数

    /// <summary>
    /// 低レベルマウスフックの種別ID。
    /// </summary>
    private const int WH_MOUSE_LL = 14;

    /// <summary>
    /// 左ボタン押下を示すウィンドウメッセージ。
    /// </summary>
    private const int WM_LBUTTONDOWN = 0x0201;

    /// <summary>
    /// ダブルクリック許容幅（X方向）を取得するシステムメトリクス指標。
    /// </summary>
    private const int SM_CXDOUBLECLK = 36;

    /// <summary>
    /// ダブルクリック許容高（Y方向）を取得するシステムメトリクス指標。
    /// </summary>
    private const int SM_CYDOUBLECLK = 37;

    /// <summary>
    /// ListView のヒットテスト要求メッセージ（ANSI/Unicode共通オフセット基準）。
    /// </summary>
    private const int LVM_FIRST = 0x1000;

    /// <summary>
    /// ListView のヒットテストメッセージ。
    /// </summary>
    private const int LVM_HITTEST = LVM_FIRST + 18;

    /// <summary>
    /// アイコン画像上にヒットしたことを示すフラグ。
    /// </summary>
    private const uint LVHT_ONITEMICON = 0x0002;

    /// <summary>
    /// アイコンラベル上にヒットしたことを示すフラグ。
    /// </summary>
    private const uint LVHT_ONITEMLABEL = 0x0004;

    /// <summary>
    /// チェックボックス上にヒットしたことを示すフラグ。
    /// </summary>
    private const uint LVHT_ONITEMSTATEICON = 0x0040;

    /// <summary>
    /// アイテム全体（アイコン・ラベル・状態）のヒット判定マスク。
    /// </summary>
    private const uint LVHT_ONITEM = LVHT_ONITEMICON | LVHT_ONITEMLABEL | LVHT_ONITEMSTATEICON;

    /// <summary>
    /// プロセス VM 操作および読み書きに必要なアクセス権。
    /// </summary>
    private const uint PROCESS_VM_OPERATION = 0x0020;

    /// <summary>
    /// プロセスメモリ読み取りに必要なアクセス権。
    /// </summary>
    private const uint PROCESS_VM_READ = 0x0010;

    /// <summary>
    /// プロセスメモリ書き込みに必要なアクセス権。
    /// </summary>
    private const uint PROCESS_VM_WRITE = 0x0028;

    /// <summary>
    /// メモリ確保種別（予約＋コミット）。
    /// </summary>
    private const uint MEM_COMMIT = 0x1000;

    /// <summary>
    /// メモリ解放種別。
    /// </summary>
    private const uint MEM_RELEASE = 0x8000;

    /// <summary>
    /// 読み書き可能なページ保護属性。
    /// </summary>
    private const uint PAGE_READWRITE = 0x04;

    #endregion

    #region フィールド

    /// <summary>
    /// UIスレッドへ表示要求をマーシャリングするためのディスパッチャー。
    /// </summary>
    private readonly Dispatcher _dispatcher;

    /// <summary>
    /// デスクトップダブルクリック検知時に呼び出すコールバック。
    /// </summary>
    private readonly Action _onDesktopDoubleClick;

    /// <summary>
    /// GCによるデリゲート回収を防ぐため保持する低レベルマウスフックコールバック。
    /// </summary>
    private readonly LowLevelMouseProc _proc;

    /// <summary>
    /// 登録済みフックハンドル。未登録時は <see cref="IntPtr.Zero"/>。
    /// </summary>
    private IntPtr _hookId = IntPtr.Zero;

    /// <summary>
    /// 直前の左クリック時刻（TickCount64）。
    /// </summary>
    private long _lastClickTick;

    /// <summary>
    /// 直前の左クリック座標（スクリーン座標）。
    /// </summary>
    private POINT _lastClickPoint;

    /// <summary>
    /// 破棄済みフラグ。
    /// </summary>
    private bool _disposed;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="DesktopDoubleClickHookService"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="dispatcher">UIスレッド通知用のディスパッチャー。</param>
    /// <param name="onDesktopDoubleClick">デスクトップダブルクリック時に実行する処理。</param>
    public DesktopDoubleClickHookService(Dispatcher dispatcher, Action onDesktopDoubleClick)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _onDesktopDoubleClick = onDesktopDoubleClick ?? throw new ArgumentNullException(nameof(onDesktopDoubleClick));
        _proc = OnLowLevelMouseHook;
    }

    #endregion

    #region イベントハンドラ

    /// <summary>
    /// 低レベルマウスフックのコールバックハンドラ。
    /// </summary>
    /// <param name="nCode">フックコード。</param>
    /// <param name="wParam">マウスメッセージ種別。</param>
    /// <param name="lParam">MSLLHOOKSTRUCT へのポインタ。</param>
    /// <returns>次のフックプロシージャの戻り値。</returns>
    private IntPtr OnLowLevelMouseHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && wParam == (IntPtr)WM_LBUTTONDOWN)
            {
                var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                ProcessLeftButtonDown(info.pt);
            }
        } catch
        {
            // フック例外でOS全体のマウス入力が止まらないよう握りつぶす
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    #endregion

    #region メソッド

    /// <summary>
    /// 低レベルマウスフックを開始する。二重登録および破棄後の開始は抑止する。
    /// </summary>
    public void Start()
    {
        if (_hookId != IntPtr.Zero || _disposed)
        {
            return;
        }

        var moduleHandle = GetCurrentModuleHandle();
        _hookId = SetWindowsHookEx(WH_MOUSE_LL, _proc, moduleHandle, 0);
    }

    /// <summary>
    /// フックを確実に解除し、リソースを解放する。
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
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
    /// 左ボタン押下イベントを評価し、デスクトップ空き背景のダブルクリックなら通知する。
    /// </summary>
    /// <param name="pt">押下位置のスクリーン座標。</param>
    private void ProcessLeftButtonDown(POINT pt)
    {
        if (!IsDesktopEmptySpaceClick(pt))
        {
            _lastClickTick = 0;
            return;
        }

        var now = Environment.TickCount64;
        if (IsDoubleClickMatch(pt, now))
        {
            _lastClickTick = 0;
            _dispatcher.BeginInvoke(_onDesktopDoubleClick);
            return;
        }

        _lastClickTick = now;
        _lastClickPoint = pt;
    }

    /// <summary>
    /// OSのダブルクリック許容時間・許容矩形内かを判定する。
    /// </summary>
    /// <param name="pt">現在のクリック座標。</param>
    /// <param name="nowTick">現在のティック値。</param>
    /// <returns>ダブルクリック成立とみなす場合は true。</returns>
    private bool IsDoubleClickMatch(POINT pt, long nowTick)
    {
        if (_lastClickTick <= 0)
        {
            return false;
        }

        var doubleClickTime = GetDoubleClickTime();
        var halfWidth = GetSystemMetrics(SM_CXDOUBLECLK) / 2;
        var halfHeight = GetSystemMetrics(SM_CYDOUBLECLK) / 2;

        var withinTime = (nowTick - _lastClickTick) <= doubleClickTime;
        var withinArea = Math.Abs(pt.x - _lastClickPoint.x) <= halfWidth
                         && Math.Abs(pt.y - _lastClickPoint.y) <= halfHeight;

        return withinTime && withinArea;
    }

    /// <summary>
    /// 指定座標がデスクトップの空き背景（アイコン上を除く）かを判定する。
    /// </summary>
    /// <param name="pt">判定対象のスクリーン座標。</param>
    /// <returns>デスクトップ空き背景のクリックであれば true。</returns>
    private static bool IsDesktopEmptySpaceClick(POINT pt)
    {
        var hwnd = WindowFromPoint(pt);
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        var className = GetClassNameSafe(hwnd);
        if (className is "Progman" or "WorkerW" or "SHELLDLL_DefView")
        {
            return true;
        }

        if (className != "SysListView32")
        {
            return false;
        }

        var parent = GetParent(hwnd);
        if (parent == IntPtr.Zero || GetClassNameSafe(parent) != "SHELLDLL_DefView")
        {
            return false;
        }

        // アイコン一覧上のクリックはヒットテストして、実アイコン上なら除外する
        return !IsHitOnDesktopItem(hwnd, pt);
    }

    /// <summary>
    /// デスクトップの SysListView32 上で、指定座標がアイコンやラベルに当たっているか判定する。
    /// </summary>
    /// <param name="listViewHwnd">デスクトップの SysListView32 ハンドル。</param>
    /// <param name="screenPt">スクリーン座標。</param>
    /// <returns>アイコン・ラベル・チェックボックス上であれば true。</returns>
    private static bool IsHitOnDesktopItem(IntPtr listViewHwnd, POINT screenPt)
    {
        var clientPt = screenPt;
        if (!ScreenToClient(listViewHwnd, ref clientPt))
        {
            return false;
        }

        GetWindowThreadProcessId(listViewHwnd, out var pid);
        if (pid == 0)
        {
            return false;
        }

        var processHandle = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE, false, pid);
        if (processHandle == IntPtr.Zero)
        {
            return false;
        }

        var remoteBuffer = IntPtr.Zero;
        try
        {
            var structSize = Marshal.SizeOf<LVHITTESTINFO>();
            remoteBuffer = VirtualAllocEx(processHandle, IntPtr.Zero, (UIntPtr)structSize, MEM_COMMIT, PAGE_READWRITE);
            if (remoteBuffer == IntPtr.Zero)
            {
                return false;
            }

            var hitInfo = new LVHITTESTINFO
            {
                pt = clientPt,
                flags = 0,
                iItem = -1,
                iSubItem = 0,
                iGroup = -1
            };

            if (!WriteProcessMemory(processHandle, remoteBuffer, ref hitInfo, (UIntPtr)structSize, out _))
            {
                return false;
            }

            var hitIndex = SendMessage(listViewHwnd, LVM_HITTEST, IntPtr.Zero, remoteBuffer);
            if (hitIndex == new IntPtr(-1))
            {
                return false;
            }

            if (!ReadProcessMemory(processHandle, remoteBuffer, out hitInfo, (UIntPtr)structSize, out _))
            {
                return false;
            }

            return (hitInfo.flags & LVHT_ONITEM) != 0;
        } finally
        {
            if (remoteBuffer != IntPtr.Zero)
            {
                VirtualFreeEx(processHandle, remoteBuffer, UIntPtr.Zero, MEM_RELEASE);
            }

            CloseHandle(processHandle);
        }
    }

    /// <summary>
    /// ウィンドウハンドルから安全にクラス名を取得する。
    /// </summary>
    /// <param name="hwnd">対象ウィンドウハンドル。</param>
    /// <returns>クラス名。取得できない場合は空文字。</returns>
    private static string GetClassNameSafe(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        var len = GetClassName(hwnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString() : string.Empty;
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
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(POINT Point);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr VirtualAllocEx(IntPtr hProcess, IntPtr lpAddress, UIntPtr dwSize, uint flAllocationType, uint flProtect);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool VirtualFreeEx(IntPtr hProcess, IntPtr lpAddress, UIntPtr dwSize, uint dwFreeType);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, ref LVHITTESTINFO lpBuffer, UIntPtr nSize, out UIntPtr lpNumberOfBytesWritten);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, out LVHITTESTINFO lpBuffer, UIntPtr nSize, out UIntPtr lpNumberOfBytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    #endregion

    #region 内部クラス

    /// <summary>
    /// 低レベルマウスフックコールバックのデリゲート。
    /// </summary>
    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// Win32 スクリーン座標構造体。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        /// <summary>X座標。</summary>
        public int x;

        /// <summary>Y座標。</summary>
        public int y;
    }

    /// <summary>
    /// 低レベルマウスフックで渡されるイベント情報構造体。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        /// <summary>カーソル座標。</summary>
        public POINT pt;

        /// <summary>マウス追加データ。</summary>
        public uint mouseData;

        /// <summary>イベントフラグ。</summary>
        public uint flags;

        /// <summary>タイムスタンプ。</summary>
        public uint time;

        /// <summary>拡張情報。</summary>
        public IntPtr dwExtraInfo;
    }

    /// <summary>
    /// ListView のヒットテスト情報構造体。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct LVHITTESTINFO
    {
        /// <summary>クライアント座標。</summary>
        public POINT pt;

        /// <summary>ヒットテスト結果フラグ。</summary>
        public uint flags;

        /// <summary>ヒットしたアイテムインデックス。</summary>
        public int iItem;

        /// <summary>サブアイテムインデックス。</summary>
        public int iSubItem;

        /// <summary>グループインデックス。</summary>
        public int iGroup;
    }

    #endregion
}