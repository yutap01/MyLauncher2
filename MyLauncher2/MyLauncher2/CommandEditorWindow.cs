using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MyLauncher2.Models;

namespace MyLauncher2.Views;

/// <summary>
/// コマンド登録・編集ダイアログ。
/// </summary>
public sealed class CommandEditorWindow : Window
{
    private readonly LauncherCommand? _editingSource;
    private readonly IReadOnlyList<CategoryMajorOption> _categories;

    private readonly System.Windows.Controls.TextBox _titleTextBox;
    private readonly System.Windows.Controls.ComboBox _kindComboBox;
    private readonly System.Windows.Controls.TextBox _targetTextBox;
    private readonly System.Windows.Controls.TextBox _argumentsTextBox;
    private readonly System.Windows.Controls.ComboBox _majorCategoryComboBox;
    private readonly System.Windows.Controls.ListBox _minorCategoryListBox;
    private readonly System.Windows.Controls.GroupBox _stepsGroupBox;

    private readonly ObservableCollection<LauncherCommandStep> _steps = new();
    private readonly ObservableCollection<LauncherSubCommand> _subCommands = new();

    /// <summary>
    /// 編集後コマンド。
    /// </summary>
    public LauncherCommand? SavedCommand { get; private set; }

    /// <summary>
    /// コマンド登録・編集ダイアログを初期化する。
    /// </summary>
    public CommandEditorWindow(
        LauncherCommand? command,
        IReadOnlyList<CategoryMajorOption> categories)
    {
        _editingSource = command;
        _categories = categories ?? Array.Empty<CategoryMajorOption>();

        Title = command is null ? "コマンド登録" : "コマンド編集";
        Width = 920;
        Height = 760;
        MinWidth = 760;
        MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResizeWithGrip;

        var root = new System.Windows.Controls.Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        Content = root;

        var scrollViewer = new System.Windows.Controls.ScrollViewer
        {
            VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto
        };
        System.Windows.Controls.Grid.SetRow(scrollViewer, 0);
        root.Children.Add(scrollViewer);

        var body = new System.Windows.Controls.StackPanel();
        scrollViewer.Content = body;

        var basicGroup = new System.Windows.Controls.GroupBox
        {
            Header = "基本情報",
            Margin = new Thickness(0, 0, 0, 10)
        };
        body.Children.Add(basicGroup);

        var basicGrid = new System.Windows.Controls.Grid { Margin = new Thickness(10) };
        basicGroup.Content = basicGrid;
        basicGrid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(140) });
        basicGrid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        basicGrid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(130) });
        basicGrid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(180) });

        for (var index = 0; index < 5; index++)
        {
            basicGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        }

        basicGrid.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = "タイトル*",
            VerticalAlignment = VerticalAlignment.Center
        });

        _titleTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 0, 0, 6) };
        System.Windows.Controls.Grid.SetColumn(_titleTextBox, 1);
        System.Windows.Controls.Grid.SetColumnSpan(_titleTextBox, 3);
        basicGrid.Children.Add(_titleTextBox);

        var kindLabel = new System.Windows.Controls.TextBlock
        {
            Text = "種別*",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };
        System.Windows.Controls.Grid.SetRow(kindLabel, 1);
        basicGrid.Children.Add(kindLabel);

        _kindComboBox = new System.Windows.Controls.ComboBox
        {
            Margin = new Thickness(8, 4, 8, 6),
            ItemsSource = Enum.GetValues<LauncherCommandKind>()
        };
        _kindComboBox.SelectionChanged += (_, _) => UpdateCompositeSectionVisibility();
        System.Windows.Controls.Grid.SetRow(_kindComboBox, 1);
        System.Windows.Controls.Grid.SetColumn(_kindComboBox, 1);
        basicGrid.Children.Add(_kindComboBox);

        var dynamicCodeNote = new System.Windows.Controls.TextBlock
        {
            Text = "コードは表示順で AA..ZZ を自動採番します。",
            Opacity = 0.75,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };
        System.Windows.Controls.Grid.SetRow(dynamicCodeNote, 1);
        System.Windows.Controls.Grid.SetColumn(dynamicCodeNote, 2);
        System.Windows.Controls.Grid.SetColumnSpan(dynamicCodeNote, 2);
        basicGrid.Children.Add(dynamicCodeNote);

        var targetLabel = new System.Windows.Controls.TextBlock
        {
            Text = "対象 (Target)*",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };
        System.Windows.Controls.Grid.SetRow(targetLabel, 2);
        basicGrid.Children.Add(targetLabel);

        _targetTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 4, 0, 6) };
        System.Windows.Controls.Grid.SetRow(_targetTextBox, 2);
        System.Windows.Controls.Grid.SetColumn(_targetTextBox, 1);
        System.Windows.Controls.Grid.SetColumnSpan(_targetTextBox, 3);
        basicGrid.Children.Add(_targetTextBox);

        var argumentsLabel = new System.Windows.Controls.TextBlock
        {
            Text = "引数",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };
        System.Windows.Controls.Grid.SetRow(argumentsLabel, 3);
        basicGrid.Children.Add(argumentsLabel);

        _argumentsTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 4, 0, 6) };
        System.Windows.Controls.Grid.SetRow(_argumentsTextBox, 3);
        System.Windows.Controls.Grid.SetColumn(_argumentsTextBox, 1);
        System.Windows.Controls.Grid.SetColumnSpan(_argumentsTextBox, 3);
        basicGrid.Children.Add(_argumentsTextBox);

        var idLabel = new System.Windows.Controls.TextBlock
        {
            Text = "ID",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };
        System.Windows.Controls.Grid.SetRow(idLabel, 4);
        basicGrid.Children.Add(idLabel);

        var idTextBox = new System.Windows.Controls.TextBox
        {
            Margin = new Thickness(8, 4, 0, 0),
            IsReadOnly = true,
            Text = command?.Id ?? "(保存時に採番)"
        };
        System.Windows.Controls.Grid.SetRow(idTextBox, 4);
        System.Windows.Controls.Grid.SetColumn(idTextBox, 1);
        System.Windows.Controls.Grid.SetColumnSpan(idTextBox, 3);
        basicGrid.Children.Add(idTextBox);

        var categoryGroup = new System.Windows.Controls.GroupBox
        {
            Header = "カテゴリ割り当て（複数選択・多対多）",
            Margin = new Thickness(0, 0, 0, 10)
        };
        body.Children.Add(categoryGroup);

        var categoryGrid = new System.Windows.Controls.Grid { Margin = new Thickness(10) };
        categoryGrid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(160) });
        categoryGrid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        categoryGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        categoryGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        categoryGroup.Content = categoryGrid;

        categoryGrid.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = "大分類",
            VerticalAlignment = VerticalAlignment.Center
        });

        _majorCategoryComboBox = new System.Windows.Controls.ComboBox
        {
            Margin = new Thickness(8, 0, 0, 8),
            DisplayMemberPath = nameof(CategoryMajorOption.Name),
            ItemsSource = _categories
        };
        _majorCategoryComboBox.SelectionChanged += (_, _) => RefreshMinorCategoryList();
        System.Windows.Controls.Grid.SetColumn(_majorCategoryComboBox, 1);
        categoryGrid.Children.Add(_majorCategoryComboBox);

        var minorLabel = new System.Windows.Controls.TextBlock
        {
            Text = "小分類",
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 0, 0)
        };
        System.Windows.Controls.Grid.SetRow(minorLabel, 1);
        categoryGrid.Children.Add(minorLabel);

        _minorCategoryListBox = new System.Windows.Controls.ListBox
        {
            Margin = new Thickness(8, 4, 0, 0),
            DisplayMemberPath = nameof(CategoryMinorOption.Name),
            SelectionMode = System.Windows.Controls.SelectionMode.Multiple,
            Height = 120
        };
        System.Windows.Controls.Grid.SetRow(_minorCategoryListBox, 1);
        System.Windows.Controls.Grid.SetColumn(_minorCategoryListBox, 1);
        categoryGrid.Children.Add(_minorCategoryListBox);

        _stepsGroupBox = new System.Windows.Controls.GroupBox
        {
            Header = "複合ステップ（種別が Composite の場合）",
            Margin = new Thickness(0, 0, 0, 10)
        };
        body.Children.Add(_stepsGroupBox);

        var stepsGrid = new System.Windows.Controls.Grid { Margin = new Thickness(10) };
        stepsGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        stepsGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        _stepsGroupBox.Content = stepsGrid;

        var stepListBox = new System.Windows.Controls.ListBox
        {
            Height = 150,
            ItemsSource = _steps,
            DisplayMemberPath = nameof(LauncherCommandStep.Target)
        };
        stepsGrid.Children.Add(stepListBox);

        var stepButtons = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0)
        };
        var addStepButton = new System.Windows.Controls.Button { Content = "+ ステップ追加", MinWidth = 100, Margin = new Thickness(0, 0, 8, 0) };
        addStepButton.Click += (_, _) => AddStep();
        stepButtons.Children.Add(addStepButton);
        var editStepButton = new System.Windows.Controls.Button { Content = "編集", MinWidth = 70, Margin = new Thickness(0, 0, 8, 0) };
        editStepButton.Click += (_, _) => EditSelectedStep(stepListBox.SelectedItem as LauncherCommandStep);
        stepButtons.Children.Add(editStepButton);
        var removeStepButton = new System.Windows.Controls.Button { Content = "削除", MinWidth = 70 };
        removeStepButton.Click += (_, _) => RemoveSelectedStep(stepListBox.SelectedItem as LauncherCommandStep);
        stepButtons.Children.Add(removeStepButton);
        System.Windows.Controls.Grid.SetRow(stepButtons, 1);
        stepsGrid.Children.Add(stepButtons);

        var subCommandGroup = new System.Windows.Controls.GroupBox
        {
            Header = "サブコマンド（コンテキストメニュー表示・統計更新なし）"
        };
        body.Children.Add(subCommandGroup);

        var subGrid = new System.Windows.Controls.Grid { Margin = new Thickness(10) };
        subGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        subGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        subCommandGroup.Content = subGrid;

        var subListBox = new System.Windows.Controls.ListBox
        {
            Height = 150,
            ItemsSource = _subCommands,
            DisplayMemberPath = nameof(LauncherSubCommand.Title)
        };
        subGrid.Children.Add(subListBox);

        var subButtons = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0)
        };
        var addSubButton = new System.Windows.Controls.Button { Content = "+ サブコマンド追加", MinWidth = 130, Margin = new Thickness(0, 0, 8, 0) };
        addSubButton.Click += (_, _) => AddSubCommand();
        subButtons.Children.Add(addSubButton);
        var editSubButton = new System.Windows.Controls.Button { Content = "編集", MinWidth = 70, Margin = new Thickness(0, 0, 8, 0) };
        editSubButton.Click += (_, _) => EditSelectedSubCommand(subListBox.SelectedItem as LauncherSubCommand);
        subButtons.Children.Add(editSubButton);
        var removeSubButton = new System.Windows.Controls.Button { Content = "削除", MinWidth = 70 };
        removeSubButton.Click += (_, _) => RemoveSelectedSubCommand(subListBox.SelectedItem as LauncherSubCommand);
        subButtons.Children.Add(removeSubButton);
        System.Windows.Controls.Grid.SetRow(subButtons, 1);
        subGrid.Children.Add(subButtons);

        var footer = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0)
        };
        var cancelButton = new System.Windows.Controls.Button
        {
            Content = "キャンセル",
            MinWidth = 100,
            Margin = new Thickness(0, 0, 8, 0),
            IsCancel = true
        };
        footer.Children.Add(cancelButton);

        var saveButton = new System.Windows.Controls.Button
        {
            Content = "保存",
            MinWidth = 100,
            IsDefault = true
        };
        saveButton.Click += (_, _) => SaveAndClose();
        footer.Children.Add(saveButton);

        System.Windows.Controls.Grid.SetRow(footer, 1);
        root.Children.Add(footer);

        BindInitialValues(command);
    }

    /// <summary>
    /// カテゴリ大分類候補。
    /// </summary>
    public sealed record CategoryMajorOption(string Id, string Name, IReadOnlyList<CategoryMinorOption> Minors)
    {
        /// <summary>
        /// 表示候補がない大分類を表す項目。
        /// </summary>
        public static readonly CategoryMajorOption Unclassified = new(string.Empty, "(未分類)", Array.Empty<CategoryMinorOption>());
    }

    /// <summary>
    /// カテゴリ小分類候補。
    /// </summary>
    public sealed record CategoryMinorOption(string Id, string Name);

    private void BindInitialValues(LauncherCommand? command)
    {
        _titleTextBox.Text = command?.Title ?? string.Empty;
        _kindComboBox.SelectedItem = command?.Kind ?? LauncherCommandKind.Application;
        _targetTextBox.Text = command?.Target ?? string.Empty;
        _argumentsTextBox.Text = command?.Arguments ?? string.Empty;

        foreach (var step in command?.Steps ?? new List<LauncherCommandStep>())
        {
            _steps.Add(CloneStep(step));
        }

        foreach (var subCommand in command?.SubCommands ?? new List<LauncherSubCommand>())
        {
            _subCommands.Add(CloneSubCommand(subCommand));
        }

        if (_majorCategoryComboBox.Items.Count == 0)
        {
            _majorCategoryComboBox.ItemsSource = new[] { CategoryMajorOption.Unclassified };
        }

        var majorOption = _categories.FirstOrDefault(option =>
            string.Equals(option.Id, command?.MajorCategoryId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(option.Name, command?.MajorCategoryName, StringComparison.CurrentCulture));

        _majorCategoryComboBox.SelectedItem = majorOption ?? CategoryMajorOption.Unclassified;

        RefreshMinorCategoryList();
        SelectMinorCategories(command?.MinorCategoryIds ?? new List<string>(), command?.MinorCategoryNames ?? new List<string>());
        UpdateCompositeSectionVisibility();
    }

    private void RefreshMinorCategoryList()
    {
        var selectedOption = _majorCategoryComboBox.SelectedItem as CategoryMajorOption;
        var selectedNames = _minorCategoryListBox.SelectedItems
            .OfType<CategoryMinorOption>()
            .Select(item => item.Name)
            .ToHashSet(StringComparer.CurrentCulture);

        _minorCategoryListBox.ItemsSource = selectedOption?.Minors ?? Array.Empty<CategoryMinorOption>();

        foreach (var item in _minorCategoryListBox.Items.OfType<CategoryMinorOption>())
        {
            if (selectedNames.Contains(item.Name))
            {
                _minorCategoryListBox.SelectedItems.Add(item);
            }
        }
    }

    private void SelectMinorCategories(IReadOnlyCollection<string> minorIds, IReadOnlyCollection<string> minorNames)
    {
        var idSet = minorIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nameSet = minorNames.ToHashSet(StringComparer.CurrentCulture);

        foreach (var item in _minorCategoryListBox.Items.OfType<CategoryMinorOption>())
        {
            if (idSet.Contains(item.Id) || nameSet.Contains(item.Name))
            {
                _minorCategoryListBox.SelectedItems.Add(item);
            }
        }
    }

    private void UpdateCompositeSectionVisibility()
    {
        var isComposite = _kindComboBox.SelectedItem is LauncherCommandKind.Composite;
        _stepsGroupBox.Visibility = isComposite ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AddStep()
    {
        var editor = new StepEditorWindow(null) { Owner = this };
        if (editor.ShowDialog() == true && editor.Step is not null)
        {
            _steps.Add(editor.Step);
        }
    }

    private void EditSelectedStep(LauncherCommandStep? selected)
    {
        if (selected is null)
        {
            return;
        }

        var index = _steps.IndexOf(selected);
        if (index < 0)
        {
            return;
        }

        var editor = new StepEditorWindow(CloneStep(selected)) { Owner = this };
        if (editor.ShowDialog() == true && editor.Step is not null)
        {
            _steps[index] = editor.Step;
        }
    }

    private void RemoveSelectedStep(LauncherCommandStep? selected)
    {
        if (selected is not null)
        {
            _steps.Remove(selected);
        }
    }

    private void AddSubCommand()
    {
        var editor = new SubCommandEditorWindow(null) { Owner = this };
        if (editor.ShowDialog() == true && editor.SubCommand is not null)
        {
            _subCommands.Add(editor.SubCommand);
        }
    }

    private void EditSelectedSubCommand(LauncherSubCommand? selected)
    {
        if (selected is null)
        {
            return;
        }

        var index = _subCommands.IndexOf(selected);
        if (index < 0)
        {
            return;
        }

        var editor = new SubCommandEditorWindow(CloneSubCommand(selected)) { Owner = this };
        if (editor.ShowDialog() == true && editor.SubCommand is not null)
        {
            _subCommands[index] = editor.SubCommand;
        }
    }

    private void RemoveSelectedSubCommand(LauncherSubCommand? selected)
    {
        if (selected is not null)
        {
            _subCommands.Remove(selected);
        }
    }

    private void SaveAndClose()
    {
        var title = (_titleTextBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            ShowValidationError("タイトルは必須です。", _titleTextBox);
            return;
        }

        if (_kindComboBox.SelectedItem is not LauncherCommandKind kind)
        {
            ShowValidationError("種別を選択してください。", _kindComboBox);
            return;
        }

        var target = (_targetTextBox.Text ?? string.Empty).Trim();
        if (kind is not LauncherCommandKind.Composite && string.IsNullOrWhiteSpace(target))
        {
            ShowValidationError("Composite 以外の種別では Target が必須です。", _targetTextBox);
            return;
        }

        if (kind is LauncherCommandKind.Composite && _steps.Count == 0)
        {
            ShowValidationError("Composite の場合は 1 件以上のステップを設定してください。", _stepsGroupBox);
            return;
        }

        var major = _majorCategoryComboBox.SelectedItem as CategoryMajorOption;
        var selectedMinors = _minorCategoryListBox.SelectedItems.OfType<CategoryMinorOption>().ToList();

        SavedCommand = new LauncherCommand
        {
            Id = _editingSource?.Id ?? Guid.NewGuid().ToString("N"),
            Title = title,
            Kind = kind,
            Target = target,
            Arguments = (_argumentsTextBox.Text ?? string.Empty).Trim(),
            IconPath = _editingSource?.IconPath,
            ShortcutHint = _editingSource?.ShortcutHint,
            UsageCount = _editingSource?.UsageCount ?? 0,
            LastUsedAt = _editingSource?.LastUsedAt,
            MajorCategoryId = string.IsNullOrWhiteSpace(major?.Id) ? null : major!.Id,
            MajorCategoryName = string.IsNullOrWhiteSpace(major?.Name) || major == CategoryMajorOption.Unclassified ? null : major!.Name,
            MinorCategoryIds = selectedMinors.Select(item => item.Id).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            MinorCategoryNames = selectedMinors.Select(item => item.Name).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.CurrentCulture).ToList(),
            Steps = _steps.Select(CloneStep).ToList(),
            SubCommands = _subCommands.Select(CloneSubCommand).ToList()
        };

        DialogResult = true;
    }

    private static void ShowValidationError(string message, IInputElement target)
    {
        System.Windows.MessageBox.Show(
            message,
            "MyLauncher2",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Warning);
        target.Focus();
    }

    private static LauncherCommandStep CloneStep(LauncherCommandStep source)
    {
        return new LauncherCommandStep
        {
            Id = string.IsNullOrWhiteSpace(source.Id) ? Guid.NewGuid().ToString("N") : source.Id,
            Kind = source.Kind,
            Target = source.Target,
            Arguments = source.Arguments
        };
    }

    private static LauncherSubCommand CloneSubCommand(LauncherSubCommand source)
    {
        return new LauncherSubCommand
        {
            Id = string.IsNullOrWhiteSpace(source.Id) ? Guid.NewGuid().ToString("N") : source.Id,
            Title = source.Title,
            Kind = source.Kind,
            Target = source.Target,
            Arguments = source.Arguments
        };
    }

    private sealed class StepEditorWindow : Window
    {
        private readonly System.Windows.Controls.ComboBox _kindComboBox;
        private readonly System.Windows.Controls.TextBox _targetTextBox;
        private readonly System.Windows.Controls.TextBox _argumentsTextBox;

        public LauncherCommandStep? Step { get; private set; }

        public StepEditorWindow(LauncherCommandStep? step)
        {
            Title = step is null ? "ステップ追加" : "ステップ編集";
            Width = 540;
            Height = 260;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;

            var root = new System.Windows.Controls.Grid { Margin = new Thickness(12) };
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(120) });
            root.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Content = root;

            root.Children.Add(new System.Windows.Controls.TextBlock { Text = "種別", VerticalAlignment = VerticalAlignment.Center });
            _kindComboBox = new System.Windows.Controls.ComboBox
            {
                Margin = new Thickness(8, 0, 0, 8),
                ItemsSource = Enum.GetValues<LauncherCommandKind>()
            };
            System.Windows.Controls.Grid.SetColumn(_kindComboBox, 1);
            root.Children.Add(_kindComboBox);

            var targetLabel = new System.Windows.Controls.TextBlock { Text = "Target", VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Controls.Grid.SetRow(targetLabel, 1);
            root.Children.Add(targetLabel);
            _targetTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 0, 0, 8) };
            System.Windows.Controls.Grid.SetRow(_targetTextBox, 1);
            System.Windows.Controls.Grid.SetColumn(_targetTextBox, 1);
            root.Children.Add(_targetTextBox);

            var argLabel = new System.Windows.Controls.TextBlock { Text = "引数", VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Controls.Grid.SetRow(argLabel, 2);
            root.Children.Add(argLabel);
            _argumentsTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 0, 0, 8) };
            System.Windows.Controls.Grid.SetRow(_argumentsTextBox, 2);
            System.Windows.Controls.Grid.SetColumn(_argumentsTextBox, 1);
            root.Children.Add(_argumentsTextBox);

            var footer = new System.Windows.Controls.StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                Margin = new Thickness(0, 8, 0, 0)
            };
            var cancel = new System.Windows.Controls.Button { Content = "キャンセル", IsCancel = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
            footer.Children.Add(cancel);
            var save = new System.Windows.Controls.Button { Content = "保存", IsDefault = true, MinWidth = 90 };
            save.Click += (_, _) => Save();
            footer.Children.Add(save);
            System.Windows.Controls.Grid.SetRow(footer, 3);
            System.Windows.Controls.Grid.SetColumnSpan(footer, 2);
            root.Children.Add(footer);

            _kindComboBox.SelectedItem = step?.Kind ?? LauncherCommandKind.Application;
            _targetTextBox.Text = step?.Target ?? string.Empty;
            _argumentsTextBox.Text = step?.Arguments ?? string.Empty;
            Step = step;
        }

        private void Save()
        {
            if (_kindComboBox.SelectedItem is not LauncherCommandKind kind)
            {
                return;
            }

            var target = (_targetTextBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(target))
            {
                System.Windows.MessageBox.Show("ステップの Target は必須です。", "MyLauncher2", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                _targetTextBox.Focus();
                return;
            }

            Step = new LauncherCommandStep
            {
                Id = Step?.Id ?? Guid.NewGuid().ToString("N"),
                Kind = kind,
                Target = target,
                Arguments = (_argumentsTextBox.Text ?? string.Empty).Trim()
            };

            DialogResult = true;
        }
    }

    private sealed class SubCommandEditorWindow : Window
    {
        private readonly System.Windows.Controls.TextBox _titleTextBox;
        private readonly System.Windows.Controls.ComboBox _kindComboBox;
        private readonly System.Windows.Controls.TextBox _targetTextBox;
        private readonly System.Windows.Controls.TextBox _argumentsTextBox;

        public LauncherSubCommand? SubCommand { get; private set; }

        public SubCommandEditorWindow(LauncherSubCommand? subCommand)
        {
            Title = subCommand is null ? "サブコマンド追加" : "サブコマンド編集";
            Width = 580;
            Height = 300;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;

            var root = new System.Windows.Controls.Grid { Margin = new Thickness(12) };
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            root.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(120) });
            root.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Content = root;

            root.Children.Add(new System.Windows.Controls.TextBlock { Text = "タイトル", VerticalAlignment = VerticalAlignment.Center });
            _titleTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 0, 0, 8) };
            System.Windows.Controls.Grid.SetColumn(_titleTextBox, 1);
            root.Children.Add(_titleTextBox);

            var kindLabel = new System.Windows.Controls.TextBlock { Text = "種別", VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Controls.Grid.SetRow(kindLabel, 1);
            root.Children.Add(kindLabel);
            _kindComboBox = new System.Windows.Controls.ComboBox
            {
                Margin = new Thickness(8, 0, 0, 8),
                ItemsSource = Enum.GetValues<LauncherCommandKind>()
            };
            System.Windows.Controls.Grid.SetRow(_kindComboBox, 1);
            System.Windows.Controls.Grid.SetColumn(_kindComboBox, 1);
            root.Children.Add(_kindComboBox);

            var targetLabel = new System.Windows.Controls.TextBlock { Text = "Target", VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Controls.Grid.SetRow(targetLabel, 2);
            root.Children.Add(targetLabel);
            _targetTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 0, 0, 8) };
            System.Windows.Controls.Grid.SetRow(_targetTextBox, 2);
            System.Windows.Controls.Grid.SetColumn(_targetTextBox, 1);
            root.Children.Add(_targetTextBox);

            var argLabel = new System.Windows.Controls.TextBlock { Text = "引数", VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Controls.Grid.SetRow(argLabel, 3);
            root.Children.Add(argLabel);
            _argumentsTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 0, 0, 8) };
            System.Windows.Controls.Grid.SetRow(_argumentsTextBox, 3);
            System.Windows.Controls.Grid.SetColumn(_argumentsTextBox, 1);
            root.Children.Add(_argumentsTextBox);

            var footer = new System.Windows.Controls.StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                Margin = new Thickness(0, 8, 0, 0)
            };
            var cancel = new System.Windows.Controls.Button { Content = "キャンセル", IsCancel = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
            footer.Children.Add(cancel);
            var save = new System.Windows.Controls.Button { Content = "保存", IsDefault = true, MinWidth = 90 };
            save.Click += (_, _) => Save();
            footer.Children.Add(save);
            System.Windows.Controls.Grid.SetRow(footer, 4);
            System.Windows.Controls.Grid.SetColumnSpan(footer, 2);
            root.Children.Add(footer);

            _titleTextBox.Text = subCommand?.Title ?? string.Empty;
            _kindComboBox.SelectedItem = subCommand?.Kind ?? LauncherCommandKind.Application;
            _targetTextBox.Text = subCommand?.Target ?? string.Empty;
            _argumentsTextBox.Text = subCommand?.Arguments ?? string.Empty;
            SubCommand = subCommand;
        }

        private void Save()
        {
            var title = (_titleTextBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                System.Windows.MessageBox.Show("サブコマンドのタイトルは必須です。", "MyLauncher2", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                _titleTextBox.Focus();
                return;
            }

            if (_kindComboBox.SelectedItem is not LauncherCommandKind kind)
            {
                return;
            }

            var target = (_targetTextBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(target))
            {
                System.Windows.MessageBox.Show("サブコマンドの Target は必須です。", "MyLauncher2", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                _targetTextBox.Focus();
                return;
            }

            SubCommand = new LauncherSubCommand
            {
                Id = SubCommand?.Id ?? Guid.NewGuid().ToString("N"),
                Title = title,
                Kind = kind,
                Target = target,
                Arguments = (_argumentsTextBox.Text ?? string.Empty).Trim()
            };

            DialogResult = true;
        }
    }
}
