
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using MyLauncher2.Models;
using Clipboard = System.Windows.Clipboard;

namespace MyLauncher2.Services;

#region コマンド実行・統計記録連携

/// <summary>コマンド実行と使用統計ストアへの記録連携を担うサービス。</summary>
public sealed partial class CommandExecutionService
{
    /// <summary>使用統計ストア取得デリゲート（未初期化時は null）。</summary>
    private readonly Func<CommandUsageStatsStoreService?> _usageStatsStoreProvider;

    /// <summary>実行サービスを初期化する。</summary>
    /// <param name="usageStatsStoreProvider">最新の使用統計ストアを返すプロバイダー。</param>
    public CommandExecutionService(Func<CommandUsageStatsStoreService?> usageStatsStoreProvider)
    {
        // App 側のライフサイクル変化に追従できるようプロバイダーで受け取る
        _usageStatsStoreProvider = usageStatsStoreProvider ?? throw new ArgumentNullException(nameof(usageStatsStoreProvider));
    }

    #region 実行エントリ

    /// <summary>コマンドを実行し、成功時のみ使用統計を記録します。</summary>
    /// <param name="command">実行対象コマンド。</param>
    /// <param name="cancellationToken">キャンセルトークン。</param>
    /// <returns>実行成功時は true。</returns>
    public async Task<bool> ExecuteAsync(LauncherCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        // 種別ごとの実行処理（Composite は親単位で集約）
        var succeeded = command.Kind == LauncherCommandKind.Composite
            ? await ExecuteCompositeAsync(command.Steps, cancellationToken).ConfigureAwait(false)
            : await ExecuteSingleAsync(command.Kind, command.Target, command.Arguments, cancellationToken).ConfigureAwait(false);

        if (!succeeded)
        {
            return false;
        }

        // 成功時のみ親コマンド ID で統計を記録（3段構え保存のダーティ化）
        RecordUsageSafe(command.Id, DateTimeOffset.Now);
        return true;
    }

    #endregion

    #region 内部実行・統計反映

    /// <summary>Composite ステップを順次実行し、1件以上成功したかを返します。</summary>
    /// <param name="steps">実行ステップ一覧。</param>
    /// <param name="cancellationToken">キャンセルトークン。</param>
    /// <returns>1件以上のステップが成功した場合は true。</returns>
    private async Task<bool> ExecuteCompositeAsync(
        IReadOnlyList<LauncherCommandStep>? steps,
        CancellationToken cancellationToken)
    {
        if (steps is null || steps.Count == 0)
        {
            return false;
        }

        var anySucceeded = false;

        foreach (var step in steps)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // ステップ単位では RecordExecution を呼ばず成否だけ集約する
            var stepOk = await ExecuteSingleAsync(step.Kind, step.Target, step.Arguments, cancellationToken)
                .ConfigureAwait(false);
            if (stepOk)
            {
                anySucceeded = true;
            }
        }

        return anySucceeded;
    }

    /// <summary>単一コマンドまたはステップを実行します。</summary>
    /// <param name="kind">コマンド種別。</param>
    /// <param name="target">実行対象パス、URL、またはクリップボード文字列。</param>
    /// <param name="arguments">起動時引数。</param>
    /// <param name="cancellationToken">キャンセルトークン。</param>
    /// <returns>実行成功時は true。</returns>
    private static Task<bool> ExecuteSingleAsync(
        LauncherCommandKind kind,
        string target,
        string arguments,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            switch (kind)
            {
                case LauncherCommandKind.Application:
                case LauncherCommandKind.Folder:
                case LauncherCommandKind.File:
                case LauncherCommandKind.Url:
                    {
                        // CS8123 回避のため switch セクションをブロック化して using 変数の寿命を閉じる
                        var psi = new ProcessStartInfo
                        {
                            FileName = target,
                            Arguments = arguments ?? string.Empty,
                            UseShellExecute = true
                        };
                        using var process = Process.Start(psi);
                        if (process is null)
                        {
                            // シェル起動でプロセス／ハンドルが得られない場合は失敗扱いとする
                            Debug.WriteLine($"[CommandExecution] Process.Start returned null ({kind}): {target}");
                            return Task.FromResult(false);
                        }

                        return Task.FromResult(true);
                    }

                case LauncherCommandKind.Clipboard:
                    {
                        // UI スレッド上でクリップボードへ反映する
                        var dispatcher = System.Windows.Application.Current?.Dispatcher;
                        if (dispatcher is null)
                        {
                            return Task.FromResult(false);
                        }

                        dispatcher.Invoke(() => Clipboard.SetText(target ?? string.Empty));
                        return Task.FromResult(true);
                    }

                default:
                    return Task.FromResult(false);
            }
        } catch (ObjectDisposedException ex)
        {
            // 破棄済みリソースへの参照は終了／キャンセル競合として分離ログ化する
            Debug.WriteLine($"[CommandExecution] Aborted, disposed ({kind}): {ex.Message}");
            return Task.FromResult(false);
        } catch (Exception ex)
        {
            Debug.WriteLine($"[CommandExecution] Failed ({kind}): {ex.Message}");
            return Task.FromResult(false);
        }
    }

    /// <summary>使用統計ストアへ安全に実行記録を反映します。</summary>
    /// <param name="commandId">対象コマンド ID。</param>
    /// <param name="executedAt">実行日時。</param>
    private void RecordUsageSafe(string commandId, DateTimeOffset executedAt)
    {
        if (string.IsNullOrWhiteSpace(commandId))
        {
            return;
        }

        var store = _usageStatsStoreProvider();
        if (store is null)
        {
            return;
        }

        try
        {
            store.RecordExecution(commandId, executedAt);
        } catch (ObjectDisposedException ex)
        {
            Debug.WriteLine($"[UsageStats] RecordExecution skipped, store disposed: {ex.Message}");
        } catch (Exception ex)
        {
            Debug.WriteLine($"[UsageStats] RecordExecution failed: {ex.Message}");
        }
    }

    #endregion
}

#endregion