using MyLauncher2.Models;

namespace MyLauncher2.Services
{
    /// <summary>
    /// 使用統計ストアおよびコマンドに対する補助拡張メソッドを提供します。
    /// </summary>
    public static class CommandUsageStatsExtensions
    {
        #region 統計参照

        /// <summary>
        /// 指定したコマンド ID の使用回数を取得します。
        /// </summary>
        /// <param name="store">使用統計ストアサービス。</param>
        /// <param name="commandId">対象コマンドの ID。</param>
        /// <returns>記録されている使用回数。未記録の場合は <c>0</c>。</returns>
        public static long GetUsageCount(
            this CommandUsageStatsStoreService store,
            string? commandId)
        {
            // ストアまたはコマンド ID が未指定の場合は 0 を返す
            if (store is null || string.IsNullOrWhiteSpace(commandId))
            {
                return 0L;
            }

            // 実体の TryGetEntry 戻り値から UsageCount (long) を直接参照する
            var entry = store.TryGetEntry(commandId);
            return entry?.UsageCount ?? 0L;
        }

        /// <summary>
        /// 指定したコマンド ID の最終使用日時を取得します。
        /// </summary>
        /// <param name="store">使用統計ストアサービス。</param>
        /// <param name="commandId">対象コマンドの ID。</param>
        /// <returns>記録されている最終使用日時。未記録の場合は <c>null</c>。</returns>
        public static DateTimeOffset? GetLastUsedAt(
            this CommandUsageStatsStoreService store,
            string? commandId)
        {
            // ストアまたはコマンド ID が未指定の場合は null を返す
            if (store is null || string.IsNullOrWhiteSpace(commandId))
            {
                return null;
            }

            // 実体の TryGetEntry 戻り値から LastUsedAt を直接参照する
            var entry = store.TryGetEntry(commandId);
            return entry?.LastUsedAt;
        }

        #endregion
    }
}