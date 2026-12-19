using System.Windows;
using MyLauncher2.Services;
using MyLauncher2.Views;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace MyLauncher2;

/// <summary>
/// アプリケーション全体のライフサイクル、タスクトレイ常駐、および入力トリガーを管理するクラス。
/// </summary>
public partial class App : Application
{
    #region フィールド

    /// <summary>
    /// 常駐するメインランチャーウィンドウ。
    /// </summary>
    private MainWindow? _mainWindow;

    /// <summary>
    /// タスクトレイアイコンを管理するサービス。
    /// </summary>
    private TrayIconService? _trayIconService;

    /// <summary>
    /// デスクトップ上の空き背景での左ダブルクリックを検知するフックサービス。
    /// </summary>
    private DesktopDoubleClickHookService? _desktopDoubleClickHook;

    /// <summary>
    /// 左右同時押し（左右Shift／左右Ctrl／左右Alt）を検知するフックサービス。
    /// </summary>
    private ChordKeyHookService? _chordKeyHookService;

    /// <summary>
    /// キーダブル入力を検知するフックサービス。
    /// </summary>
    private DoubleTapKeyHookService? _doubleTapKeyHookService;

    /// <summary>
    /// 単一キー入力を検知するフックサービス
    /// </summary>
    private SingleKeyHookService? _singleKeyHookService;

    #endregion

    #region イベントハンドラ

    /// <summary>
    /// アプリケーション起動時の初期化処理を行う。
    /// </summary>
    /// <param name="e">スタートアップイベント引数。</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        InitializeMainWindow();
        InitializeTrayIcon();
        InitializeDesktopDoubleClickHook();
        InitializeChordKeyHook();
        InitializeDoubleTapHook();
        InitializeSingleKeyHook();
    }

    /// <summary>
    /// アプリケーション終了時の後始末を行う。
    /// </summary>
    /// <param name="e">終了イベント引数。</param>
    protected override void OnExit(ExitEventArgs e)
    {
        DisposeInputHooks();
        DisposeTrayIcon();
        DisposeChordKeyHook();
        DisposeDoubleTapHook();
        DisposeSingleKeyHook();
        base.OnExit(e);
    }

    #endregion

    #region メソッド

    /// <summary>
    /// メインウィンドウを生成し、起動時プリウォームを実行する。
    /// </summary>
    private void InitializeMainWindow()
    {
        var mainWindow = new MainWindow();
        mainWindow.WarmUp();
        _mainWindow = mainWindow;
    }

    /// <summary>
    /// タスクトレイアイコンを初期化して常駐を開始する。
    /// </summary>
    private void InitializeTrayIcon()
    {
        // コンストラクタ内で NotifyIcon.Visible = true になるため追加の開始呼び出しは不要
        _trayIconService = new TrayIconService(
            onShowRequested: ShowLauncherWindow,
            onSettingsRequested: ShowSettingsWindow,
            onExitRequested: RequestExit);
    }

    /// <summary>
    /// デスクトップダブルクリックによるランチャー呼び出しフックを開始する。
    /// </summary>
    private void InitializeDesktopDoubleClickHook()
    {
        var hook = new DesktopDoubleClickHookService(Dispatcher, OnTriggerRequested);
        hook.Start();
        _desktopDoubleClickHook = hook;
    }

    /// <summary>
    /// 左右同時押しによるランチャー呼び出しフックを開始する。
    /// </summary>
    private void InitializeChordKeyHook()
    {
        var hook = new ChordKeyHookService(
            Dispatcher,
            OnTriggerRequested,
            ChordKeyHookService.ChordPairKind.Shift);
        hook.Start();
        _chordKeyHookService = hook;
    }

    /// <summary>
    /// 単一キーの2回連続入力によるランチャー呼び出しフックを初期化して開始します。
    /// </summary>
    private void InitializeDoubleTapHook()
    {
        // 例: Ctrl キー（0x11）を 350ms 以内に2回押しで起動
        _doubleTapKeyHookService = new DoubleTapKeyHookService(
            Dispatcher,
            () => _mainWindow?.ShowLauncher(),
            targetVirtualKey: 0x11,
            maxIntervalMs: 350);

        _doubleTapKeyHookService.Start();
    }

    /// <summary>
    /// 単一キー（全角/半角）フックを初期化して開始します。
    /// </summary>
    private void InitializeSingleKeyHook()
    {
        _singleKeyHookService = new SingleKeyHookService(
            Dispatcher,
            () => _mainWindow?.ShowLauncher());

        _singleKeyHookService.Start();
    }

    /// <summary>
    /// 入力トリガー検知時に、非表示状態であればランチャーを表示する。
    /// </summary>
    private void OnTriggerRequested()
    {
        if (_mainWindow is { IsVisible: false })
        {
            _mainWindow.ShowLauncher();
        }
    }

    /// <summary>
    /// 登録済みの入力フックをすべて安全に破棄する。
    /// </summary>
    private void DisposeInputHooks()
    {
        if (_desktopDoubleClickHook != null)
        {
            _desktopDoubleClickHook.Dispose();
            _desktopDoubleClickHook = null;
        }

        if (_chordKeyHookService != null)
        {
            _chordKeyHookService.Dispose();
            _chordKeyHookService = null;
        }
    }

    /// <summary>
    /// タスクトレイアイコンを破棄する。
    /// </summary>
    private void DisposeTrayIcon()
    {
        if (_trayIconService == null)
        {
            return;
        }

        _trayIconService.Dispose();
        _trayIconService = null;
    }

    private void DisposeChordKeyHook()
    {
        _chordKeyHookService?.Dispose();
        _chordKeyHookService = null;
    }


    /// <summary>
    /// 単一キーの2回連続入力によるランチャー呼び出しフックを破棄する。
    /// </summary>
    private void DisposeDoubleTapHook()
    {
        _doubleTapKeyHookService?.Dispose();
        _doubleTapKeyHookService = null;
    }
    
    /// <summary>
    /// 単一キー（全角/半角）フックを破棄する。
    /// </summary>
    private void DisposeSingleKeyHook()
    {
        _singleKeyHookService?.Dispose();
        _singleKeyHookService = null;
    }



    /// <summary>
    /// メインランチャーウィンドウを表示する。
    /// </summary>
    private void ShowLauncherWindow()
    {
        _mainWindow?.ShowLauncher();
    }

    /// <summary>
    /// 非アクティブ化抑止を伴って設定ダイアログを表示する。
    /// </summary>
    private void ShowSettingsWindow()
    {
        if (_mainWindow == null)
        {
            return;
        }

        _mainWindow.SuppressHideOnDeactivate(true);
        try
        {
            // 仮ダイアログ（本実装時に設定ウィンドウへ差し替え）
            MessageBox.Show("設定画面は準備中です。", "MyLauncher2", MessageBoxButton.OK, MessageBoxImage.Information);


        } finally
        {
            _mainWindow.SuppressHideOnDeactivate(false);
        }
    }

    /// <summary>
    /// ウィンドウのクローズを許可してアプリケーションを終了する。
    /// </summary>
    private void RequestExit()
    {
        _mainWindow?.PrepareForShutdown();
        DisposeInputHooks();
        DisposeTrayIcon();
        Shutdown();
    }

    #endregion
}
