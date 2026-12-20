// ファイルパス: Services/CommandExecutionService.SubCommands.cs（全文）
using System;
using System.Threading;
using System.Threading.Tasks;
using MyLauncher2.Models;

namespace MyLauncher2.Services;

#region サブコマンド実行

public sealed partial class CommandExecutionService
{
    /// <summary>付随サブコマンドを実行します（使用統計は更新しません）。</summary>
    /// <param name="subCommand">実行するサブコマンド。</param>
    /// <param name="cancellationToken">キャンセルトークン。</param>
    /// <returns>実行成功時は true。</returns>
    public Task<bool> ExecuteSubCommandAsync(
        LauncherSubCommand subCommand,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(subCommand);

        // サブコマンド本体のみ実行し、RecordExecution は呼ばない
        return ExecuteSingleAsync(
            subCommand.Kind,
            subCommand.Target,
            subCommand.Arguments,
            cancellationToken);
    }
}

#endregion