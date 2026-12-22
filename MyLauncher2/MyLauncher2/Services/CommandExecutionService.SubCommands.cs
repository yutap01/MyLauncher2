using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyLauncher2.Models;
using Clipboard = System.Windows.Clipboard;

namespace MyLauncher2.Services;

#region サブコマンド実行

public sealed partial class CommandExecutionService
{
    /// <summary>
    /// 固定サブコマンドを実行します（使用統計は更新しません）。
    /// </summary>
    /// <param name="command">親コマンド。</param>
    /// <param name="action">実行対象サブコマンド種別。</param>
    /// <param name="cancellationToken">キャンセルトークン。</param>
    /// <returns>実行成功時は true。</returns>
    public Task<bool> ExecuteSubCommandAsync(
        LauncherCommand command,
        LauncherSubCommandAction action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        cancellationToken.ThrowIfCancellationRequested();

        return action switch
        {
            LauncherSubCommandAction.ApplicationRunAsAdmin => ExecuteApplicationRunAsAdminAsync(command, cancellationToken),
            LauncherSubCommandAction.ApplicationOpenParentFolder => OpenParentDirectoryAsync(command.Target, cancellationToken),
            LauncherSubCommandAction.ApplicationCopyPath => CopyToClipboardAsync(command.Target, cancellationToken),
            LauncherSubCommandAction.FolderOpenInNewWindow => OpenFolderInNewWindowAsync(command.Target, cancellationToken),
            LauncherSubCommandAction.FolderCopyPath => CopyToClipboardAsync(command.Target, cancellationToken),
            LauncherSubCommandAction.FileOpenParentFolder => OpenParentDirectoryAsync(command.Target, cancellationToken, selectFile: true),
            LauncherSubCommandAction.FileCopyPath => CopyToClipboardAsync(command.Target, cancellationToken),
            LauncherSubCommandAction.UrlCopy => CopyToClipboardAsync(command.Target, cancellationToken),
            LauncherSubCommandAction.UrlOpenWithAlternateBrowser => Task.FromResult(false),
            LauncherSubCommandAction.ClipboardNormalizeAndCopy => NormalizeClipboardTextAsync(command.Target, cancellationToken),
            LauncherSubCommandAction.ClipboardClear => CopyToClipboardAsync(string.Empty, cancellationToken),
            LauncherSubCommandAction.CompositeRunFirstStep => ExecuteFirstCompositeStepAsync(command, cancellationToken),
            LauncherSubCommandAction.CompositeShowSteps => Task.FromResult(false),
            _ => Task.FromResult(false)
        };
    }

    private static Task<bool> ExecuteApplicationRunAsAdminAsync(LauncherCommand command, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var target = command.Target?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(target) || !File.Exists(target))
        {
            return Task.FromResult(false);
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = target,
                Arguments = command.Arguments ?? string.Empty,
                UseShellExecute = true,
                Verb = "runas"
            };

            using var process = Process.Start(psi);
            return Task.FromResult(process is not null);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            Debug.WriteLine("[SubCommand] UAC elevation was cancelled by user.");
            return Task.FromResult(false);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SubCommand] Failed to execute runas: {ex.Message}");
            return Task.FromResult(false);
        }
    }

    private static Task<bool> OpenFolderInNewWindowAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedPath = path?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedPath) || !Directory.Exists(normalizedPath))
        {
            return Task.FromResult(false);
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/n,\"{normalizedPath}\"",
                UseShellExecute = true
            };

            using var process = Process.Start(psi);
            return Task.FromResult(process is not null);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SubCommand] Failed to open folder in new window: {ex.Message}");
            return Task.FromResult(false);
        }
    }

    private static Task<bool> OpenParentDirectoryAsync(
        string path,
        CancellationToken cancellationToken,
        bool selectFile = false)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedPath = path?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedPath))
        {
            return Task.FromResult(false);
        }

        var parentDirectory = selectFile
            ? Path.GetDirectoryName(normalizedPath)
            : (File.Exists(normalizedPath) ? Path.GetDirectoryName(normalizedPath) : normalizedPath);

        if (string.IsNullOrWhiteSpace(parentDirectory) || !Directory.Exists(parentDirectory))
        {
            return Task.FromResult(false);
        }

        try
        {
            ProcessStartInfo psi;
            if (selectFile && File.Exists(normalizedPath))
            {
                psi = new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{normalizedPath}\"",
                    UseShellExecute = true
                };
            }
            else
            {
                psi = new ProcessStartInfo
                {
                    FileName = parentDirectory,
                    UseShellExecute = true
                };
            }

            using var process = Process.Start(psi);
            return Task.FromResult(process is not null);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SubCommand] Failed to open parent folder: {ex.Message}");
            return Task.FromResult(false);
        }
    }

    private static Task<bool> CopyToClipboardAsync(string value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            return Task.FromResult(false);
        }

        dispatcher.Invoke(() => Clipboard.SetText(value ?? string.Empty));
        return Task.FromResult(true);
    }

    private static Task<bool> NormalizeClipboardTextAsync(string source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalized = NormalizeClipboardText(source);
        return CopyToClipboardAsync(normalized, cancellationToken);
    }

    private static Task<bool> ExecuteFirstCompositeStepAsync(LauncherCommand command, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (command.Steps.Count == 0)
        {
            return Task.FromResult(false);
        }

        var firstStep = command.Steps[0];
        return ExecuteSingleAsync(firstStep.Kind, firstStep.Target, firstStep.Arguments, cancellationToken);
    }

    private static string NormalizeClipboardText(string source)
    {
        var normalizedNewLine = (source ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');

        var lines = normalizedNewLine.Split('\n');
        return string.Join(Environment.NewLine, lines).Trim();
    }
}

#endregion
