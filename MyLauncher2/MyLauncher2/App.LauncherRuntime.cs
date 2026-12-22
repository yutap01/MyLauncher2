using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using MyLauncher2.Models;
using MyLauncher2.Services;
using MyLauncher2.ViewModels;
using MyLauncher2.Views;

namespace MyLauncher2;

/// <summary>
/// ランチャー UI と実行サービスの連携、トレイ常駐連携を担当する部分クラスです。
/// </summary>
public partial class App
{
    private CommandExecutionService? _commandExecutionService;
    private CommandListViewModel? _commandListViewModel;
    private TrayIconService? _trayIconService;

    /// <summary>
    /// コマンド実行と一覧表示のランタイム連携を初期化します。
    /// </summary>
    private void InitializeLauncherRuntime()
    {
        _commandExecutionService = new CommandExecutionService(() => UsageStatsStore);
        _commandListViewModel = new CommandListViewModel(UsageStatsStore);
        RefreshCommandListViewModel();

        var window = EnsureMainWindow();
        BindWindowRuntime(window);

        _trayIconService?.Dispose();
        _trayIconService = new TrayIconService(
            onShowRequested: ShowLauncherSafe,
            onSettingsRequested: OpenSettingsFromTray,
            onExitRequested: RequestApplicationShutdown);
    }

    /// <summary>
    /// メインウィンドウへ ViewModel とイベント連携を適用します。
    /// </summary>
    /// <param name="window">連携対象ウィンドウ。</param>
    private void BindWindowRuntime(MainWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        window.DataContext = _commandListViewModel;
    }

    /// <summary>
    /// 現在のコマンド一覧を ViewModel へ反映します。
    /// </summary>
    private void RefreshCommandListViewModel()
    {
        _commandListViewModel?.SetCommands(GetCommandsSnapshot());
    }

    /// <summary>
    /// ランチャー画面から選択されたコマンドを実行します。
    /// </summary>
    /// <param name="command">実行対象コマンド。</param>
    /// <param name="cancellationToken">キャンセルトークン。</param>
    /// <returns>実行成功時は true。</returns>
    public async Task<bool> ExecuteCommandFromUiAsync(
        LauncherCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var executor = _commandExecutionService;
        if (executor is null)
        {
            return false;
        }

        var succeeded = await executor.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
        if (succeeded)
        {
            Dispatcher.Invoke(RefreshCommandListViewModel);
        }

        return succeeded;
    }

    /// <summary>
    /// ランチャー画面から選択されたサブコマンドを実行します。
    /// </summary>
    /// <param name="subCommand">実行対象サブコマンド。</param>
    /// <param name="cancellationToken">キャンセルトークン。</param>
    /// <returns>実行成功時は true。</returns>
    public Task<bool> ExecuteSubCommandFromUiAsync(
        LauncherSubCommand subCommand,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(subCommand);

        var executor = _commandExecutionService;
        if (executor is null)
        {
            return Task.FromResult(false);
        }

        return executor.ExecuteSubCommandAsync(subCommand, cancellationToken);
    }

    /// <summary>
    /// コマンド本体と使用統計を同時に削除し、一覧を再描画します。
    /// </summary>
    /// <param name="command">削除対象コマンド。</param>
    public void DeleteCommandFromUi(LauncherCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        CommandDeletionHelper.DeleteWithStats(
            command,
            commandId => RemoveCommandAndSave(commandId),
            UsageStatsStore);

        RefreshCommandListViewModel();
    }

    /// <summary>
    /// メイン画面からコマンド一覧・カテゴリ管理画面を開きます。
    /// </summary>
    /// <param name="owner">親ウィンドウ。</param>
    public void OpenCommandManagementFromUi(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        OpenCommandManagementDialog(owner);
    }

    /// <summary>
    /// メイン画面から設定ダイアログを開きます。
    /// </summary>
    /// <param name="owner">親ウィンドウ。</param>
    public void OpenSettingsFromUi(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        OpenSettingsDialog(owner);
    }

    /// <summary>
    /// トレイメニューから設定ダイアログを開きます。
    /// </summary>
    private void OpenSettingsFromTray()
    {
        OpenSettingsDialog(_mainWindow);
    }

