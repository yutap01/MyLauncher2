using MyLauncher2.Services;
using MyLauncher2.Views;
using System;
using System.Windows;
using Application = System.Windows.Application;

namespace MyLauncher2;

/// <summary>
/// アプリケーションのエントリポイントおよび常駐フックのライフサイクルを管理します。
/// </summary>
public partial class App : Application
{
    #region 定数

    /// <summary>
    /// 仮想キーコード: Ctrl。
    /// </summary>
    private const int VkControl = 0x11;

    /// <summary>
    /// 仮想キーコード: OEM_AUTO（全角/半角キー系）。
    /// </summary>
    private const uint VkOemAuto = 0xF3;

    /// <summary>
    /// 仮想キーコード: OEM_ENLW（全角/半角キー系）。
    /// </summary>
    private const uint VkOemEnlw = 0xF4;

    /// <summary>
    /// スキャンコード: 全角/半角キー。
    /// </summary>
    private const uint ScanCodeHankakuZenkaku = 0x29;

    /// <summary>
    /// 連打検知の既定最大間隔（ミリ秒）。
    /// </summary>
    private const int DefaultDoubleTapIntervalMs = 350;

    /// <summary>
    /// 仮想キーコード: Shift。
    /// </summary>
    private const int VkShift = 0x10;

    #endregion

    #region フィールド

    /// <summary>
    /// ランチャー本体ウィンドウ。
    /// </summary>
    private MainWindow? _mainWindow;

    /// <summary>
    /// デスクトップダブルクリック検知フックサービス。
    /// </summary>
    private DesktopDoubleClickHookService? _desktopDoubleClickHookService;


    /// <summary>
    /// 左右同時押し検知フックサービス。
    /// </summary>
    private ChordKeyHookService? _chordKeyHookService;

    /// <summary>
    /// キー連打検知フックサービス。
    /// </summary>
    private DoubleTapKeyHookService? _doubleTapKeyHookService;

    /// <summary>
    /// 単一キー検知フックサービス。
    /// </summary>
    private SingleKeyHookService? _singleKeyHookService;

    #endregion

    #region イベントハンドラ

