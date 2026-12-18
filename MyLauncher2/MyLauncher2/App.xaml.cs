// App.xaml.cs
using System.Windows;
using MyLauncher2.Services;
using WpfApplication = System.Windows.Application;

namespace MyLauncher2;

/// <summary>
/// アプリケーション全体のライフサイクルと常駐サービスを管理するクラス。
/// </summary>
public partial class App : WpfApplication
{
    #region 定数

    /// <summary>
    /// 設定画面未実装時に表示するダイアログのタイトル。
    /// </summary>
    private const string SettingsPlaceholderTitle = "MyLauncher 2";

    /// <summary>
    /// 設定画面未実装時に表示するメッセージ。
    /// </summary>
    private const string SettingsPlaceholderMessage = "設定画面はこれから実装します。";

    #endregion

    #region フィールド

    /// <summary>
    /// タスクトレイアイコンを管理するサービス。
    /// </summary>
    private TrayIconService? _trayIconService;

    /// <summary>
    /// アプリ終了処理が多重実行されないようにするフラグ。
    /// </summary>
    private bool _isExiting;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="App"/> の新しいインスタンスを初期化する。
    /// </summary>
    public App()
    {
    }

    #endregion

    #region プロパティ

    /// <summary>
    /// アプリケーションが終了処理中かどうかを取得する。
    /// </summary>
    public bool IsExiting => _isExiting;

    #endregion

    #region メソッド

    /// <summary>
    /// アプリケーション起動時の初期化を行う。
    /// </summary>
    /// <param name="e">起動イベント引数。</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        InitializeTrayIcon();
        InitializeMainWindow();
    }

    /// <summary>
    /// アプリケーション終了時のリソース解放を行う。
    /// </summary>
    /// <param name="e">終了イベント引数。</param>
    protected override void OnExit(ExitEventArgs e)
    {
        DisposeTrayIcon();
        base.OnExit(e);
    }

    /// <summary>
    /// タスクトレイ常駐サービスを初期化する。
    /// </summary>
    private void InitializeTrayIcon()
    {
        _trayIconService = new TrayIconService(
            onShowRequested: ShowLauncherWindow,
            onSettingsRequested: ShowSettingsWindow,
            onExitRequested: RequestExit);
    }

    /// <summary>
    /// メインウィンドウを初期化し、起動時プリウォームを行って待機する。
    /// </summary>
    private void InitializeMainWindow()
    {
        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.WarmUp();
    }

    /// <summary>
    /// ランチャーウィンドウを表示して前面化する。
    /// </summary>
    private void ShowLauncherWindow()
    {
        Dispatcher.Invoke(() =>
        {
            if (MainWindow is not MainWindow window)
            {
                return;
            }

            window.ShowLauncher();
        });
    }

    /// <summary>
    /// 設定画面の表示要求を処理する。
    /// </summary>
    private void ShowSettingsWindow()
    {
        Dispatcher.Invoke(() =>
        {
            var window = MainWindow as MainWindow;
            window?.SuppressHideOnDeactivate(true);

            try
            {
                // TODO: 設定画面の実装後に差し替える。
                System.Windows.MessageBox.Show(
                    SettingsPlaceholderMessage,
                    SettingsPlaceholderTitle,
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            } finally
            {
                window?.SuppressHideOnDeactivate(false);
            }
        });
    }

    /// <summary>
    /// タスクトレイから要求されたアプリケーション終了を実行する。
    /// </summary>
    private void RequestExit()
    {
        Dispatcher.Invoke(() =>
        {
            if (_isExiting)
            {
                return;
            }

            _isExiting = true;

            if (MainWindow is MainWindow window)
            {
                window.PrepareForShutdown();
            }

            DisposeTrayIcon();
            Shutdown();
        });
    }

    /// <summary>
    /// タスクトレイサービスを破棄する。
    /// </summary>
    private void DisposeTrayIcon()
    {
        _trayIconService?.Dispose();
        _trayIconService = null;
    }

    #endregion
}