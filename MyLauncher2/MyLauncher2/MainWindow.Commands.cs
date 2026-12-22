using System;
using System.Threading.Tasks;
using MyLauncher2.Models;

namespace MyLauncher2.Views;

/// <summary>
/// コマンド一覧の実行操作（ダブルクリック・Enter・サブコマンド）を担当します。
/// </summary>
public partial class MainWindow
{
    private bool _isExecuting;

    private async void CommandListBox_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (CommandListBox.SelectedItem is LauncherCommand selected)
        {
            await ExecuteCommandAsync(selected);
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
            await ExecuteCommandAsync(selected);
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

        if (listBox.SelectedItem is not LauncherCommand selected || selected.SubCommands.Count == 0)
        {
            e.Handled = true;
            return;
        }

        foreach (var subCommand in selected.SubCommands)
        {
            var menuItem = new System.Windows.Controls.MenuItem
            {
                Header = subCommand.Title,
                Tag = subCommand
            };
            menuItem.Click += OnSubCommandMenuItemClick;
            contextMenu.Items.Add(menuItem);
        }
    }

    private async void OnSubCommandMenuItemClick(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.MenuItem { Tag: LauncherSubCommand subCommand })
        {
            return;
        }

        if (System.Windows.Application.Current is not App app)
        {
            return;
        }

        var succeeded = await app.ExecuteSubCommandFromUiAsync(subCommand).ConfigureAwait(true);
        if (succeeded)
        {
            Hide();
        }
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
}