    /// <summary>
    /// アプリケーション起動時の初期化処理を行います。
    /// </summary>
    /// <param name="e">スタートアップイベント引数。</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        InitializeMainWindow();
        InitializeTriggerHooks();
    }

    /// <summary>
    /// アプリケーション終了時の解放処理を行います。
    /// </summary>
    /// <param name="e">終了イベント引数。</param>
    protected override void OnExit(ExitEventArgs e)
    {
        DisposeTriggerHooks();
        ShutdownMainWindow();

        base.OnExit(e);
    }

    #endregion

    #region メソッド

    /// <summary>
    /// <see cref="MainWindow"/> を生成して事前ウォームアップを行います。
    /// </summary>
    private void InitializeMainWindow()
    {
        var window = new MainWindow();
        window.WarmUp();
        _mainWindow = window;
    }

    /// <summary>
    /// 外部指定のトリガー設定から各フックサービスを初期化して開始します。
    /// </summary>
    private void InitializeTriggerHooks()
    {
        var chordOptions = CreateDefaultChordOptions();
        var doubleTapOptions = CreateDefaultDoubleTapOptions();
        var singleKeyOptions = CreateDefaultSingleKeyOptions();

        InitializeDesktopDoubleClickHook();
        InitializeChordHook(chordOptions);
        InitializeDoubleTapHook(doubleTapOptions);
        InitializeSingleKeyHook(singleKeyOptions);
    }

    /// <summary>
    /// 左右同時押しの既定オプションを生成します。
    /// </summary>
    /// <returns>同時押し検知オプション。</returns>
    private static ChordTriggerOptions CreateDefaultChordOptions()
    {
        var modifiers = new[] { VkControl,VkShift };
        return new ChordTriggerOptions(modifiers);
    }

    /// <summary>
    /// キー連打の既定オプションを生成します。
    /// </summary>
    /// <returns>連打検知オプション。</returns>
    private static DoubleTapTriggerOptions CreateDefaultDoubleTapOptions()
    {
        return new DoubleTapTriggerOptions(VkControl, DefaultDoubleTapIntervalMs);
    }

    /// <summary>
    /// 単一キー（全角/半角）の既定オプションを生成します。
    /// </summary>
    /// <returns>単一キー検知オプション。</returns>
    private static SingleKeyTriggerOptions CreateDefaultSingleKeyOptions()
    {
        var virtualKeys = new[] { VkOemAuto, VkOemEnlw };
        return new SingleKeyTriggerOptions(virtualKeys, ScanCodeHankakuZenkaku);
    }

    /// <summary>
    /// デスクトップダブルクリックフックを初期化して開始します。
    /// </summary>
    private void InitializeDesktopDoubleClickHook()
    {
        var service = new DesktopDoubleClickHookService(Dispatcher, ShowLauncherSafe);
        service.Start();
        _desktopDoubleClickHookService = service;
    }

    /// <summary>
    /// 左右同時押しフックを初期化して開始します。
    /// </summary>
    /// <param name="options">同時押し検知オプション。</param>
    private void InitializeChordHook(ChordTriggerOptions options)
    {
        var service = new ChordKeyHookService(Dispatcher, options, ShowLauncherSafe);
        service.Start();
        _chordKeyHookService = service;
    }

    /// <summary>
    /// キー連打フックを初期化して開始します。
    /// </summary>
    /// <param name="options">連打検知オプション。</param>
    private void InitializeDoubleTapHook(DoubleTapTriggerOptions options)
    {
        var service = new DoubleTapKeyHookService(Dispatcher, options, ShowLauncherSafe);
        service.Start();
        _doubleTapKeyHookService = service;
    }

    /// <summary>
    /// 単一キーフックを初期化して開始します。
    /// </summary>
    /// <param name="options">単一キー検知オプション。</param>
    private void InitializeSingleKeyHook(SingleKeyTriggerOptions options)
    {
        var service = new SingleKeyHookService(Dispatcher, options, ShowLauncherSafe);
        service.Start();
        _singleKeyHookService = service;
    }

    /// <summary>
    /// 実行中の各フックへ新しいトリガーオプションを反映します。
    /// </summary>
    /// <param name="chordOptions">同時押し検知オプション。</param>
    /// <param name="doubleTapOptions">連打検知オプション。</param>
    /// <param name="singleKeyOptions">単一キー検知オプション。</param>
    public void ApplyTriggerOptions(
        ChordTriggerOptions chordOptions,
        DoubleTapTriggerOptions doubleTapOptions,
        SingleKeyTriggerOptions singleKeyOptions)
    {
        _chordKeyHookService?.UpdateOptions(chordOptions);
        _doubleTapKeyHookService?.UpdateOptions(doubleTapOptions);
        _singleKeyHookService?.UpdateOptions(singleKeyOptions);
    }

    /// <summary>
    /// 登録済みの全フックを解除して破棄します。
    /// </summary>
    private void DisposeTriggerHooks()
    {
        _singleKeyHookService?.Dispose();
        _singleKeyHookService = null;

        _doubleTapKeyHookService?.Dispose();
        _doubleTapKeyHookService = null;

        _chordKeyHookService?.Dispose();
        _chordKeyHookService = null;
    }

    /// <summary>
    /// 終了時のウィンドウ後始末を行います。
    /// </summary>
    private void ShutdownMainWindow()
    {
        _mainWindow?.PrepareForShutdown();
        _mainWindow = null;
    }

    /// <summary>
    /// ランチャーを安全に表示します。
    /// </summary>
    private void ShowLauncherSafe()
    {
        _mainWindow?.ShowLauncher();
    }

    #endregion
}