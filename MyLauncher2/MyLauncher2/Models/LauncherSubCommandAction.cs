using System;

namespace MyLauncher2.Models;

/// <summary>
/// コマンド種別ごとに固定提供されるサブコマンド種別を表します。
/// </summary>
public enum LauncherSubCommandAction
{
    ApplicationRunAsAdmin,
    ApplicationOpenParentFolder,
    ApplicationCopyPath,
    FolderOpenInNewWindow,
    FolderCopyPath,
    FileOpenParentFolder,
    FileCopyPath,
    UrlCopy,
    UrlOpenWithAlternateBrowser,
    ClipboardNormalizeAndCopy,
    ClipboardClear,
    CompositeRunFirstStep,
    CompositeShowSteps
}

/// <summary>
/// 固定サブコマンドの表示定義を表します。
/// </summary>
public sealed record LauncherSubCommandDefinition(
    LauncherSubCommandAction Action,
    string Title,
    bool IsEnabled = true,
    string? DisabledReason = null);
