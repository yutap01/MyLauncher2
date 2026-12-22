using System;
using System.Diagnostics;
using MyLauncher2.Models;

namespace MyLauncher2.Services;

#region コマンド削除連携

/// <summary>
/// コマンド削除と付随データの後始末をまとめて実行するヘルパーです。
/// </summary>
public static class CommandDeletionHelper
{
    #region 公開メソッド

    /// <summary>
    /// コマンドを削除し、対応する使用統計も掃除します。
    /// </summary>
    /// <param name="command">削除対象コマンド。</param>
    /// <param name="deleteCommandAction">Commands.json からの削除処理。</param>
    /// <param name="usageStatsStore">使用統計ストア（任意）。</param>
    public static void DeleteWithStats(
        LauncherCommand command,
        Action<string> deleteCommandAction,
        CommandUsageStatsStoreService? usageStatsStore)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(deleteCommandAction);

        // 1. コマンド本体を削除（即時保存・App.Commands.cs 側で IconCacheService.Invalidate 実行）
        deleteCommandAction(command.Id);

        // 2. 該当する使用統計を削除（失敗しても本体削除は維持）
        if (usageStatsStore is null || string.IsNullOrWhiteSpace(command.Id))
        {
            return;
        }

        try
        {
            // 本体ID・互換キー(cmd:)・サブキー(sub:{id}:)の掃除と即時フラッシュを委譲する
            var removed = usageStatsStore.RemoveByCommandId(command.Id, flushImmediately: true);
            Debug.WriteLine($"[UsageStats] Removed stats for '{command.Id}': {removed}");
        } catch (ObjectDisposedException ex)
        {
            Debug.WriteLine($"[UsageStats] RemoveByCommandId skipped, store disposed: {ex.Message}");
        } catch (Exception ex)
        {
            Debug.WriteLine($"[UsageStats] RemoveByCommandId failed: {ex.Message}");
        }
    }

    #endregion
}

#endregion