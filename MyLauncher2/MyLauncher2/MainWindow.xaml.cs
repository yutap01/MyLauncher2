using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MyLauncher2.Views;

/// <summary>
/// 常駐型ランチャーのメインウィンドウ。
/// 破棄せず表示・非表示を切り替え、起動時プリウォームとアクティブモニター中央配置を行う。
/// </summary>
public partial class MainWindow : Window
{
    #region 定数

    /// <summary>
    /// プリウォーム時に画面外へ退避させる座標オフセット。
    /// </summary>
    private const double WarmUpOffscreenOffset = -10000.0;

    /// <summary>
    /// 現在のカーソル位置に最も近いモニターを取得するフラグ。
    /// </summary>
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    #endregion

    #region フィールド

    /// <summary>
    /// アプリケーション終了時にウィンドウのクローズを許可するフラグ。
    /// </summary>
    private bool _allowClose;

    /// <summary>
    /// 非アクティブ化時の自動非表示を一時抑止するフラグ。
    /// </summary>
    private bool _suppressHideOnDeactivate;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="MainWindow"/> の新しいインスタンスを初期化する。
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();

        Loaded += (_, _) =>
        {
            SelectInitialCommandIfNeeded();
            UpdateSelectedCommandDisplay();
        };

        CommandListBox.ItemContainerGenerator.ItemsChanged += (_, _) =>
        {
            SelectInitialCommandIfNeeded();
            UpdateSelectedCommandDisplay();
        };
    }

    #endregion

    #region イベントハンドラ

    /// <summary>
    /// ウィンドウのクローズ要求を捕捉し、常駐中は破棄せず非表示へ切り替える。
    /// </summary>
    /// <param name="e">キャンセル可能なイベント引数。</param>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(e);
    }

    /// <summary>
    /// 非アクティブ化時に抑止フラグが立っていなければランチャーを隠す。
    /// </summary>
    /// <param name="e">イベント引数。</param>
    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);

        if (!_suppressHideOnDeactivate && IsVisible)
        {
            Hide();
        }
    }

    #endregion

    #region メソッド

    /// <summary>
    /// 起動時に不可視状態でレイアウトとビジュアルを初期化し、初回表示のちらつきを防ぐ。
    /// </summary>
    public void WarmUp()
    {
        var previousShowInTaskbar = ShowInTaskbar;
        var previousOpacity = Opacity;
        var previousLeft = Left;
        var previousTop = Top;

        try
        {
            // タスクバー・視覚の両面で映り込まないよう画面外へ退避してから初期化する
            ShowInTaskbar = false;
            Opacity = 0.0;
            Left = WarmUpOffscreenOffset;
            Top = WarmUpOffscreenOffset;

            Show();
            UpdateLayout();
            Hide();
        } finally
        {
            // 次回表示時に備えて位置・不透明度・タスクバー表示設定を復元する
            Left = previousLeft;
            Top = previousTop;
            Opacity = previousOpacity > 0.0 ? previousOpacity : 1.0;
            ShowInTaskbar = previousShowInTaskbar;
        }
    }

    /// <summary>
    /// アクティブモニターの作業領域中央にランチャーを表示する。
    /// </summary>
    public void ShowLauncher()
    {
        Opacity = 1.0;

        if (!IsVisible)
        {
            Show();
        }

        PositionAtActiveScreenCenter();
        Activate();
    }

    /// <summary>
    /// 非アクティブ化時の自動非表示を一時的に切り替える。
    /// </summary>
    /// <param name="suppress">抑止する場合は true。</param>
    public void SuppressHideOnDeactivate(bool suppress)
    {
        _suppressHideOnDeactivate = suppress;
    }

    /// <summary>
    /// シャットダウン時にウィンドウを閉じられる状態へ遷移させる。
    /// </summary>
    public void PrepareForShutdown()
    {
        _allowClose = true;
    }

    /// <summary>
    /// マウスカーソルが存在するモニターの作業領域中央にウィンドウを配置する。
    /// </summary>
    private void PositionAtActiveScreenCenter()
    {
        var cursorPoint = GetCursorPositionSafe();
        var monitorHandle = MonitorFromPoint(cursorPoint, MONITOR_DEFAULTTONEAREST);
        var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

        if (!GetMonitorInfo(monitorHandle, ref monitorInfo))
        {
            // モニター情報取得に失敗した場合はプライマリ画面中央へフォールバックする
            Left = (SystemParameters.WorkArea.Width - ActualWidthOrDefault()) / 2.0;
            Top = (SystemParameters.WorkArea.Height - ActualHeightOrDefault()) / 2.0;
            return;
        }

        var dpiScale = GetDpiScale();
        var workArea = monitorInfo.rcWork;
        var workWidthDip = (workArea.Right - workArea.Left) / dpiScale.DpiScaleX;
        var workHeightDip = (workArea.Bottom - workArea.Top) / dpiScale.DpiScaleY;
        var workLeftDip = workArea.Left / dpiScale.DpiScaleX;
        var workTopDip = workArea.Top / dpiScale.DpiScaleY;

        Left = workLeftDip + (workWidthDip - ActualWidthOrDefault()) / 2.0;
        Top = workTopDip + (workHeightDip - ActualHeightOrDefault()) / 2.0;
    }

    /// <summary>
    /// 現在のスクリーン座標上のマウスカーソル位置を取得する。
    /// </summary>
    /// <returns>カーソル座標。</returns>
    private static POINT GetCursorPositionSafe()
    {
        return GetCursorPos(out var pt) ? pt : default;
    }

    /// <summary>
    /// ウィンドウの DPI スケールを取得する。
    /// </summary>
    /// <returns>X/Y 方向の DPI スケール情報。</returns>
    private DpiScale GetDpiScale()
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget != null)
        {
            var matrix = source.CompositionTarget.TransformToDevice;
            return new DpiScale(matrix.M11, matrix.M22);
        }

        return VisualTreeHelper.GetDpi(this);
    }

    /// <summary>
    /// 確定済みの幅（未確定時は設計幅）を取得する。
    /// </summary>
    /// <returns>DIP 単位のウィンドウ幅。</returns>
    private double ActualWidthOrDefault()
    {
        return ActualWidth > 0 ? ActualWidth : Width;
    }

    /// <summary>
    /// 確定済みの高さ（未確定時は設計高）を取得する。
    /// </summary>
    /// <returns>DIP 単位のウィンドウ高。</returns>
    private double ActualHeightOrDefault()
    {
        return ActualHeight > 0 ? ActualHeight : Height;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    #endregion

    #region 内部クラス

    /// <summary>
    /// Win32 スクリーン座標構造体。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        /// <summary>X座標。</summary>
        public int X;

        /// <summary>Y座標。</summary>
        public int Y;
    }

    /// <summary>
    /// Win32 矩形構造体。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        /// <summary>左端座標。</summary>
        public int Left;

        /// <summary>上端座標。</summary>
        public int Top;

        /// <summary>右端座標。</summary>
        public int Right;

        /// <summary>下端座標。</summary>
        public int Bottom;
    }

    /// <summary>
    /// モニター情報構造体。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        /// <summary>構造体サイズ。</summary>
        public int cbSize;

        /// <summary>モニター全体領域。</summary>
        public RECT rcMonitor;

        /// <summary>タスクバー等を除いた作業領域。</summary>
        public RECT rcWork;

        /// <summary>モニターフラグ。</summary>
        public uint dwFlags;
    }

    #endregion
}