    /// <summary>
    /// コマンド一覧・カテゴリ管理画面を表示します。
    /// </summary>
    /// <param name="owner">親ウィンドウ。</param>
    private void OpenCommandManagementDialog(Window? owner)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => OpenCommandManagementDialog(owner));
            return;
        }

        try
        {
            var targetOwner = owner ?? _mainWindow;
            var dialog = new CommandManagementWindow(
                GetCommandsSnapshot,
                DeleteCommandFromUi,
                UsageStatsStore)
            {
                Owner = targetOwner
            };

            if (targetOwner is MainWindow mainWindow)
            {
                mainWindow.SuppressHideOnDeactivate(true);
            }

            try
            {
                dialog.ShowDialog();
            }
            finally
            {
                if (targetOwner is MainWindow ownerMainWindow)
                {
                    ownerMainWindow.SuppressHideOnDeactivate(false);
                }
            }

            RefreshCommandListViewModel();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"管理画面を開けませんでした。{Environment.NewLine}{ex.Message}",
                "MyLauncher2",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// トリガー設定およびキャッシュ操作ダイアログを表示します。
    /// </summary>
    /// <param name="owner">親ウィンドウ。</param>
    private void OpenSettingsDialog(Window? owner)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => OpenSettingsDialog(owner));
            return;
        }

        try
        {
            var targetOwner = owner ?? _mainWindow;
            var dialog = new TriggerSettingsWindow(
                CloneTriggerConfig(ResolveTriggerConfig()),
                ResolveAppDataFilePath(CommandsFileName),
                ResolveAppDataFilePath(TriggersFileName),
                ResolveAppDataFilePath(UsageStatsFileName),
                IconCache.CacheDirectory)
            {
                Owner = targetOwner
            };

            if (targetOwner is MainWindow mainWindow)
            {
                mainWindow.SuppressHideOnDeactivate(true);
            }

            try
            {
                if (dialog.ShowDialog() != true)
                {
                    return;
                }
            }
            finally
            {
                if (targetOwner is MainWindow ownerMainWindow)
                {
                    ownerMainWindow.SuppressHideOnDeactivate(false);
                }
            }

            ApplyTriggerConfig(dialog.TriggerConfig);

            if (dialog.ReloadIconCacheRequested)
            {
                ReloadIconCaches();
            }

            if (dialog.CleanupIconCacheRequested)
            {
                CleanupIconCaches();
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"設定画面を開けませんでした。{Environment.NewLine}{ex.Message}",
                "MyLauncher2",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// トリガー設定を安全に複製します。
    /// </summary>
    /// <param name="source">複製元設定。</param>
    /// <returns>複製後の設定。</returns>
    private static ActionTriggerConfig CloneTriggerConfig(ActionTriggerConfig source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new ActionTriggerConfig
        {
            SchemaVersion = source.SchemaVersion,
            DesktopDoubleClickHook = new DesktopDoubleClickTriggerConfig
            {
                Enabled = source.DesktopDoubleClickHook?.Enabled ?? true,
                TimeoutMs = source.DesktopDoubleClickHook?.TimeoutMs ?? 400
            },
            ChordKeyHook = new ChordKeyTriggerConfig
            {
                Enabled = source.ChordKeyHook?.Enabled ?? true,
                Keys = source.ChordKeyHook?.Keys?.ToList() ?? new List<string>()
            },
            DoubleTapKeyHook = new DoubleTapKeyTriggerConfig
            {
                Enabled = source.DoubleTapKeyHook?.Enabled ?? true,
                Keys = source.DoubleTapKeyHook?.Keys?.ToList() ?? new List<string>()
            },
            SingleKeys = new SingleKeyTriggerConfig
            {
                Enabled = source.SingleKeys?.Enabled ?? true,
                Keys = source.SingleKeys?.Keys?.ToList() ?? new List<string>()
            }
        };
    }

    /// <summary>
    /// アイコンキャッシュをメモリ上で再読込可能な状態へ戻します。
    /// </summary>
    private void ReloadIconCaches()
    {
        IconCache.ClearMemoryCache();
        FallbackIcons.ClearCache();
        RefreshCommandListViewModel();
    }

    /// <summary>
    /// アイコンキャッシュをディスク・メモリ両方から掃除します。
    /// </summary>
    private void CleanupIconCaches()
    {
        ReloadIconCaches();

        var cacheDirectory = IconCache.CacheDirectory;
        if (Directory.Exists(cacheDirectory))
        {
            Directory.Delete(cacheDirectory, recursive: true);
        }
    }

    /// <summary>
    /// アプリケーション終了を要求します。
    /// </summary>
    private void RequestApplicationShutdown()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(RequestApplicationShutdown);
            return;
        }

        _mainWindow?.PrepareForShutdown();
        Shutdown();
    }

    /// <summary>
    /// ランチャー実行・トレイ連携のリソースを解放します。
    /// </summary>
    private void DisposeLauncherRuntime()
    {
        _trayIconService?.Dispose();
        _trayIconService = null;

        _commandExecutionService = null;
        _commandListViewModel = null;
    }
}
