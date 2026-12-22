using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using MyLauncher2.Models;

namespace MyLauncher2.Views;

/// <summary>
/// トリガー設定とローカル保存先情報を編集する設定ダイアログ。
/// </summary>
public sealed class TriggerSettingsWindow : Window
{
    private readonly System.Windows.Controls.CheckBox _chordEnabledCheckBox;
    private readonly System.Windows.Controls.TextBox _chordKeysTextBox;
    private readonly System.Windows.Controls.CheckBox _doubleTapEnabledCheckBox;
    private readonly System.Windows.Controls.TextBox _doubleTapKeysTextBox;
    private readonly System.Windows.Controls.CheckBox _desktopDoubleClickEnabledCheckBox;
    private readonly System.Windows.Controls.TextBox _desktopTimeoutTextBox;
    private readonly System.Windows.Controls.CheckBox _singleKeyEnabledCheckBox;
    private readonly System.Windows.Controls.TextBox _singleKeysTextBox;
    private readonly System.Windows.Controls.CheckBox _reloadCacheCheckBox;
    private readonly System.Windows.Controls.CheckBox _cleanupCacheCheckBox;
    private readonly System.Windows.Controls.CheckBox _showLastUsedAtColumnCheckBox;
    private readonly System.Windows.Controls.CheckBox _showCommandTypeColumnCheckBox;
    private readonly System.Windows.Controls.CheckBox _showUsageCountColumnCheckBox;

    /// <summary>
    /// 編集後のトリガー設定。
    /// </summary>
    public ActionTriggerConfig TriggerConfig { get; private set; }

    /// <summary>
    /// 編集後のコマンド一覧表示設定。
    /// </summary>
    public LauncherViewSettings ViewSettings { get; private set; }

    /// <summary>
    /// キャッシュ再読込要求フラグ。
    /// </summary>
    public bool ReloadIconCacheRequested { get; private set; }

    /// <summary>
    /// キャッシュ掃除要求フラグ。
    /// </summary>
    public bool CleanupIconCacheRequested { get; private set; }

