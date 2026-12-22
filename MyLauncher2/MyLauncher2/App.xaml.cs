// ファイルパス: App.xaml.cs（全文・コア）
using System;
using System.IO;
using System.Windows;
using MyLauncher2.Views;
using Application = System.Windows.Application;

namespace MyLauncher2;

/// <summary>
/// アプリケーションの起動・終了ライフサイクルとメインウィンドウ常駐を管理する部分クラスです。
/// </summary>
public partial class App : Application
{
    #region 定数

    // 永続化ファイルの格納先とファイル名定数群
    private const string AppFolderName = "MyLauncher2";
    private const string CommandsFileName = "Commands.json";
    private const string TriggersFileName = "Triggers.json";
    private const string UsageStatsFileName = "UsageStats.json";
    private const string LauncherViewSettingsFileName = "LauncherViewSettings.json";

    #endregion

    #region フィールド

    // ランチャーウィンドウの再利用用参照と終了ガード
    private MainWindow? _mainWindow;
    private readonly object _shutdownSyncRoot = new();
    private bool _isShuttingDown;

    #endregion

    #region ライフサイクル

    /// <summary>
    /// アプリケーション起動時の初期化を行います。
    /// </summary>
    /// <param name="e">スタートアップイベント引数。</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // OSシャットダウン・ログオフ時も取りこぼさないよう購読する
        SessionEnding += OnSessionEnding;

        // 起動時の初回描画遅延を抑えつつ、各ストアとフックを順に立ち上げる
        WarmUpLauncherWindow();
        InitializeCommandStore();
        InitializeUsageStatsStore();
        InitializeTriggerHooks();
        InitializeLauncherRuntime();
    }

    /// <summary>
    /// アプリケーション終了時のフラッシュとリソース解放を行います。
    /// </summary>
    /// <param name="e">終了イベント引数。</param>
    protected override void OnExit(ExitEventArgs e)
    {
        // 二重実行・再入を防ぎつつ、保存とフック解除を完了させる
        ShutdownPersistenceAndHooks("OnExit");
        DisposeLauncherRuntime();
        base.OnExit(e);
    }

    /// <summary>
    /// OSシャットダウン・ログオフ時に統計をフラッシュします。
    /// </summary>
    private void OnSessionEnding(object sender, SessionEndingCancelEventArgs e)
    {
        SessionEnding -= OnSessionEnding;

        // 終了を妨げず、可能な限り未保存の使用統計を書き出す
        FlushUsageStatsSafe("SessionEnding");
    }

    /// <summary>
    /// 終了時の統計フラッシュ、タイマー停止、フック解除、ストア破棄を一度だけ実行します。
    /// </summary>
    /// <param name="reason">終了契機。</param>
    private void ShutdownPersistenceAndHooks(string reason)
    {
        lock (_shutdownSyncRoot)
        {
            if (_isShuttingDown)
            {
                return;
            }

            _isShuttingDown = true;
        }

        // 3段構え保存のタイマー停止とイベント解除を先に行う
        DisposeUsageStatsTimerAndHooksEvents();

        // フック解除前に未保存の使用統計を最終フラッシュする
        FlushUsageStatsSafe(reason);

        // ネイティブフックを解除してから統計ストアを破棄する
        DisposeTriggerHooks();
        DisposeUsageStatsStore();
    }

    #endregion

    #region ウィンドウ管理・パス解決

    /// <summary>
    /// 起動時の初回描画遅延を抑えるためウィンドウを事前生成します。
    /// </summary>
    private void WarmUpLauncherWindow()
    {
        // 初回表示のちらつき抑制のため描画のみ事前実行する
        var window = EnsureMainWindow();
        window.WarmUp();
    }

    /// <summary>
    /// フックから安全にランチャーウィンドウを表示します。
    /// </summary>
    private void ShowLauncherSafe()
    {
        // ウィンドウを確保してからアクティブモニタ中央へ表示する
        var window = EnsureMainWindow();
        if (!window.IsVisible)
        {
            window.ShowAtActiveMonitor();
            window.FocusCodeInputBox(selectAll: true, clearText: true);
            return;
        }

        // すでに表示中の場合は前面へ復帰し、入力欄へフォーカスする
        window.Activate();
        window.FocusCodeInputBox(selectAll: true, clearText: true);
    }

    /// <summary>
    /// <see cref="MainWindow"/> インスタンスを取得または生成します。
    /// </summary>
    /// <returns>有効な <see cref="MainWindow"/>。</returns>
    private MainWindow EnsureMainWindow()
    {
        // 破棄済み参照が残らないよう生成時にイベントを紐づける
        if (_mainWindow is null)
        {
            var window = new MainWindow();
            window.IsVisibleChanged += OnMainWindowIsVisibleChanged;
            window.Closed += OnMainWindowClosed;
            _mainWindow = window;
            BindWindowRuntime(window);
        }

        MainWindow = _mainWindow;
        return _mainWindow;
    }

    /// <summary>
    /// メインウィンドウが閉じられた際の処理
    /// </summary>
    private void OnMainWindowClosed(object? sender, EventArgs e)
    {
        // 再表示時に新しいインスタンスへ差し替えられるよう参照を解放する
        if (sender is MainWindow window)
        {
            window.IsVisibleChanged -= OnMainWindowIsVisibleChanged;
            window.Closed -= OnMainWindowClosed;
        }

        if (ReferenceEquals(_mainWindow, sender))
        {
            _mainWindow = null;
        }
    }

    /// <summary>
    /// ローカル設定フォルダ配下のファイルパスを解決します。
    /// </summary>
    /// <param name="fileName">対象ファイル名。</param>
    /// <returns>フルパス。</returns>
    private static string ResolveAppDataFilePath(string fileName)
    {
        // Commands.json / Triggers.json / UsageStats.json を同一フォルダへ集約する
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, AppFolderName, fileName);
    }

    /// <summary>
    /// ランチャーウィンドウの表示・非表示を切り替えます。
    /// </summary>
    private void ToggleLauncherWindow()
    {
        // UI スレッド外から呼ばれた場合でも安全にディスパッチする
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.InvokeAsync(ToggleLauncherWindow);
            return;
        }

        // 再生成・イベント購読の重複や漏れを防ぐため EnsureMainWindow() 経由で確保する
        var window = EnsureMainWindow();

        // 表示中なら非表示へ戻し、待機中ならアクティブモニタ中央へ表示して入力欄へフォーカスする
        if (window.IsVisible)
        {
            window.Hide();
            return;
        }

        window.ShowAtActiveMonitor();
        window.FocusCodeInputBox(selectAll: true, clearText: true);
    }

    #endregion
}