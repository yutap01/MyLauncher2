using System.ComponentModel;
using System.Windows;

namespace MyLauncher2;

/// <summary>
/// 常駐ランチャーのメインウィンドウ。破棄せずに表示・非表示を切り替える。
/// </summary>
public partial class MainWindow : Window
{
    #region 定数

    /// <summary>
    /// ウィンドウの初期表示幅。
    /// </summary>
    private const double DefaultWidth = 720;

    /// <summary>
    /// ウィンドウの初期表示高さ。
    /// </summary>
    private const double DefaultHeight = 480;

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
    /// ランチャーを表示して前面化する。
    /// </summary>
    public void ShowLauncher()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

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