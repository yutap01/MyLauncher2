using MyLauncher2.Models;
using MyLauncher2.Services;
using MyLauncher2.Views;
using System;
using System.IO;
using System.Windows;
using Application = System.Windows.Application;

namespace MyLauncher2;

/// <summary>
/// アプリケーション全体の起動・常駐フック管理・コマンド/トリガー永続化・終了処理を統括するクラスです。
/// </summary>
public partial class App : Application
{
    #region 定数

    // 永続化ファイルの格納先とファイル名を識別する定数群
    private const string AppFolderName = "MyLauncher2";
    private const string CommandsFileName = "Commands.json";
    private const string TriggersFileName = "Triggers.json";

    #endregion

    #region フィールド

    // コマンド永続化ストアとメモリ上のドキュメント参照
    private CommandStoreService? _commandStoreService;
    private CommandsDocument? _commandsDocument;

    // トリガー設定永続化ストアとメモリ上の設定参照
    private TriggerStoreService? _triggerStoreService;
    private ActionTriggerConfig? _triggerConfig;

    // 各種グローバルフックサービスのライフサイクル管理用参照
    private DesktopDoubleClickHookService? _desktopDoubleClickHookService;
    private ChordKeyHookService? _chordKeyHookService;
    private DoubleTapKeyHookService? _doubleTapKeyHookService;
    private SingleKeyHookService? _singleKeyHookService;

    // ランチャーウィンドウの再利用用参照
    private MainWindow? _mainWindow;

    #endregion

    #region メソッド

