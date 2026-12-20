// ファイルパス: App.Triggers.cs（全文・トリガーとフック管理）
using System;
using MyLauncher2.Models;
using MyLauncher2.Services;

namespace MyLauncher2;

public partial class App
{
    #region フィールド

    // トリガー設定永続化ストアとメモリ上の設定参照
    private TriggerStoreService? _triggerStoreService;
    private ActionTriggerConfig? _triggerConfig;

    // 各種グローバルフックサービスのライフサイクル管理用参照
    private DesktopDoubleClickHookService? _desktopDoubleClickHookService;
    private ChordKeyHookService? _chordKeyHookService;
    private DoubleTapKeyHookService? _doubleTapKeyHookService;
    private SingleKeyHookService? _singleKeyHookService;

    #endregion

    #region 初期化・反映・解除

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
    /// <see cref="TriggerStoreService"/> を初期化し、<c>Triggers.json</c> を読み込みます。
    /// </summary>
    private void InitializeTriggerStore()
    {
        // 起動時は読み込みのみ行い、未存在でも自動生成しない
        var triggersPath = ResolveAppDataFilePath(TriggersFileName);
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
        return _triggerConfig ??= ActionTriggerConfig.CreateDefault();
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