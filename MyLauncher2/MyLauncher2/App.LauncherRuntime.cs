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
    private LauncherViewSettingsStoreService? _launcherViewSettingsStore;
    private LauncherViewSettings _launcherViewSettings = LauncherViewSettings.CreateDefault();

    /// <summary>
    /// コマンド実行と一覧表示のランタイム連携を初期化します。
    /// </summary>
    private void InitializeLauncherRuntime()
    {
        _commandExecutionService = new CommandExecutionService(() => UsageStatsStore);
        _commandListViewModel = new CommandListViewModel(UsageStatsStore);
        InitializeLauncherViewSettings();
        ApplyLauncherViewSettings(_launcherViewSettings, persist: false);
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
    /// コマンド一覧表示設定を読み込みます。
    /// </summary>
    private void InitializeLauncherViewSettings()
    {
        _launcherViewSettingsStore ??= new LauncherViewSettingsStoreService(ResolveAppDataFilePath(LauncherViewSettingsFileName));
        _launcherViewSettings = _launcherViewSettingsStore.LoadOrCreateDefault();
    }

    /// <summary>
    /// コマンド一覧表示設定を ViewModel へ適用し、必要に応じて保存します。
    /// </summary>
    private void ApplyLauncherViewSettings(LauncherViewSettings settings, bool persist)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _launcherViewSettings = CloneLauncherViewSettings(settings);
        _commandListViewModel?.ApplyViewSettings(_launcherViewSettings);

        if (persist)
        {
            _launcherViewSettingsStore ??= new LauncherViewSettingsStoreService(ResolveAppDataFilePath(LauncherViewSettingsFileName));
            _launcherViewSettingsStore.Save(_launcherViewSettings);
        }
    }

    /// <summary>
    /// 表示設定のスナップショットを複製します。
    /// </summary>
    private static LauncherViewSettings CloneLauncherViewSettings(LauncherViewSettings source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new LauncherViewSettings
        {
            SchemaVersion = Math.Max(1, source.SchemaVersion),
            ShowCommandTypeColumn = source.ShowCommandTypeColumn,
            ShowUsageCountColumn = source.ShowUsageCountColumn,
            ShowLastUsedAtColumn = source.ShowLastUsedAtColumn
        };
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
    /// ランチャー画面に表示する固定サブコマンド一覧を取得します。
    /// </summary>
    /// <param name="command">対象コマンド。</param>
    public IReadOnlyList<LauncherSubCommandDefinition> GetFixedSubCommandsForUi(LauncherCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return LauncherSubCommandCatalog.GetForCommand(command);
    }

    /// <summary>
    /// ランチャー画面から選択された固定サブコマンドを実行します。
    /// </summary>
    /// <param name="command">親コマンド。</param>
    /// <param name="action">実行対象サブコマンド種別。</param>
    /// <param name="cancellationToken">キャンセルトークン。</param>
    /// <returns>実行成功時は true。</returns>
    public Task<bool> ExecuteSubCommandFromUiAsync(
        LauncherCommand command,
        LauncherSubCommandAction action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var executor = _commandExecutionService;
        if (executor is null)
        {
            return Task.FromResult(false);
        }

        return executor.ExecuteSubCommandAsync(command, action, cancellationToken);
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
    /// メイン画面または管理画面からコマンド編集ダイアログを開きます。
    /// </summary>
    /// <param name="owner">親ウィンドウ。</param>
    /// <param name="editingCommand">編集対象。<c>null</c> の場合は新規追加。</param>
    /// <returns>保存が実行された場合は <c>true</c>。</returns>
    public bool OpenCommandEditorFromUi(Window owner, LauncherCommand? editingCommand)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return OpenCommandEditorDialog(owner, editingCommand);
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
                GetMajorCategoriesSnapshot,
                GetMinorCategoriesSnapshot,
                OpenCommandEditorFromUi,
                AddMajorCategoryAndSave,
                AddMinorCategoryAndSave,
                UpdateMajorCategoryAndSave,
                UpdateMinorCategoryAndSave,
                RemoveMajorCategoryAndSave,
                RemoveMinorCategoryAndSave,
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
    /// コマンド登録・編集ダイアログを表示します。
    /// </summary>
    /// <param name="owner">親ウィンドウ。</param>
    /// <param name="editingCommand">編集対象。<c>null</c> の場合は新規追加。</param>
    /// <returns>保存が実行された場合は <c>true</c>。</returns>
    private bool OpenCommandEditorDialog(Window? owner, LauncherCommand? editingCommand)
    {
        if (!Dispatcher.CheckAccess())
        {
            return Dispatcher.Invoke(() => OpenCommandEditorDialog(owner, editingCommand));
        }

        try
        {
            var targetOwner = owner ?? _mainWindow;
            var dialog = new CommandEditorWindow(
                editingCommand,
                BuildCommandEditorCategories())
            {
                Owner = targetOwner
            };

            if (dialog.ShowDialog() != true || dialog.SavedCommand is null)
            {
                return false;
            }

            var savedCommand = dialog.SavedCommand;
            if (editingCommand is null)
            {
                AddCommandAndSave(savedCommand);
                return true;
            }

            return UpdateCommandAndSave(savedCommand);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"コマンド編集画面を開けませんでした。{Environment.NewLine}{ex.Message}",
                "MyLauncher2",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }
    }

    /// <summary>
    /// コマンド編集ダイアログ向けカテゴリ候補を構築します。
    /// </summary>
    private IReadOnlyList<CommandEditorWindow.CategoryMajorOption> BuildCommandEditorCategories()
    {
        var majorBuilder = new Dictionary<string, CategoryBuildBucket>(StringComparer.OrdinalIgnoreCase);

        foreach (var major in GetMajorCategoriesSnapshot())
        {
            var key = ResolveCategoryKey(major.Id, major.Name);
            if (!majorBuilder.TryGetValue(key, out var bucket))
            {
                bucket = new CategoryBuildBucket(major.Id, major.Name);
                majorBuilder[key] = bucket;
            }
        }

        foreach (var minor in GetMinorCategoriesSnapshot())
        {
            var major = majorBuilder.Values.FirstOrDefault(item => string.Equals(item.Id, minor.MajorCategoryId, StringComparison.OrdinalIgnoreCase));
            if (major is null)
            {
                continue;
            }

            major.AddMinor(minor.Id, minor.Name);
        }

        foreach (var command in GetCommandsSnapshot())
        {
            var majorName = command.MajorCategoryName;
            if (string.IsNullOrWhiteSpace(majorName))
            {
                continue;
            }

            var key = ResolveCategoryKey(command.MajorCategoryId, majorName);
            if (!majorBuilder.TryGetValue(key, out var bucket))
            {
                bucket = new CategoryBuildBucket(
                    string.IsNullOrWhiteSpace(command.MajorCategoryId) ? NormalizeRuntimeCategoryId("maj", majorName) : command.MajorCategoryId!,
                    majorName);
                majorBuilder[key] = bucket;
            }

            for (var index = 0; index < command.MinorCategoryNames.Count; index++)
            {
                var minorName = command.MinorCategoryNames[index];
                if (string.IsNullOrWhiteSpace(minorName))
                {
                    continue;
                }

                var minorId = index < command.MinorCategoryIds.Count && !string.IsNullOrWhiteSpace(command.MinorCategoryIds[index])
                    ? command.MinorCategoryIds[index]
                    : NormalizeRuntimeCategoryId("min", $"{majorName}-{minorName}");

                bucket.AddMinor(minorId, minorName);
            }
        }

        return majorBuilder.Values
            .OrderBy(bucket => bucket.Name, StringComparer.CurrentCulture)
            .Select(bucket => new CommandEditorWindow.CategoryMajorOption(
                bucket.Id,
                bucket.Name,
                bucket.Minors
                    .OrderBy(minor => minor.Value, StringComparer.CurrentCulture)
                    .Select(minor => new CommandEditorWindow.CategoryMinorOption(minor.Key, minor.Value))
                    .ToList()))
            .ToList();
    }

    /// <summary>
    /// カテゴリ識別子と表示名から辞書キーを構築します。
    /// </summary>
    private static string ResolveCategoryKey(string? categoryId, string categoryName)
    {
        return !string.IsNullOrWhiteSpace(categoryId)
            ? categoryId
            : NormalizeRuntimeCategoryId("maj", categoryName);
    }

    /// <summary>
    /// 表示名から保存用カテゴリ ID を生成します。
    /// </summary>
    private static string NormalizeRuntimeCategoryId(string prefix, string rawName)
    {
        var sanitized = new string(rawName
            .Trim()
            .ToLowerInvariant()
            .Where(character => char.IsAsciiLetterOrDigit(character) || character == '-')
            .ToArray());

        if (string.IsNullOrWhiteSpace(sanitized))
        {
            sanitized = Guid.NewGuid().ToString("N")[..8];
        }

        return $"{prefix}-{sanitized}";
    }

    /// <summary>
    /// カテゴリ候補構築時に利用する可変バケット。
    /// </summary>
    private sealed class CategoryBuildBucket
    {
        public CategoryBuildBucket(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }

        public string Name { get; }

        public Dictionary<string, string> Minors { get; } = new(StringComparer.OrdinalIgnoreCase);

        public void AddMinor(string id, string name)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            Minors.TryAdd(id, name);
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
                CloneLauncherViewSettings(_launcherViewSettings),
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
            ApplyLauncherViewSettings(dialog.ViewSettings, persist: true);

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
