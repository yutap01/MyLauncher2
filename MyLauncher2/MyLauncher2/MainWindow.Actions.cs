using System;
using System.Windows;

namespace MyLauncher2.Views;

/// <summary>
/// メインウィンドウ上の補助アクションを担当します。
/// </summary>
public partial class MainWindow
{
    /// <summary>
    /// 管理ボタン押下時にコマンド一覧・カテゴリ管理画面を開きます。
    /// </summary>
    private void ManageCommandsButton_Click(object sender, RoutedEventArgs e)
    {
        if (System.Windows.Application.Current is not App app)
        {
            return;
        }

        SuppressHideOnDeactivate(true);
        try
        {
            app.OpenCommandManagementFromUi(this);
        }
        finally
        {
            SuppressHideOnDeactivate(false);
            FocusCodeInputBox(selectAll: true, clearText: false);
        }
    }

    /// <summary>
    /// 設定ボタン押下時に設定ダイアログを開きます。
    /// </summary>
    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (System.Windows.Application.Current is not App app)
        {
            return;
        }

        SuppressHideOnDeactivate(true);
        try
        {
            app.OpenSettingsFromUi(this);
        }
        finally
        {
            SuppressHideOnDeactivate(false);
            FocusCodeInputBox(selectAll: true, clearText: false);
        }
    }
}
