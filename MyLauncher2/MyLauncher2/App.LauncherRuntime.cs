using System;
using System.Diagnostics;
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
            onSettingsRequested: OpenTriggerConfigFile,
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
    /// トリガー設定ファイルを既定アプリで開きます。
    /// </summary>
    private void OpenTriggerConfigFile()
    {
        try
        {
            var configPath = ResolveAppDataFilePath(TriggersFileName);
            _triggerStoreService ??= new TriggerStoreService(configPath);

            var config = ResolveTriggerConfig();
            _triggerStoreService.Save(config);

            var info = new ProcessStartInfo
            {
                FileName = configPath,
                UseShellExecute = true
            };
            Process.Start(info);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"設定ファイルを開けませんでした。{Environment.NewLine}{ex.Message}",
                "MyLauncher2",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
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
