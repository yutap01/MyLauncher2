// MainWindow.xaml.cs
using System.ComponentModel;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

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

    /// <summary>
    /// 表示直後に非アクティブ化による非表示を無視する猶予時間（ミリ秒）。
    /// </summary>
    private const int DeactivateGraceMilliseconds = 150;

    #endregion

    #region フィールド

    /// <summary>
    /// アプリ終了に伴う本当のクローズを許可するかどうかを示すフラグ。
    /// </summary>
    private bool _allowClose;

    /// <summary>
    /// 起動時プリウォームが完了しているかどうかを示すフラグ。
    /// </summary>
    private bool _isWarmedUp;

    /// <summary>
    /// 非アクティブ化時の自動非表示を一時抑止するフラグ。
    /// </summary>
    private bool _suppressHideOnDeactivate;

    /// <summary>
    /// 直近でウィンドウを表示した時刻。
    /// </summary>
    private DateTime _lastShownUtc = DateTime.MinValue;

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
    /// 起動時に一度描画とレイアウトを確定させ、次回表示の遅延を抑える。
    /// </summary>
    public void WarmUp()
    {
        if (_isWarmedUp)
        {
            return;
        }

        var previousOpacity = Opacity;
        var previousShowActivated = ShowActivated;

        Opacity = 0;
        ShowActivated = false;
        PositionAtActiveScreenCenter();

        Show();
        Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
        Hide();

        ShowActivated = previousShowActivated;
        Opacity = previousOpacity;
        _isWarmedUp = true;
    }

    /// <summary>
    /// ランチャーをカーソルのあるモニターの作業領域中央へ配置し、最前面で表示する。
    /// </summary>
    public void ShowLauncher()
    {
        PositionAtActiveScreenCenter();
        _lastShownUtc = DateTime.UtcNow;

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
        FocusSearchBoxIfAvailable();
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
    /// 非アクティブ化（<see cref="Window.Deactivated"/>）による自動非表示の抑止状態を設定する。
    /// </summary>
    /// <param name="suppress">抑止する場合は <c>true</c>、解除する場合は <c>false</c>。</param>
    public void SuppressHideOnDeactivate(bool suppress)
    {
        _suppressHideOnDeactivate = suppress;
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
    /// 検索入力ボックスが存在する場合にフォーカスを移す。
    /// </summary>
    private void FocusSearchBoxIfAvailable()
    {
        if (FindName("SearchTextBox") is System.Windows.Controls.TextBox searchBox)
        {
            searchBox.Focus();
            Keyboard.Focus(searchBox);
        }
    }

    /// <summary>
    /// 入力ボックスにフォーカスがあるかどうかを判定する。
    /// </summary>
    /// <returns>入力ボックスがフォーカス中の場合は <c>true</c>。</returns>
    private bool IsSearchBoxFocused()
    {
        if (FindName("SearchTextBox") is not System.Windows.Controls.TextBox searchBox)
        {
            return false;
        }

        return searchBox.IsKeyboardFocusWithin || searchBox.IsFocused;
    }

    /// <summary>
    /// 表示直後の猶予期間中かどうかを判定する。
    /// </summary>
    /// <returns>猶予期間内の場合は <c>true</c>。</returns>
    private bool IsWithinDeactivateGracePeriod()
    {
        return (DateTime.UtcNow - _lastShownUtc).TotalMilliseconds < DeactivateGraceMilliseconds;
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
    /// ウィンドウ内のキー押下を処理し、Esc／Spaceでの非表示を制御する。
    /// </summary>
    /// <param name="e">キーイベント引数。</param>
    protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HideLauncher();
            return;
        }

        if (e.Key == Key.Space && !IsSearchBoxFocused())
        {
            e.Handled = true;
            HideLauncher();
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    /// <summary>
    /// ウィンドウが非アクティブ化された際、条件を満たせば非表示にする。
    /// </summary>
    /// <param name="e">イベント引数。</param>
    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);

        if (_suppressHideOnDeactivate || IsWithinDeactivateGracePeriod())
        {
            return;
        }

        HideLauncher();
    }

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