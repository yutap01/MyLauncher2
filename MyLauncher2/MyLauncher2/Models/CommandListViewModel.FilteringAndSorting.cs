using System.Collections.ObjectModel;
using MyLauncher2.Models;
using MyLauncher2.Services;

namespace MyLauncher2.ViewModels
{
    /// <summary>
    /// コマンド一覧の検索フィルタおよび使用統計ベースの並び替えを担当します。
    /// </summary>
    public partial class CommandListViewModel
    {
        #region フィルタ・ソート連携

        /// <summary>
        /// 検索語と使用統計ストアを適用し、並び替え済みのコマンド列を生成します。
        /// </summary>
        /// <param name="commands">元のコマンド一覧。</param>
        /// <param name="searchText">検索キーワード。</param>
        /// <param name="usageStatsStore">使用統計ストアサービス（未注入時は <c>null</c> 可）。</param>
        /// <returns>フィルタおよびソート適用後のコマンド一覧。</returns>
        public static IReadOnlyList<LauncherCommand> BuildFilteredAndSortedCommands(
            IEnumerable<LauncherCommand>? commands,
            string? searchText,
            CommandUsageStatsStoreService? usageStatsStore)
        {
            // 入力が空の場合は安全に空配列を返す
            if (commands is null)
            {
                return Array.Empty<LauncherCommand>();
            }

            // 検索キーワードを正規化してフィルタ条件を組み立てる
            var normalizedQuery = searchText?.Trim();
            var hasQuery = !string.IsNullOrWhiteSpace(normalizedQuery);

            var filtered = commands.Where(command =>
                command is not null && MatchesSearchQuery(command, normalizedQuery!, hasQuery));

            // 使用統計（UsageCount → LastUsedAt → Title）を優先して並び替える
            var ordered = filtered
                .OrderByDescending(command => GetEffectiveUsageCount(command, usageStatsStore))
                .ThenByDescending(command => GetEffectiveLastUsedAt(command, usageStatsStore) ?? DateTimeOffset.MinValue)
                .ThenBy(command => command.Title ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(command => command.Id ?? string.Empty, StringComparer.OrdinalIgnoreCase);

            return ordered.ToList();
        }

        /// <summary>
        /// 指定したコマンドが検索キーワードに一致するかを判定します。
        /// </summary>
        private static bool MatchesSearchQuery(
            LauncherCommand command,
            string normalizedQuery,
            bool hasQuery)
        {
            // 検索語が空ならすべて一致扱いとする
            if (!hasQuery)
            {
                return true;
            }

            // 主要フィールドに対して大文字小文字を区別しない部分一致を行う
            return ContainsIgnoreCase(command.Title, normalizedQuery)
                || ContainsIgnoreCase(command.Target, normalizedQuery)
                || ContainsIgnoreCase(command.Arguments, normalizedQuery)
                || ContainsIgnoreCase(command.ShortcutHint, normalizedQuery);
        }

        /// <summary>
        /// 文字列に指定の部分文字列が含まれるかを判定します。
        /// </summary>
        private static bool ContainsIgnoreCase(string? source, string value)
        {
            return !string.IsNullOrEmpty(source)
                && source.Contains(value, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// ストア値とコマンド側キャッシュの大きい方から実効使用回数を取得します。
        /// </summary>
        private static long GetEffectiveUsageCount(
            LauncherCommand command,
            CommandUsageStatsStoreService? usageStatsStore)
        {
            // ストア優先で参照し、未記録時はモデル側の UsageCount をフォールバックとする
            var storeCount = usageStatsStore?.GetUsageCount(command.Id) ?? 0L;
            return Math.Max(storeCount, command.UsageCount);
        }

        /// <summary>
        /// ストア値とコマンド側キャッシュから実効最終使用日時を取得します。
        /// </summary>
        private static DateTimeOffset? GetEffectiveLastUsedAt(
            LauncherCommand command,
            CommandUsageStatsStoreService? usageStatsStore)
        {
            // ストア側の最終使用日時を優先し、無ければモデル側の LastUsedAt を使う
            var storeLastUsed = usageStatsStore?.GetLastUsedAt(command.Id);
            var modelLastUsed = command.LastUsedAt;

            if (storeLastUsed is null)
            {
                return modelLastUsed;
            }

            if (modelLastUsed is null)
            {
                return storeLastUsed;
            }

            return storeLastUsed >= modelLastUsed ? storeLastUsed : modelLastUsed;
        }

        /// <summary>
        /// 対象コレクションを最新のフィルタ・ソート結果で置き換えます。
        /// </summary>
        /// <param name="targetCollection">UI バインド先のコレクション。</param>
        /// <param name="sourceCommands">元のコマンド一覧。</param>
        /// <param name="searchText">現在の検索語。</param>
        /// <param name="usageStatsStore">使用統計ストアサービス。</param>
        public static void RefreshCommandCollection(
            ObservableCollection<LauncherCommand> targetCollection,
            IEnumerable<LauncherCommand>? sourceCommands,
            string? searchText,
            CommandUsageStatsStoreService? usageStatsStore)
        {
            // 差分反映前に結果を確定させてからコレクションを入れ替える
            var sorted = BuildFilteredAndSortedCommands(sourceCommands, searchText, usageStatsStore);

            targetCollection.Clear();
            foreach (var command in sorted)
            {
                targetCollection.Add(command);
            }
        }

        #endregion
    }
}