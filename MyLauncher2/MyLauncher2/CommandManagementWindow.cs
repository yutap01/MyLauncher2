using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MyLauncher2.Models;
using MyLauncher2.Services;

namespace MyLauncher2.Views;

/// <summary>
/// コマンド一覧とカテゴリ整合を確認・管理する画面。
/// </summary>
public sealed class CommandManagementWindow : Window
{
    private const string CategoryKeyAll = "ALL";
    private const string CategoryKeyUnclassified = "UNCAT";

    private readonly Func<IReadOnlyList<LauncherCommand>> _snapshotProvider;
    private readonly Func<IReadOnlyList<CommandMajorCategory>> _majorCategorySnapshotProvider;
    private readonly Func<IReadOnlyList<CommandMinorCategory>> _minorCategorySnapshotProvider;
    private readonly Func<Window, LauncherCommand?, bool> _openEditorAction;
    private readonly Func<string, bool> _addMajorCategoryAction;
    private readonly Func<string, string, bool> _addMinorCategoryAction;
    private readonly Func<string, string, bool> _updateMajorCategoryAction;
    private readonly Func<string, string, bool> _updateMinorCategoryAction;
    private readonly Func<string, bool> _removeMajorCategoryAction;
    private readonly Func<string, bool> _removeMinorCategoryAction;
    private readonly Action<LauncherCommand> _deleteAction;
    private readonly CommandUsageStatsStoreService? _usageStatsStore;

    private readonly ObservableCollection<CategoryNode> _categories = new();
    private readonly ObservableCollection<CommandRow> _rows = new();

    private readonly List<LauncherCommand> _allCommands = new();
    private readonly List<CommandMajorCategory> _allMajorCategories = new();
    private readonly List<CommandMinorCategory> _allMinorCategories = new();

    private readonly System.Windows.Controls.ListBox _categoryListBox;
    private readonly System.Windows.Controls.TextBox _searchTextBox;
    private readonly System.Windows.Controls.CheckBox _unclassifiedOnlyCheckBox;
    private readonly System.Windows.Controls.ComboBox _sortComboBox;
    private readonly System.Windows.Controls.DataGrid _dataGrid;
    private readonly System.Windows.Controls.TextBlock _selectionTextBlock;