    /// <summary>
    /// 設定ダイアログを初期化する。
    /// </summary>
    public TriggerSettingsWindow(
        ActionTriggerConfig triggerConfig,
        LauncherViewSettings viewSettings,
        string commandsPath,
        string triggersPath,
        string usageStatsPath,
        string iconCacheDirectory)
    {
        TriggerConfig = triggerConfig ?? throw new ArgumentNullException(nameof(triggerConfig));
        ViewSettings = viewSettings ?? throw new ArgumentNullException(nameof(viewSettings));

        Title = "トリガー・一般設定";
        Width = 760;
        Height = 520;
        MinWidth = 660;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResizeWithGrip;

        var rootGrid = new System.Windows.Controls.Grid { Margin = new Thickness(12) };
        rootGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        rootGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        Content = rootGrid;

        var scrollViewer = new System.Windows.Controls.ScrollViewer
        {
            VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto
        };
        System.Windows.Controls.Grid.SetRow(scrollViewer, 0);
        rootGrid.Children.Add(scrollViewer);

        var contentStack = new System.Windows.Controls.StackPanel();
        scrollViewer.Content = contentStack;

        var triggerGroup = new System.Windows.Controls.GroupBox
        {
            Header = "起動トリガー設定（Triggers.json）",
            Margin = new Thickness(0, 0, 0, 10)
        };
        contentStack.Children.Add(triggerGroup);

        var triggerGrid = new System.Windows.Controls.Grid { Margin = new Thickness(10) };
        triggerGroup.Content = triggerGrid;
        for (var index = 0; index < 5; index++)
        {
            triggerGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        }

        triggerGrid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(250) });
        triggerGrid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _chordEnabledCheckBox = new System.Windows.Controls.CheckBox { Content = "キー同時押し (ChordKeyHook)", VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Controls.Grid.SetRow(_chordEnabledCheckBox, 0);
        System.Windows.Controls.Grid.SetColumn(_chordEnabledCheckBox, 0);
        triggerGrid.Children.Add(_chordEnabledCheckBox);

        _chordKeysTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 0, 0, 0) };
        System.Windows.Controls.Grid.SetRow(_chordKeysTextBox, 0);
        System.Windows.Controls.Grid.SetColumn(_chordKeysTextBox, 1);
        triggerGrid.Children.Add(_chordKeysTextBox);

        _doubleTapEnabledCheckBox = new System.Windows.Controls.CheckBox { Content = "キー2回押し (DoubleTapHook)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        System.Windows.Controls.Grid.SetRow(_doubleTapEnabledCheckBox, 1);
        System.Windows.Controls.Grid.SetColumn(_doubleTapEnabledCheckBox, 0);
        triggerGrid.Children.Add(_doubleTapEnabledCheckBox);

        _doubleTapKeysTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 8, 0, 0) };
        System.Windows.Controls.Grid.SetRow(_doubleTapKeysTextBox, 1);
        System.Windows.Controls.Grid.SetColumn(_doubleTapKeysTextBox, 1);
        triggerGrid.Children.Add(_doubleTapKeysTextBox);

        _desktopDoubleClickEnabledCheckBox = new System.Windows.Controls.CheckBox { Content = "デスクトップダブルクリック", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        System.Windows.Controls.Grid.SetRow(_desktopDoubleClickEnabledCheckBox, 2);
        System.Windows.Controls.Grid.SetColumn(_desktopDoubleClickEnabledCheckBox, 0);
        triggerGrid.Children.Add(_desktopDoubleClickEnabledCheckBox);

        _desktopTimeoutTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 8, 0, 0) };
        System.Windows.Controls.Grid.SetRow(_desktopTimeoutTextBox, 2);
        System.Windows.Controls.Grid.SetColumn(_desktopTimeoutTextBox, 1);
        triggerGrid.Children.Add(_desktopTimeoutTextBox);

        _singleKeyEnabledCheckBox = new System.Windows.Controls.CheckBox { Content = "切替キー (IME等)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        System.Windows.Controls.Grid.SetRow(_singleKeyEnabledCheckBox, 3);
        System.Windows.Controls.Grid.SetColumn(_singleKeyEnabledCheckBox, 0);
        triggerGrid.Children.Add(_singleKeyEnabledCheckBox);

        _singleKeysTextBox = new System.Windows.Controls.TextBox { Margin = new Thickness(8, 8, 0, 0) };
        System.Windows.Controls.Grid.SetRow(_singleKeysTextBox, 3);
        System.Windows.Controls.Grid.SetColumn(_singleKeysTextBox, 1);
        triggerGrid.Children.Add(_singleKeysTextBox);

        var triggerHint = new System.Windows.Controls.TextBlock
        {
            Margin = new Thickness(0, 8, 0, 0),
            Opacity = 0.75,
            TextWrapping = TextWrapping.Wrap,
            Text = "キーはカンマ区切りで複数指定できます（例: Ctrl, Shift / ZenkakuHankaku）"
        };
        System.Windows.Controls.Grid.SetRow(triggerHint, 4);
        System.Windows.Controls.Grid.SetColumnSpan(triggerHint, 2);
        triggerGrid.Children.Add(triggerHint);

        var pathsGroup = new System.Windows.Controls.GroupBox
        {
            Header = "ローカルデータ保存先（読み取り専用）",
            Margin = new Thickness(0, 0, 0, 10)
        };
        contentStack.Children.Add(pathsGroup);

        var pathStack = new System.Windows.Controls.StackPanel { Margin = new Thickness(10) };
        pathsGroup.Content = pathStack;

        var dataRoot = Path.GetDirectoryName(commandsPath) ?? string.Empty;
        pathStack.Children.Add(new System.Windows.Controls.TextBlock { Text = dataRoot });
        pathStack.Children.Add(new System.Windows.Controls.TextBlock { Margin = new Thickness(0, 4, 0, 0), Text = $"・{commandsPath} (.bak あり)" });
        pathStack.Children.Add(new System.Windows.Controls.TextBlock { Margin = new Thickness(0, 4, 0, 0), Text = $"・{triggersPath}" });
        pathStack.Children.Add(new System.Windows.Controls.TextBlock { Margin = new Thickness(0, 4, 0, 0), Text = $"・{usageStatsPath} (定期保存: 3分 / Hide時 / 終了時)" });
        pathStack.Children.Add(new System.Windows.Controls.TextBlock { Margin = new Thickness(0, 4, 0, 0), Text = $"・{iconCacheDirectory} (PNG キャッシュ)" });

        var columnsGroup = new System.Windows.Controls.GroupBox
        {
            Header = "コマンド一覧の表示列",
            Margin = new Thickness(0, 0, 0, 10)
        };
        contentStack.Children.Add(columnsGroup);

        var columnsStack = new System.Windows.Controls.StackPanel { Margin = new Thickness(10) };
        columnsGroup.Content = columnsStack;

        _showLastUsedAtColumnCheckBox = new System.Windows.Controls.CheckBox { Content = "最終実行日時を表示" };
        columnsStack.Children.Add(_showLastUsedAtColumnCheckBox);

        _showCommandTypeColumnCheckBox = new System.Windows.Controls.CheckBox
        {
            Margin = new Thickness(0, 6, 0, 0),
            Content = "コマンドタイプを表示"
        };
        columnsStack.Children.Add(_showCommandTypeColumnCheckBox);

        _showUsageCountColumnCheckBox = new System.Windows.Controls.CheckBox
        {
            Margin = new Thickness(0, 6, 0, 0),
            Content = "実行回数を表示"
        };
        columnsStack.Children.Add(_showUsageCountColumnCheckBox);

        var cacheGroup = new System.Windows.Controls.GroupBox { Header = "キャッシュ操作（保存時に実行）" };
        contentStack.Children.Add(cacheGroup);

        var cacheStack = new System.Windows.Controls.StackPanel { Margin = new Thickness(10) };
        cacheGroup.Content = cacheStack;

        _reloadCacheCheckBox = new System.Windows.Controls.CheckBox { Content = "キャッシュを再読込（メモリキャッシュをクリア）" };
        cacheStack.Children.Add(_reloadCacheCheckBox);

        _cleanupCacheCheckBox = new System.Windows.Controls.CheckBox
        {
            Margin = new Thickness(0, 8, 0, 0),
            Content = "キャッシュを掃除（IconCache フォルダ削除）"
        };
        cacheStack.Children.Add(_cleanupCacheCheckBox);

        var buttonPanel = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0)
        };
        System.Windows.Controls.Grid.SetRow(buttonPanel, 1);
        rootGrid.Children.Add(buttonPanel);

        var cancelButton = new System.Windows.Controls.Button
        {
            Content = "キャンセル",
            MinWidth = 100,
            Margin = new Thickness(0, 0, 8, 0),
            IsCancel = true
        };
        buttonPanel.Children.Add(cancelButton);

        var saveButton = new System.Windows.Controls.Button
        {
            Content = "保存",
            MinWidth = 100,
            IsDefault = true
        };
        saveButton.Click += SaveButton_Click;
        buttonPanel.Children.Add(saveButton);

        _chordEnabledCheckBox.IsChecked = TriggerConfig.ChordKeyHook?.Enabled == true;
        _chordKeysTextBox.Text = JoinKeys(TriggerConfig.ChordKeyHook?.Keys);

        _doubleTapEnabledCheckBox.IsChecked = TriggerConfig.DoubleTapKeyHook?.Enabled == true;
        _doubleTapKeysTextBox.Text = JoinKeys(TriggerConfig.DoubleTapKeyHook?.Keys);

        _desktopDoubleClickEnabledCheckBox.IsChecked = TriggerConfig.DesktopDoubleClickHook?.Enabled == true;
        _desktopTimeoutTextBox.Text = (TriggerConfig.DesktopDoubleClickHook?.TimeoutMs ?? 400).ToString();

        _singleKeyEnabledCheckBox.IsChecked = TriggerConfig.SingleKeys?.Enabled == true;
        _singleKeysTextBox.Text = JoinKeys(TriggerConfig.SingleKeys?.Keys);

        _showLastUsedAtColumnCheckBox.IsChecked = ViewSettings.ShowLastUsedAtColumn;
        _showCommandTypeColumnCheckBox.IsChecked = ViewSettings.ShowCommandTypeColumn;
        _showUsageCountColumnCheckBox.IsChecked = ViewSettings.ShowUsageCountColumn;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(_desktopTimeoutTextBox.Text?.Trim(), out var timeoutMs) || timeoutMs <= 0)
        {
            System.Windows.MessageBox.Show(
                "デスクトップダブルクリックのタイムアウトは 1 以上の数値を入力してください。",
                "MyLauncher2",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            _desktopTimeoutTextBox.Focus();
            return;
        }

        TriggerConfig = new ActionTriggerConfig
        {
            SchemaVersion = Math.Max(1, TriggerConfig.SchemaVersion),
            DesktopDoubleClickHook = new DesktopDoubleClickTriggerConfig
            {
                Enabled = _desktopDoubleClickEnabledCheckBox.IsChecked == true,
                TimeoutMs = timeoutMs
            },
            ChordKeyHook = new ChordKeyTriggerConfig
            {
                Enabled = _chordEnabledCheckBox.IsChecked == true,
                Keys = ParseKeys(_chordKeysTextBox.Text)
            },
            DoubleTapKeyHook = new DoubleTapKeyTriggerConfig
            {
                Enabled = _doubleTapEnabledCheckBox.IsChecked == true,
                Keys = ParseKeys(_doubleTapKeysTextBox.Text)
            },
            SingleKeys = new SingleKeyTriggerConfig
            {
                Enabled = _singleKeyEnabledCheckBox.IsChecked == true,
                Keys = ParseKeys(_singleKeysTextBox.Text)
            }
        };

        ViewSettings = new LauncherViewSettings
        {
            SchemaVersion = Math.Max(1, ViewSettings.SchemaVersion),
            ShowLastUsedAtColumn = _showLastUsedAtColumnCheckBox.IsChecked == true,
            ShowCommandTypeColumn = _showCommandTypeColumnCheckBox.IsChecked == true,
            ShowUsageCountColumn = _showUsageCountColumnCheckBox.IsChecked == true
        };

        ReloadIconCacheRequested = _reloadCacheCheckBox.IsChecked == true;
        CleanupIconCacheRequested = _cleanupCacheCheckBox.IsChecked == true;

        DialogResult = true;
    }

    private static List<string> ParseKeys(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new List<string>();
        }

        return raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(token => token.Trim())
            .Where(token => !string.IsNullOrWhiteSpace(token))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string JoinKeys(IEnumerable<string>? keys)
    {
        return keys is null ? string.Empty : string.Join(", ", keys.Where(key => !string.IsNullOrWhiteSpace(key)));
    }
}
