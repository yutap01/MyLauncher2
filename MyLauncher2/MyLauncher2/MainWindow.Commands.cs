using System;
using System.Linq;
using System.Threading.Tasks;
using MyLauncher2.Models;

namespace MyLauncher2.Views;

/// <summary>
/// コマンド一覧の実行操作（ダブルクリック・Enter・コンテキストメニュー）を担当します。
/// </summary>
public partial class MainWindow
{
    private bool _isExecuting;

    private async void CommandListBox_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (CommandListBox.SelectedItem is LauncherCommand selected)
        {
            await ExecuteCommandAsync(selected).ConfigureAwait(true);
            e.Handled = true;
        }
    }

    private async void CommandListBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter)
        {
            return;
        }

        if (CommandListBox.SelectedItem is LauncherCommand selected)
        {
            await ExecuteCommandAsync(selected).ConfigureAwait(true);
            e.Handled = true;
        }
    }

    private void CommandListBox_ContextMenuOpening(object sender, System.Windows.Controls.ContextMenuEventArgs e)
    {
        if (sender is not System.Windows.Controls.ListBox listBox)
        {
            return;
        }

        var contextMenu = listBox.ContextMenu;
        if (contextMenu is null)
        {
            e.Handled = true;
            return;
        }

        contextMenu.Items.Clear();

        if (listBox.SelectedItem is not LauncherCommand selected)
        {
            e.Handled = true;
            return;
        }

        var executeMenu = new System.Windows.Controls.MenuItem
        {
            Header = "実行",
            Tag = selected
        };
        executeMenu.Click += OnExecuteMenuItemClick;
        contextMenu.Items.Add(executeMenu);

        if (System.Windows.Application.Current is App app)
        {
            var subCommands = app.GetFixedSubCommandsForUi(selected);
            if (subCommands.Count > 0)
            {
                var subCommandsMenu = new System.Windows.Controls.MenuItem
                {
                    Header = "サブコマンド"
                };

                foreach (var subCommand in subCommands)
                {
                    var menuItem = new System.Windows.Controls.MenuItem
                    {
                        Header = subCommand.Title,
                        Tag = new SubCommandMenuContext(selected, subCommand.Action),
                        IsEnabled = subCommand.IsEnabled
                    };
                    if (!subCommand.IsEnabled && !string.IsNullOrWhiteSpace(subCommand.DisabledReason))
                    {
                        menuItem.ToolTip = subCommand.DisabledReason;
                    }

                    menuItem.Click += OnSubCommandMenuItemClick;
                    subCommandsMenu.Items.Add(menuItem);
                }

                contextMenu.Items.Add(new System.Windows.Controls.Separator());
                contextMenu.Items.Add(subCommandsMenu);
            }
        }

        contextMenu.Items.Add(new System.Windows.Controls.Separator());

        var editMenu = new System.Windows.Controls.MenuItem
        {
            Header = "編集...",
            Tag = selected
        };
        editMenu.Click += OnEditMenuItemClick;
        contextMenu.Items.Add(editMenu);

        var deleteMenu = new System.Windows.Controls.MenuItem
        {
            Header = "削除（統計も同時掃除）",
            Tag = selected
        };
        deleteMenu.Click += OnDeleteMenuItemClick;
        contextMenu.Items.Add(deleteMenu);
    }

    private async void OnExecuteMenuItemClick(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.MenuItem { Tag: LauncherCommand command })
        {
            return;
        }

        await ExecuteCommandAsync(command).ConfigureAwait(true);
    }

    private async void OnSubCommandMenuItemClick(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.MenuItem { Tag: SubCommandMenuContext context })
        {
            return;
        }

        if (context.Action == LauncherSubCommandAction.CompositeShowSteps)
        {
            ShowCompositeSteps(context.Command);
            return;
        }

        if (System.Windows.Application.Current is not App app)
        {
            return;
        }

        var succeeded = await app.ExecuteSubCommandFromUiAsync(context.Command, context.Action).ConfigureAwait(true);
        if (succeeded)
        {
            Hide();
        }
    }

    private void OnEditMenuItemClick(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.MenuItem { Tag: LauncherCommand command })
        {
            return;
        }

        if (System.Windows.Application.Current is not App app)
        {
            return;
        }

        SuppressHideOnDeactivate(true);
        try
        {
            var saved = app.OpenCommandEditorFromUi(this, command);
            if (saved && CommandListBox.Items.Contains(command))
            {
                CommandListBox.SelectedItem = command;
            }
        }
        finally
        {
            SuppressHideOnDeactivate(false);
            FocusCodeInputBox(selectAll: true, clearText: false);
        }
    }

    private void OnDeleteMenuItemClick(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.MenuItem { Tag: LauncherCommand command })
        {
            return;
        }

        if (System.Windows.Application.Current is not App app)
        {
            return;
        }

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

        app.DeleteCommandFromUi(command);
    }

    private static void ShowCompositeSteps(LauncherCommand command)
    {
        if (command.Steps.Count == 0)
        {
            System.Windows.MessageBox.Show(
                "ステップは未設定です。",
                "MyLauncher2",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
            return;
        }

        var lines = command.Steps
            .Select((step, index) => $"{index + 1}. [{step.Kind}] {step.Target}")
            .ToArray();

        var message = string.Join(Environment.NewLine, lines);
        System.Windows.MessageBox.Show(
            message,
            "ステップ一覧",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);
    }

    private async Task ExecuteCommandAsync(LauncherCommand command)
    {
        if (_isExecuting)
        {
            return;
        }

        if (System.Windows.Application.Current is not App app)
        {
            return;
        }

        _isExecuting = true;
        try
        {
            var succeeded = await app.ExecuteCommandFromUiAsync(command).ConfigureAwait(true);
            if (succeeded)
            {
                Hide();
            }
        }
        finally
        {
            _isExecuting = false;
        }
    }

    private sealed record SubCommandMenuContext(LauncherCommand Command, LauncherSubCommandAction Action);
}
