// MainWindow.xaml.cs
using System.ComponentModel;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;

namespace MyLauncher2;

/// <summary>
/// 常駐ランチャーのメインウィンドウ。破棄せずに表示・非表示を切り替える。
/// </summary>
public partial class MainWindow : Window
{
    #region 定数

    /// <summary>
    /// ウィンドウの初期表示幅（DIP）。
    /// </summary>
    private const double DefaultWidth = 720;

    /// <summary>
    /// ウィンドウの初期表示高さ（DIP）。
    /// </summary>
    private const double DefaultHeight = 480;

    /// <summary>
    /// 標準DPI（96 DPI）。
    /// </summary>
    private const double StandardDpi = 96.0;

    #endregion

    #region フィールド

    /// <summary>
    /// アプリ終了に伴う本当のクローズを許可するかどうかを示すフラグ。
    /// </summary>
    private bool _allowClose;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="MainWindow"/> の新しいインスタンスを初期化する。
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();
        ConfigureWindowDefaults();
    }

    #endregion

    #region プロパティ

    /// <summary>
    /// ウィンドウが実際の終了処理（Close）を許可されているかどうかを取得する。
    /// </summary>
    public bool AllowClose => _allowClose;

    #endregion

    #region メソッド

    /// <summary>
    /// ランチャーをカーソルのあるモニターの作業領域中央へ配置し、最前面で表示する。
    /// </summary>
    public void ShowLauncher()
    {
        PositionAtActiveScreenCenter();

        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Topmost = true;
        Activate();
    }

    /// <summary>
    /// ランチャーを破棄せずタスクトレイへ隠す。
    /// </summary>
    public void HideLauncher()
    {
        if (IsVisible)
        {
            Hide();
        }
    }

    /// <summary>
    /// アプリケーション終了時にウィンドウの破棄を許可する。
    /// </summary>
    public void PrepareForShutdown()
    {
        _allowClose = true;
    }

    /// <summary>
    /// ウィンドウの既定サイズと基本挙動を設定する。
    /// </summary>
    private void ConfigureWindowDefaults()
    {
        Width = DefaultWidth;
        Height = DefaultHeight;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Topmost = true;
    }

    /// <summary>
    /// カーソル位置のモニターの作業領域中央へウィンドウ座標を移動する。
    /// </summary>
    private void PositionAtActiveScreenCenter()
    {
        var cursorPosition = System.Windows.Forms.Control.MousePosition;
        var screen = Screen.FromPoint(cursorPosition);
        var dpiScale = GetDpiScale();

        var workLeft = screen.WorkingArea.Left / dpiScale.DpiScaleX;
        var workTop = screen.WorkingArea.Top / dpiScale.DpiScaleY;
        var workWidth = screen.WorkingArea.Width / dpiScale.DpiScaleX;
        var workHeight = screen.WorkingArea.Height / dpiScale.DpiScaleY;

        var targetWidth = ActualWidth > 0 ? ActualWidth : Width;
        var targetHeight = ActualHeight > 0 ? ActualHeight : Height;

        Left = workLeft + (workWidth - targetWidth) / 2.0;
        Top = workTop + (workHeight - targetHeight) / 2.0;
    }

    /// <summary>
    /// 現在のウィンドウに適用されているDPIスケールを取得する。
    /// </summary>
    /// <returns>X/Y方向のDPIスケール情報。</returns>
    private DpiScale GetDpiScale()
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null)
        {
            var matrix = source.CompositionTarget.TransformToDevice;
            var scaleX = matrix.M11 > 0 ? matrix.M11 : 1.0;
            var scaleY = matrix.M22 > 0 ? matrix.M22 : 1.0;
            return new DpiScale(scaleX, scaleY);
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        return new DpiScale(
            dpi.DpiScaleX > 0 ? dpi.DpiScaleX : StandardDpi / StandardDpi,
            dpi.DpiScaleY > 0 ? dpi.DpiScaleY : StandardDpi / StandardDpi);
    }

    #endregion

    #region イベントハンドラ

    /// <summary>
    /// ウィンドウが閉じられようとした際、終了許可がなければ非表示に切り替える。
    /// </summary>
    /// <param name="e">キャンセル可能な閉じるイベント引数。</param>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            HideLauncher();
            return;
        }

        base.OnClosing(e);
    }

    #endregion
}