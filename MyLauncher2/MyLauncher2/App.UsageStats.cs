using System;
using System.Windows;
using System.Windows.Threading;
using MyLauncher2.Services;

namespace MyLauncher2;

public partial class App
{
    #region フィールド

    // コマンド使用統計ストアと3段構え保存用タイマー
    private CommandUsageStatsStoreService? _usageStatsStoreService;
    private DispatcherTimer? _usageStatsFlushTimer;

    #endregion

    #region プロパティ

    /// <summary>
    /// 実行記録・参照用のコマンド使用統計ストアを取得します。
    /// </summary>
    public CommandUsageStatsStoreService? UsageStatsStore => _usageStatsStoreService;

    #endregion

    #region 初期化・3段構え保存・破棄

    /// <summary>
    /// <see cref="CommandUsageStatsStoreService"/> を初期化し、3分間隔の定期保存タイマーを開始します。
    /// </summary>
    private void InitializeUsageStatsStore()
    {
        // 終了処理中の再初期化を防止する
        if (_isShuttingDown)
        {
            return;
        }

        // 再初期化時に備えて既存タイマーとストアを先に片付ける
        if (_usageStatsFlushTimer is not null)
        {
            _usageStatsFlushTimer.Stop();
            _usageStatsFlushTimer.Tick -= OnUsageStatsFlushTimerTick;
            _usageStatsFlushTimer = null;
        }

        var previousStore = _usageStatsStoreService;
        _usageStatsStoreService = null;
        previousStore?.Dispose();

        // 統計ファイルを読み込み（破損時は .bak フォールバック・未存在時は空統計）
        var statsPath = ResolveAppDataFilePath(UsageStatsFileName);
        var store = new CommandUsageStatsStoreService(statsPath);
        _ = store.LoadOrCreateDefault();
        _usageStatsStoreService = store;

        // 3段構え保存の第1段：定期3分タイマー
        _usageStatsFlushTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = CommandUsageStatsStoreService.DefaultSaveInterval
        };
        _usageStatsFlushTimer.Tick += OnUsageStatsFlushTimerTick;
        _usageStatsFlushTimer.Start();
    }

    /// <summary>
    /// ダーティ状態の場合のみ <c>UsageStats.json</c> を安全にフラッシュします。
    /// </summary>
    /// <param name="reason">呼び出し契機（診断ログ用）。</param>
    public void FlushUsageStatsSafe(string reason)
    {
        var store = _usageStatsStoreService;
        if (store is null)
        {
            return;
        }

        var effectiveReason = string.IsNullOrWhiteSpace(reason) ? "Unknown" : reason;

        try
        {
            // 変更ありの場合のみアトミック置換＋1世代バックアップを実行する
            var flushed = store.FlushIfDirty();
            System.Diagnostics.Debug.WriteLine($"[UsageStats] Flush completed ({effectiveReason}): flushed={flushed}");
        } catch (ObjectDisposedException ex)
        {
            // 終了・破棄済みストアへのアクセスは想定内のため分離して記録する
            System.Diagnostics.Debug.WriteLine($"[UsageStats] Flush skipped, store disposed ({effectiveReason}): {ex.Message}");
        } catch (Exception ex)
        {
            // 非表示・終了フローを止めないよう診断出力へ記録する
            System.Diagnostics.Debug.WriteLine($"[UsageStats] Flush failed ({effectiveReason}): {ex.Message}");
        }
    }

    /// <summary>
    /// メインウィンドウが非表示（<c>Hide()</c> 相当）になったタイミングで統計をフラッシュします。
    /// </summary>
    private void OnMainWindowIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // 3段構え保存の第2段：表示状態から非表示へ遷移した時のみ保存
        if (e.OldValue is true && e.NewValue is false)
        {
            FlushUsageStatsSafe("MainWindow.Hide");
        }
    }

    /// <summary>
    /// 3分間隔の定期タイマー発火時に統計をフラッシュします。
    /// </summary>
    private void OnUsageStatsFlushTimerTick(object? sender, EventArgs e)
    {
        // 3段構え保存の第1段：ダーティ時のみディスクへ書き出す
        FlushUsageStatsSafe("PeriodicTimer");
    }

    /// <summary>
    /// 定期タイマーを停止し、ウィンドウ購読とセッション終了購読を解除します。
    /// </summary>
    private void DisposeUsageStatsTimerAndHooksEvents()
    {
        if (_usageStatsFlushTimer is not null)
        {
            _usageStatsFlushTimer.Stop();
            _usageStatsFlushTimer.Tick -= OnUsageStatsFlushTimerTick;
            _usageStatsFlushTimer = null;
        }

        SessionEnding -= OnSessionEnding;

        if (_mainWindow is not null)
        {
            _mainWindow.IsVisibleChanged -= OnMainWindowIsVisibleChanged;
            _mainWindow.Closed -= OnMainWindowClosed;
        }
    }

    /// <summary>
    /// 使用統計ストアを破棄します。
    /// </summary>
    private void DisposeUsageStatsStore()
    {
        var store = _usageStatsStoreService;
        _usageStatsStoreService = null;
        store?.Dispose();
    }

    #endregion
}