    /// <summary>
    /// アプリケーション起動時の初期化を行います。
    /// </summary>
    /// <param name="e">スタートアップイベント引数。</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 起動時の初回描画遅延を抑えつつ、永続化データとフックを順に立ち上げる
        WarmUpLauncherWindow();
        InitializeCommandStore();
        InitializeTriggerHooks();
    }

    /// <summary>
    /// アプリケーション終了時のリソース解放を行います。
    /// </summary>
    /// <param name="e">終了イベント引数。</param>
    protected override void OnExit(ExitEventArgs e)
    {
        // ネイティブフックのリークを防ぐため終了時に必ず解除する
        DisposeTriggerHooks();
        base.OnExit(e);
    }

    /// <summary>
    /// 実行中の各フックへ最新の <see cref="ActionTriggerConfig"/> を反映し、<c>Triggers.json</c> を保存します。
    /// </summary>
    /// <param name="triggerConfig">反映するトリガー設定。</param>
    public void ApplyTriggerConfig(ActionTriggerConfig triggerConfig)
    {
        ArgumentNullException.ThrowIfNull(triggerConfig);

        // メモリ上の設定を更新してから 1 世代バックアップ付きで永続化する
        _triggerConfig = triggerConfig;
        _triggerStoreService?.Save(triggerConfig);

        // 起動済みフックへ最新オプションを反映する
        _chordKeyHookService?.UpdateOptions(triggerConfig.ToChordTriggerOptions());
        _doubleTapKeyHookService?.UpdateOptions(triggerConfig.ToDoubleTapTriggerOptions());
        _singleKeyHookService?.UpdateOptions(triggerConfig.ToSingleKeyTriggerOptions());
    }

    /// <summary>
    /// コマンドを追加し、毎回 <c>Commands.json</c> の保存と1世代バックアップ更新を行います。
    /// </summary>
    /// <param name="command">追加するコマンド。</param>
    public void AddCommandAndSave(LauncherCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (_commandsDocument is null)
        {
            return;
        }

        // メモリ上の定義を更新した直後にバックアップ付きで永続化する
        _commandsDocument.Commands.Add(command);
        PersistCommandsWithBackup();
    }

    /// <summary>
    /// 既存コマンドを更新し、毎回 <c>Commands.json</c> の保存と1世代バックアップ更新を行います。
    /// </summary>
    /// <param name="command">更新後のコマンド（<see cref="LauncherCommand.Id"/> で対象を特定）。</param>
    /// <returns>対象が見つかり更新・保存できた場合は <c>true</c>。</returns>
    public bool UpdateCommandAndSave(LauncherCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (_commandsDocument is null)
        {
            return false;
        }

        // ID 一致する要素を探して差し替える
        var index = _commandsDocument.Commands.FindIndex(item => item.Id == command.Id);
        if (index < 0)
        {
            return false;
        }

        // 差し替え完了後に設定とバックアップを更新する
        _commandsDocument.Commands[index] = command;
        PersistCommandsWithBackup();
        return true;
    }

    /// <summary>
    /// 指定 ID のコマンドを削除し、毎回 <c>Commands.json</c> の保存と1世代バックアップ更新を行います。
    /// </summary>
    /// <param name="commandId">削除するコマンドの ID。</param>
    /// <returns>対象が見つかり削除・保存できた場合は <c>true</c>。</returns>
    public bool RemoveCommandAndSave(string commandId)
    {
        if (string.IsNullOrWhiteSpace(commandId) || _commandsDocument is null)
        {
            return false;
        }

        // 対象が存在しない場合は不要なディスク書き込みを避ける
        var removedCount = _commandsDocument.Commands.RemoveAll(item => item.Id == commandId);
        if (removedCount <= 0)
        {
            return false;
        }

        // 削除結果を即座に反映する
        PersistCommandsWithBackup();
        return true;
    }

    /// <summary>
    /// メモリ上のコマンド定義変更を即座に <c>Commands.json</c> へ保存し、1世代バックアップを更新します。
    /// </summary>
    private void PersistCommandsWithBackup()
    {
        if (_commandStoreService is null || _commandsDocument is null)
        {
            return;
        }

        // ストア経由でアトミック置換と1世代退避を実行する
        _commandStoreService.Save(_commandsDocument);
    }

    /// <summary>
    /// 起動時の初回描画遅延を抑えるためウィンドウを事前生成します。
    /// </summary>
    private void WarmUpLauncherWindow()
    {
        // 非表示のまま生成して初回表示時の待ち時間を減らす
        var window = EnsureMainWindow();
        window.Hide();
    }

    /// <summary>
    /// <c>Commands.json</c> の保存先パスを解決します。
    /// </summary>
    /// <returns><c>Commands.json</c> のフルパス。</returns>
    private static string ResolveCommandsFilePath()
    {
        // ユーザーごとのローカル設定フォルダ配下に配置する
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, AppFolderName, CommandsFileName);
    }

    /// <summary>
    /// <c>Triggers.json</c> の保存先パスを解決します。
    /// </summary>
    /// <returns><c>Triggers.json</c> のフルパス。</returns>
    private static string ResolveTriggersFilePath()
    {
        // Commands.json と同じローカル設定フォルダ配下に配置する
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, AppFolderName, TriggersFileName);
    }

    /// <summary>
    /// <see cref="CommandStoreService"/> を初期化し、<c>Commands.json</c> を読み込みます。
    /// </summary>
    private void InitializeCommandStore()
    {
        // 起動時は読み込みのみ行い、未存在でも自動生成しない
        var commandsPath = ResolveCommandsFilePath();
        var store = new CommandStoreService(commandsPath);

        _commandStoreService = store;
        _commandsDocument = store.Load();
    }

    /// <summary>
    /// <see cref="TriggerStoreService"/> を初期化し、<c>Triggers.json</c> を読み込みます。
    /// </summary>
    private void InitializeTriggerStore()
    {
        // 起動時は読み込みのみ行い、未存在でも自動生成しない
        var triggersPath = ResolveTriggersFilePath();
        var store = new TriggerStoreService(triggersPath);

        _triggerStoreService = store;
        _triggerConfig = store.Load();
    }

    /// <summary>
    /// 各種トリガーフックを初期化して開始します。
    /// </summary>
    private void InitializeTriggerHooks()
    {
        // 起動時に読み込んだトリガー設定を基準に各フックを初期化する
        InitializeTriggerStore();
        var triggerConfig = ResolveTriggerConfig();

        // マウス系フックを先に開始する
        var desktopHook = new DesktopDoubleClickHookService(Dispatcher, ShowLauncherSafe);
        desktopHook.Start();
        _desktopDoubleClickHookService = desktopHook;

        // キーボード系フック群を順次開始する
        var chordHook = new ChordKeyHookService(
            Dispatcher,
            triggerConfig.ToChordTriggerOptions(),
            ShowLauncherSafe);
        chordHook.Start();
        _chordKeyHookService = chordHook;

        var doubleTapHook = new DoubleTapKeyHookService(
            Dispatcher,
            triggerConfig.ToDoubleTapTriggerOptions(),
            ShowLauncherSafe);
        doubleTapHook.Start();
        _doubleTapKeyHookService = doubleTapHook;

        var singleKeyHook = new SingleKeyHookService(
            Dispatcher,
            triggerConfig.ToSingleKeyTriggerOptions(),
            ShowLauncherSafe);
        singleKeyHook.Start();
        _singleKeyHookService = singleKeyHook;
    }

    /// <summary>
    /// 読み込み済みのトリガー設定を取得します（未初期化時は既定値）。
    /// </summary>
    /// <returns>有効な <see cref="ActionTriggerConfig"/>。</returns>
    private ActionTriggerConfig ResolveTriggerConfig()
    {
        // ストア未初期化時のみ既定設定へフォールバックする
        return _triggerConfig ??= new ActionTriggerConfig();
    }

    /// <summary>
    /// フックから安全にランチャーウィンドウを表示します。
    /// </summary>
    private void ShowLauncherSafe()
    {
        // 必要に応じて表示してから前面へ持ってくる
        var window = EnsureMainWindow();
        if (!window.IsVisible)
        {
            window.Show();
        }

        window.Activate();
    }

    /// <summary>
    /// <see cref="MainWindow"/> インスタンスを取得または生成します。
    /// </summary>
    /// <returns>有効な <see cref="MainWindow"/>。</returns>
    private MainWindow EnsureMainWindow()
    {
        // Application.MainWindow 参照と常駐インスタンスを同期する
        _mainWindow ??= new MainWindow();
        MainWindow = _mainWindow;
        return _mainWindow;
    }

    /// <summary>
    /// 登録済みフックをすべて解除・破棄します。
    /// </summary>
    private void DisposeTriggerHooks()
    {
        // キーボード系フックを先に停止・破棄する
        _singleKeyHookService?.Dispose();
        _singleKeyHookService = null;

        _doubleTapKeyHookService?.Dispose();
        _doubleTapKeyHookService = null;

        _chordKeyHookService?.Dispose();
        _chordKeyHookService = null;

        // 最後にデスクトップフックを解除する
        _desktopDoubleClickHookService?.Dispose();
        _desktopDoubleClickHookService = null;
    }

    #endregion
}