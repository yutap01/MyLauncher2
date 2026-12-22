using System;
using System.Collections.Generic;
using MyLauncher2.Models;

namespace MyLauncher2.Services;

/// <summary>
/// コマンド種別ごとの固定サブコマンド定義を提供します。
/// </summary>
public static class LauncherSubCommandCatalog
{
    /// <summary>
    /// 対象コマンドに対して表示する固定サブコマンド一覧を取得します。
    /// </summary>
    /// <param name="command">対象コマンド。</param>
    /// <param name="isAlternateBrowserConfigured">別ブラウザ実行設定の有無。</param>
    public static IReadOnlyList<LauncherSubCommandDefinition> GetForCommand(
        LauncherCommand command,
        bool isAlternateBrowserConfigured = false)
    {
        ArgumentNullException.ThrowIfNull(command);

        return command.Kind switch
        {
            LauncherCommandKind.Application =>
            [
                new LauncherSubCommandDefinition(LauncherSubCommandAction.ApplicationRunAsAdmin, "管理者として実行"),
                new LauncherSubCommandDefinition(LauncherSubCommandAction.ApplicationOpenParentFolder, "フォルダを開く"),
                new LauncherSubCommandDefinition(LauncherSubCommandAction.ApplicationCopyPath, "パスをコピー")
            ],
            LauncherCommandKind.Folder =>
            [
                new LauncherSubCommandDefinition(LauncherSubCommandAction.FolderOpenInNewWindow, "新しいウィンドウで開く"),
                new LauncherSubCommandDefinition(LauncherSubCommandAction.FolderCopyPath, "パスをコピー")
            ],
            LauncherCommandKind.File =>
            [
                new LauncherSubCommandDefinition(LauncherSubCommandAction.FileOpenParentFolder, "フォルダを開く"),
                new LauncherSubCommandDefinition(LauncherSubCommandAction.FileCopyPath, "パスをコピー")
            ],
            LauncherCommandKind.Url => BuildUrlDefinitions(isAlternateBrowserConfigured),
            LauncherCommandKind.Clipboard =>
            [
                new LauncherSubCommandDefinition(LauncherSubCommandAction.ClipboardNormalizeAndCopy, "テキストを整形して再コピー"),
                new LauncherSubCommandDefinition(LauncherSubCommandAction.ClipboardClear, "クリア（空文字反映）")
            ],
            LauncherCommandKind.Composite =>
            [
                new LauncherSubCommandDefinition(LauncherSubCommandAction.CompositeRunFirstStep, "先頭ステップのみ実行"),
                new LauncherSubCommandDefinition(LauncherSubCommandAction.CompositeShowSteps, "ステップ一覧を表示・確認")
            ],
            _ => Array.Empty<LauncherSubCommandDefinition>()
        };
    }

    private static IReadOnlyList<LauncherSubCommandDefinition> BuildUrlDefinitions(bool isAlternateBrowserConfigured)
    {
        if (!isAlternateBrowserConfigured)
        {
            return [new LauncherSubCommandDefinition(LauncherSubCommandAction.UrlCopy, "URL をコピー")];
        }

        return
        [
            new LauncherSubCommandDefinition(LauncherSubCommandAction.UrlCopy, "URL をコピー"),
            new LauncherSubCommandDefinition(LauncherSubCommandAction.UrlOpenWithAlternateBrowser, "別ブラウザで開く")
        ];
    }
}