    /// <summary>
    /// コマンド一覧・カテゴリ管理画面を初期化する。
    /// </summary>
    public CommandManagementWindow(
        Func<IReadOnlyList<LauncherCommand>> snapshotProvider,
        Func<IReadOnlyList<CommandMajorCategory>> majorCategorySnapshotProvider,
        Func<IReadOnlyList<CommandMinorCategory>> minorCategorySnapshotProvider,
        Func<Window, LauncherCommand?, bool> openEditorAction,
        Func<string, bool> addMajorCategoryAction,
        Func<string, string, bool> addMinorCategoryAction,
        Func<string, string, bool> updateMajorCategoryAction,
        Func<string, string, bool> updateMinorCategoryAction,
        Func<string, bool> removeMajorCategoryAction,
        Func<string, bool> removeMinorCategoryAction,
        Action<LauncherCommand> deleteAction,
        CommandUsageStatsStoreService? usageStatsStore)
    {
        _snapshotProvider = snapshotProvider ?? throw new ArgumentNullException(nameof(snapshotProvider));
        _majorCategorySnapshotProvider = majorCategorySnapshotProvider ?? throw new ArgumentNullException(nameof(majorCategorySnapshotProvider));
        _minorCategorySnapshotProvider = minorCategorySnapshotProvider ?? throw new ArgumentNullException(nameof(minorCategorySnapshotProvider));
        _openEditorAction = openEditorAction ?? throw new ArgumentNullException(nameof(openEditorAction));
        _addMajorCategoryAction = addMajorCategoryAction ?? throw new ArgumentNullException(nameof(addMajorCategoryAction));
        _addMinorCategoryAction = addMinorCategoryAction ?? throw new ArgumentNullException(nameof(addMinorCategoryAction));
        _updateMajorCategoryAction = updateMajorCategoryAction ?? throw new ArgumentNullException(nameof(updateMajorCategoryAction));
        _updateMinorCategoryAction = updateMinorCategoryAction ?? throw new ArgumentNullException(nameof(updateMinorCategoryAction));
        _removeMajorCategoryAction = removeMajorCategoryAction ?? throw new ArgumentNullException(nameof(removeMajorCategoryAction));
        _removeMinorCategoryAction = removeMinorCategoryAction ?? throw new ArgumentNullException(nameof(removeMinorCategoryAction));
        _deleteAction = deleteAction ?? throw new ArgumentNullException(nameof(deleteAction));
        _usageStatsStore = usageStatsStore;

        Title = "コマンド一覧・カテゴリ管理";
        Width = 1080;
        Height = 680;
        MinWidth = 920;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResizeWithGrip;

        var root = new System.Windows.Controls.Grid { Margin = new Thickness(12) };
        root.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(250) });
        root.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(12) });
        root.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Content = root;

        var leftPanel = new System.Windows.Controls.Grid();
        leftPanel.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        leftPanel.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        leftPanel.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        System.Windows.Controls.Grid.SetColumn(leftPanel, 0);
        root.Children.Add(leftPanel);

        leftPanel.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = "カテゴリ階層",
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 6)
        });

        _categoryListBox = new System.Windows.Controls.ListBox
        {
            ItemsSource = _categories,
            DisplayMemberPath = nameof(CategoryNode.Label),
            Margin = new Thickness(0, 0, 0, 8)
        };
        _categoryListBox.SelectionChanged += (_, _) => ApplyFilter();
        System.Windows.Controls.Grid.SetRow(_categoryListBox, 1);
        leftPanel.Children.Add(_categoryListBox);

        var categoryFooter = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        var addMajorButton = new System.Windows.Controls.Button
        {
            Content = "+ 大分類",
            MinWidth = 90
        };
        addMajorButton.Click += (_, _) => AddMajorCategory();
        categoryFooter.Children.Add(addMajorButton);

        var addMinorButton = new System.Windows.Controls.Button
        {
            Content = "+ 小分類",
            MinWidth = 90,
            Margin = new Thickness(8, 0, 0, 0)
        };
        addMinorButton.Click += (_, _) => AddMinorCategory();
        categoryFooter.Children.Add(addMinorButton);

        var editCategoryButton = new System.Windows.Controls.Button
        {
            Content = "カテゴリ編集",
            MinWidth = 96,
            Margin = new Thickness(8, 0, 0, 0)
        };
        editCategoryButton.Click += (_, _) => EditSelectedCategory();
        categoryFooter.Children.Add(editCategoryButton);

        var removeCategoryButton = new System.Windows.Controls.Button
        {
            Content = "カテゴリ削除",
            MinWidth = 96,
            Margin = new Thickness(8, 0, 0, 0)
        };
        removeCategoryButton.Click += (_, _) => RemoveSelectedCategory();
        categoryFooter.Children.Add(removeCategoryButton);
        System.Windows.Controls.Grid.SetRow(categoryFooter, 2);
        leftPanel.Children.Add(categoryFooter);

        var rightPanel = new System.Windows.Controls.Grid();
        rightPanel.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        rightPanel.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        rightPanel.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        rightPanel.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        System.Windows.Controls.Grid.SetColumn(rightPanel, 2);
        root.Children.Add(rightPanel);

        var toolbar = new System.Windows.Controls.Grid { Margin = new Thickness(0, 0, 0, 8) };
        toolbar.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(260) });
        toolbar.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });
        toolbar.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(170) });
        toolbar.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });
        toolbar.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });
        toolbar.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });
        rightPanel.Children.Add(toolbar);

        _searchTextBox = new System.Windows.Controls.TextBox
        {
            Margin = new Thickness(0, 0, 8, 0),
            ToolTip = "タイトル・種別・ターゲットで検索"
        };
        _searchTextBox.TextChanged += (_, _) => ApplyFilter();
        System.Windows.Controls.Grid.SetColumn(_searchTextBox, 0);
        toolbar.Children.Add(_searchTextBox);

        _unclassifiedOnlyCheckBox = new System.Windows.Controls.CheckBox
        {
            Content = "未分類のみ",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };
        _unclassifiedOnlyCheckBox.Checked += (_, _) => ApplyFilter();
        _unclassifiedOnlyCheckBox.Unchecked += (_, _) => ApplyFilter();
        System.Windows.Controls.Grid.SetColumn(_unclassifiedOnlyCheckBox, 1);
        toolbar.Children.Add(_unclassifiedOnlyCheckBox);

        _sortComboBox = new System.Windows.Controls.ComboBox
        {
            Margin = new Thickness(0, 0, 12, 0),
            ItemsSource = new[] { "実行回数", "最終実行", "タイトル" },
            SelectedIndex = 0
        };
        _sortComboBox.SelectionChanged += (_, _) => ApplyFilter();
        System.Windows.Controls.Grid.SetColumn(_sortComboBox, 2);
        toolbar.Children.Add(_sortComboBox);

        var addButton = new System.Windows.Controls.Button
        {
            Content = "+ 新規追加",
            MinWidth = 96,
            Margin = new Thickness(0, 0, 8, 0)
        };
        addButton.Click += (_, _) => AddCommand();
        System.Windows.Controls.Grid.SetColumn(addButton, 3);
        toolbar.Children.Add(addButton);

        var editButton = new System.Windows.Controls.Button
        {
            Content = "編集...",
            MinWidth = 80,
            Margin = new Thickness(0, 0, 8, 0)
        };
        editButton.Click += (_, _) => EditSelectedCommand();
        System.Windows.Controls.Grid.SetColumn(editButton, 4);
        toolbar.Children.Add(editButton);

        var refreshButton = new System.Windows.Controls.Button
        {
            Content = "再読込",
            MinWidth = 80
        };
        refreshButton.Click += (_, _) => ReloadData();
        System.Windows.Controls.Grid.SetColumn(refreshButton, 5);
        toolbar.Children.Add(refreshButton);

        _selectionTextBlock = new System.Windows.Controls.TextBlock
        {
            Opacity = 0.75,
            Margin = new Thickness(0, 0, 0, 8)
        };
        System.Windows.Controls.Grid.SetRow(_selectionTextBlock, 1);
        rightPanel.Children.Add(_selectionTextBlock);

        _dataGrid = new System.Windows.Controls.DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            SelectionMode = System.Windows.Controls.DataGridSelectionMode.Single,
            ItemsSource = _rows
        };
        _dataGrid.Columns.Add(new System.Windows.Controls.DataGridTextColumn { Header = "タイトル", Binding = new System.Windows.Data.Binding(nameof(CommandRow.Title)), Width = new System.Windows.Controls.DataGridLength(2, System.Windows.Controls.DataGridLengthUnitType.Star) });
        _dataGrid.Columns.Add(new System.Windows.Controls.DataGridTextColumn { Header = "種別", Binding = new System.Windows.Data.Binding(nameof(CommandRow.Kind)), Width = new System.Windows.Controls.DataGridLength(1, System.Windows.Controls.DataGridLengthUnitType.Auto) });
        _dataGrid.Columns.Add(new System.Windows.Controls.DataGridTextColumn { Header = "コード", Binding = new System.Windows.Data.Binding(nameof(CommandRow.Code)), Width = new System.Windows.Controls.DataGridLength(1, System.Windows.Controls.DataGridLengthUnitType.Auto) });
        _dataGrid.Columns.Add(new System.Windows.Controls.DataGridTextColumn { Header = "所属", Binding = new System.Windows.Data.Binding(nameof(CommandRow.CategorySummary)), Width = new System.Windows.Controls.DataGridLength(2, System.Windows.Controls.DataGridLengthUnitType.Star) });
        _dataGrid.Columns.Add(new System.Windows.Controls.DataGridTextColumn { Header = "回数", Binding = new System.Windows.Data.Binding(nameof(CommandRow.UsageCount)), Width = new System.Windows.Controls.DataGridLength(1, System.Windows.Controls.DataGridLengthUnitType.Auto) });
        _dataGrid.MouseDoubleClick += (_, _) => EditSelectedCommand();
        System.Windows.Controls.Grid.SetRow(_dataGrid, 2);
        rightPanel.Children.Add(_dataGrid);

        var footerButtons = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0)
        };

        var deleteButton = new System.Windows.Controls.Button
        {
            Content = "削除（統計も同時掃除）",
            MinWidth = 180,
            Margin = new Thickness(0, 0, 8, 0)
        };
        deleteButton.Click += (_, _) => DeleteSelectedCommand();
        footerButtons.Children.Add(deleteButton);

        var closeButton = new System.Windows.Controls.Button
        {
            Content = "閉じる",
            MinWidth = 90,
            IsCancel = true
        };
        footerButtons.Children.Add(closeButton);

        System.Windows.Controls.Grid.SetRow(footerButtons, 3);
        rightPanel.Children.Add(footerButtons);

        ReloadData();
    }

    private void ReloadData()
    {
        _allCommands.Clear();
        _allCommands.AddRange(_snapshotProvider().Where(command => command is not null));

        _allMajorCategories.Clear();
        _allMajorCategories.AddRange(_majorCategorySnapshotProvider().Where(category => category is not null));

        _allMinorCategories.Clear();
        _allMinorCategories.AddRange(_minorCategorySnapshotProvider().Where(category => category is not null));

        RebuildCategories();
        ApplyFilter();
    }

    private void RebuildCategories()
    {
        var previousKey = (_categoryListBox.SelectedItem as CategoryNode)?.Key ?? CategoryKeyAll;

        _categories.Clear();
        _categories.Add(new CategoryNode(CategoryKeyAll, $"・すべて ({_allCommands.Count})"));

        var majorCandidates = _allMajorCategories
            .Where(item => !string.IsNullOrWhiteSpace(item.Id) && !string.IsNullOrWhiteSpace(item.Name))
            .ToDictionary(item => item.Id, item => item.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var command in _allCommands)
        {
            if (!string.IsNullOrWhiteSpace(command.MajorCategoryId) && !string.IsNullOrWhiteSpace(command.MajorCategoryName))
            {
                majorCandidates.TryAdd(command.MajorCategoryId, command.MajorCategoryName);
            }
        }

        var sortedMajors = majorCandidates
            .OrderBy(item => item.Value, StringComparer.CurrentCulture)
            .ToList();

        foreach (var major in sortedMajors)
        {
            var majorCount = _allCommands.Count(command => string.Equals(command.MajorCategoryId, major.Key, StringComparison.OrdinalIgnoreCase)
                || string.Equals(command.MajorCategoryName, major.Value, StringComparison.CurrentCulture));

            _categories.Add(new CategoryNode($"MAJID:{major.Key}", $"・{major.Value} ({majorCount})"));

            var minorCandidates = _allMinorCategories
                .Where(item => string.Equals(item.MajorCategoryId, major.Key, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(item.Id)
                    && !string.IsNullOrWhiteSpace(item.Name))
                .ToDictionary(item => item.Id, item => item.Name, StringComparer.OrdinalIgnoreCase);

            foreach (var command in _allCommands.Where(command => string.Equals(command.MajorCategoryId, major.Key, StringComparison.OrdinalIgnoreCase)
                || string.Equals(command.MajorCategoryName, major.Value, StringComparison.CurrentCulture)))
            {
                for (var index = 0; index < command.MinorCategoryNames.Count; index++)
                {
                    var minorName = command.MinorCategoryNames[index];
                    if (string.IsNullOrWhiteSpace(minorName))
                    {
                        continue;
                    }

                    var minorId = index < command.MinorCategoryIds.Count && !string.IsNullOrWhiteSpace(command.MinorCategoryIds[index])
                        ? command.MinorCategoryIds[index]
                        : $"name:{minorName}";
                    minorCandidates.TryAdd(minorId, minorName);
                }
            }

            foreach (var minor in minorCandidates.OrderBy(item => item.Value, StringComparer.CurrentCulture))
            {
                var minorCount = _allCommands.Count(command => command.MinorCategoryIds.Any(id => string.Equals(id, minor.Key, StringComparison.OrdinalIgnoreCase))
                    || command.MinorCategoryNames.Any(name => string.Equals(name, minor.Value, StringComparison.CurrentCulture)));

                _categories.Add(new CategoryNode($"MINID:{major.Key}:{minor.Key}", $"  └ {minor.Value} ({minorCount})"));
            }
        }

        var unclassifiedCount = _allCommands.Count(command => command.MinorCategoryNames.Count == 0);
        _categories.Add(new CategoryNode(CategoryKeyUnclassified, $"・未分類 ({unclassifiedCount})"));

        var restored = _categories.FirstOrDefault(item => string.Equals(item.Key, previousKey, StringComparison.Ordinal))
            ?? _categories.First();
        _categoryListBox.SelectedItem = restored;
    }

    private void ApplyFilter()
    {
        var categoryKey = (_categoryListBox.SelectedItem as CategoryNode)?.Key ?? CategoryKeyAll;
        var keyword = (_searchTextBox.Text ?? string.Empty).Trim();
        var unclassifiedOnly = _unclassifiedOnlyCheckBox.IsChecked == true;
        var sortMode = (_sortComboBox.SelectedItem as string) ?? "実行回数";

        var filtered = _allCommands.Where(command => MatchesCategory(command, categoryKey));

        if (unclassifiedOnly)
        {
            filtered = filtered.Where(command => command.MinorCategoryNames.Count == 0);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            filtered = filtered.Where(command =>
                ContainsIgnoreCase(command.Title, keyword)
                || ContainsIgnoreCase(command.Target, keyword)
                || ContainsIgnoreCase(command.Kind.ToString(), keyword));
        }

        var ordered = sortMode switch
        {
            "タイトル" => filtered
                .OrderBy(command => command.Title, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(command => command.Id, StringComparer.OrdinalIgnoreCase),

            "最終実行" => filtered
                .OrderByDescending(command => _usageStatsStore?.GetLastUsedAt(command.Id) ?? command.LastUsedAt ?? DateTimeOffset.MinValue)
                .ThenBy(command => command.Title, StringComparer.CurrentCultureIgnoreCase),

            _ => filtered
                .OrderByDescending(command => _usageStatsStore?.GetUsageCount(command.Id) ?? command.UsageCount)
                .ThenBy(command => command.Title, StringComparer.CurrentCultureIgnoreCase)
        };

        _rows.Clear();

        var list = ordered.ToList();
        for (var index = 0; index < list.Count; index++)
        {
            var command = list[index];
            _rows.Add(new CommandRow(
                command,
                code: BuildEntryCode(index),
                usageCount: _usageStatsStore?.GetUsageCount(command.Id) ?? command.UsageCount,
                categorySummary: BuildCategorySummary(command)));
        }

        _selectionTextBlock.Text = $"表示件数: {_rows.Count} 件";
    }

    private void AddCommand()
    {
        var saved = _openEditorAction(this, null);
        if (saved)
        {
            ReloadData();
        }
    }

    private void EditSelectedCommand()
    {
        if (_dataGrid.SelectedItem is not CommandRow selectedRow)
        {
            return;
        }

        var saved = _openEditorAction(this, selectedRow.Command);
        if (saved)
        {
            ReloadData();
        }
    }

    private void AddMajorCategory()
    {
        var name = PromptCategoryName("大分類を追加", "大分類名");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        if (!_addMajorCategoryAction(name))
        {
            System.Windows.MessageBox.Show(
                "大分類を追加できませんでした。既存名との重複を確認してください。",
                "MyLauncher2",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            return;
        }

        ReloadData();
    }

    private void AddMinorCategory()
    {
        var selectedCategory = _categoryListBox.SelectedItem as CategoryNode;
        var majorId = ResolveSelectedMajorCategoryId(selectedCategory?.Key);
        if (string.IsNullOrWhiteSpace(majorId))
        {
            System.Windows.MessageBox.Show(
                "先に追加先の大分類を選択してください。",
                "MyLauncher2",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
            return;
        }

        var name = PromptCategoryName("小分類を追加", "小分類名");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        if (!_addMinorCategoryAction(majorId, name))
        {
            System.Windows.MessageBox.Show(
                "小分類を追加できませんでした。既存名との重複を確認してください。",
                "MyLauncher2",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            return;
        }

        ReloadData();
    }

    private void EditSelectedCategory()
    {
        var selectedCategory = _categoryListBox.SelectedItem as CategoryNode;
        if (selectedCategory is null)
        {
            return;
        }

        var majorId = ResolveSelectedMajorCategoryId(selectedCategory.Key);
        var minorId = ResolveSelectedMinorCategoryId(selectedCategory.Key);

        if (!string.IsNullOrWhiteSpace(minorId))
        {
            var currentName = ResolveMinorCategoryName(minorId) ?? string.Empty;
            var name = PromptCategoryName("小分類を編集", "小分類名", currentName);
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            if (!_updateMinorCategoryAction(minorId, name))
            {
                System.Windows.MessageBox.Show(
                    "小分類を更新できませんでした。既存名との重複を確認してください。",
                    "MyLauncher2",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            ReloadData();
            return;
        }

        if (!string.IsNullOrWhiteSpace(majorId))
        {
            var currentName = ResolveMajorCategoryName(majorId) ?? string.Empty;
            var name = PromptCategoryName("大分類を編集", "大分類名", currentName);
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            if (!_updateMajorCategoryAction(majorId, name))
            {
                System.Windows.MessageBox.Show(
                    "大分類を更新できませんでした。既存名との重複を確認してください。",
                    "MyLauncher2",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            ReloadData();
            return;
        }

        System.Windows.MessageBox.Show(
            "編集対象のカテゴリを選択してください。",
            "MyLauncher2",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);
    }

    private void RemoveSelectedCategory()
    {
        var selectedCategory = _categoryListBox.SelectedItem as CategoryNode;
        if (selectedCategory is null)
        {
            return;
        }

        var majorId = ResolveSelectedMajorCategoryId(selectedCategory.Key);
        var minorId = ResolveSelectedMinorCategoryId(selectedCategory.Key);

        if (!string.IsNullOrWhiteSpace(minorId))
        {
            var result = System.Windows.MessageBox.Show(
                "選択した小分類を削除します。関連するコマンドの割り当ても解除されます。よろしいですか？",
                "MyLauncher2",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning,
                System.Windows.MessageBoxResult.No);
            if (result != System.Windows.MessageBoxResult.Yes)
            {
                return;
            }

            if (!_removeMinorCategoryAction(minorId))
            {
                System.Windows.MessageBox.Show(
                    "小分類を削除できませんでした。",
                    "MyLauncher2",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            ReloadData();
            return;
        }

        if (!string.IsNullOrWhiteSpace(majorId))
        {
            var result = System.Windows.MessageBox.Show(
                "選択した大分類を削除します。配下小分類と関連するコマンド割り当ても解除されます。よろしいですか？",
                "MyLauncher2",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning,
                System.Windows.MessageBoxResult.No);
            if (result != System.Windows.MessageBoxResult.Yes)
            {
                return;
            }

            if (!_removeMajorCategoryAction(majorId))
            {
                System.Windows.MessageBox.Show(
                    "大分類を削除できませんでした。",
                    "MyLauncher2",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            ReloadData();
            return;
        }

        System.Windows.MessageBox.Show(
            "削除対象のカテゴリを選択してください。",
            "MyLauncher2",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);
    }

    private static string? ResolveSelectedMajorCategoryId(string? categoryKey)
    {
        if (string.IsNullOrWhiteSpace(categoryKey))
        {
            return null;
        }

        if (categoryKey.StartsWith("MAJID:", StringComparison.Ordinal))
        {
            return categoryKey[6..];
        }

        if (categoryKey.StartsWith("MINID:", StringComparison.Ordinal))
        {
            var parts = categoryKey.Split(':', 3);
            return parts.Length >= 2 ? parts[1] : null;
        }

        return null;
    }

    private static string? ResolveSelectedMinorCategoryId(string? categoryKey)
    {
        if (string.IsNullOrWhiteSpace(categoryKey) || !categoryKey.StartsWith("MINID:", StringComparison.Ordinal))
        {
            return null;
        }

        var parts = categoryKey.Split(':', 3);
        return parts.Length == 3 ? parts[2] : null;
    }

    private string? ResolveMajorCategoryName(string majorId)
    {
        return _allMajorCategories.FirstOrDefault(item => string.Equals(item.Id, majorId, StringComparison.OrdinalIgnoreCase))?.Name;
    }

    private string? ResolveMinorCategoryName(string minorId)
    {
        return _allMinorCategories.FirstOrDefault(item => string.Equals(item.Id, minorId, StringComparison.OrdinalIgnoreCase))?.Name;
    }

    private static string? PromptCategoryName(string title, string label, string? initialValue = null)
    {
        var dialog = new SimpleTextInputWindow(title, label, initialValue);
        return dialog.ShowDialog() == true ? dialog.InputText?.Trim() : null;
    }

    private void DeleteSelectedCommand()
    {
        if (_dataGrid.SelectedItem is not CommandRow selectedRow)
        {
            return;
        }

        var command = selectedRow.Command;
        var result = System.Windows.MessageBox.Show(
            $"『{command.Title}』を削除します。使用統計も同時に掃除します。よろしいですか？",
            "MyLauncher2",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning,
            System.Windows.MessageBoxResult.No);

        if (result != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

        _deleteAction(command);
        ReloadData();
    }

    private static bool MatchesCategory(LauncherCommand command, string categoryKey)
    {
        if (string.Equals(categoryKey, CategoryKeyAll, StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(categoryKey, CategoryKeyUnclassified, StringComparison.Ordinal))
        {
            return command.MinorCategoryNames.Count == 0;
        }

        if (categoryKey.StartsWith("MAJID:", StringComparison.Ordinal))
        {
            var majorId = categoryKey[6..];
            return string.Equals(command.MajorCategoryId, majorId, StringComparison.OrdinalIgnoreCase);
        }

        if (categoryKey.StartsWith("MINID:", StringComparison.Ordinal))
        {
            var parts = categoryKey.Split(':', 3);
            if (parts.Length < 3)
            {
                return true;
            }

            var majorId = parts[1];
            var minorId = parts[2];

            if (!string.Equals(command.MajorCategoryId, majorId, StringComparison.OrdinalIgnoreCase)
                && !command.MinorCategoryIds.Any(id => string.Equals(id, minorId, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            var resolvedMinorName = minorId.StartsWith("name:", StringComparison.Ordinal)
                ? minorId[5..]
                : null;

            return command.MinorCategoryIds.Any(id => string.Equals(id, minorId, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrWhiteSpace(resolvedMinorName)
                    && command.MinorCategoryNames.Any(name => string.Equals(name, resolvedMinorName, StringComparison.CurrentCulture)));
        }

        return true;
    }

    private static bool ContainsIgnoreCase(string? source, string keyword)
    {
        return !string.IsNullOrWhiteSpace(source)
            && source.Contains(keyword, StringComparison.CurrentCultureIgnoreCase);
    }

    private static string BuildCategorySummary(LauncherCommand command)
    {
        if (command.MinorCategoryNames.Count == 0)
        {
            return "0件（未分類）";
        }

        return $"{command.MinorCategoryNames.Count}件 ({string.Join(", ", command.MinorCategoryNames)})";
    }

    private static string BuildEntryCode(int index)
    {
        var normalizedIndex = Math.Clamp(index, 0, (26 * 26) - 1);
        var major = normalizedIndex / 26;
        var minor = normalizedIndex % 26;
        return string.Concat((char)('A' + major), (char)('A' + minor));
    }

    private sealed class SimpleTextInputWindow : Window
    {
        private readonly System.Windows.Controls.TextBox _textBox;

        public SimpleTextInputWindow(string title, string label, string? initialValue)
        {
            Title = title;
            Width = 420;
            Height = 180;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var root = new System.Windows.Controls.Grid { Margin = new Thickness(12) };
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            Content = root;

            root.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = label,
                Margin = new Thickness(0, 0, 0, 6)
            });

            _textBox = new System.Windows.Controls.TextBox
            {
                Text = initialValue ?? string.Empty
            };
            System.Windows.Controls.Grid.SetRow(_textBox, 1);
            root.Children.Add(_textBox);

            var buttons = new System.Windows.Controls.StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0)
            };
            var cancel = new System.Windows.Controls.Button
            {
                Content = "キャンセル",
                MinWidth = 90,
                IsCancel = true,
                Margin = new Thickness(0, 0, 8, 0)
            };
            buttons.Children.Add(cancel);
            var save = new System.Windows.Controls.Button
            {
                Content = "保存",
                MinWidth = 90,
                IsDefault = true
            };
            save.Click += (_, _) => Save();

            Loaded += (_, _) =>
            {
                _textBox.Focus();
                _textBox.SelectAll();
            };
            buttons.Children.Add(save);
            System.Windows.Controls.Grid.SetRow(buttons, 2);
            root.Children.Add(buttons);
        }

        public string InputText { get; private set; } = string.Empty;

        private void Save()
        {
            var value = (_textBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(value))
            {
                System.Windows.MessageBox.Show(
                    "名称を入力してください。",
                    "MyLauncher2",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                _textBox.Focus();
                return;
            }

            InputText = value;
            DialogResult = true;
        }
    }

    private sealed record CategoryNode(string Key, string Label);

    private sealed class CommandRow
    {
        public CommandRow(LauncherCommand command, string code, long usageCount, string categorySummary)
        {
            Command = command;
            Title = command.Title;
            Kind = command.Kind.ToString();
            Code = code;
            CategorySummary = categorySummary;
            UsageCount = usageCount;
        }

        public LauncherCommand Command { get; }

        public string Title { get; }

        public string Kind { get; }

        public string Code { get; }

        public string CategorySummary { get; }

        public long UsageCount { get; }
    }
}
