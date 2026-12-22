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

            // 使用統計（UsageCount → LastUsedAt → Title）で配置順を決定する
            var ordered = commands
                .Where(command => command is not null)
                .OrderByDescending(command => GetEffectiveUsageCount(command, usageStatsStore))
                .ThenByDescending(command => GetEffectiveLastUsedAt(command, usageStatsStore) ?? DateTimeOffset.MinValue)
                .ThenBy(command => command.Title ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(command => command.Id ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ToList();

            // 配置順に毎回キーを採番する（AA, AB, ... , ZZ）
            for (var index = 0; index < ordered.Count; index++)
            {
                ordered[index].ShortcutHint = BuildEntryCode(index);
            }

            // CodeInputBox の 1〜2 文字コードを正規化して絞り込む
            var normalizedCode = NormalizeCodeQuery(searchText);
            var hasCode = !string.IsNullOrWhiteSpace(normalizedCode);

            return ordered
                .Where(command => MatchesCodeQuery(command.ShortcutHint, normalizedCode!, hasCode))
                .ToList();
        }

        /// <summary>
        /// 指定したコマンドがコード入力に一致するかを判定します。
        /// </summary>
        private static bool MatchesCodeQuery(
            string? commandCode,
            string normalizedCode,
            bool hasCode)
        {
            // コード入力が空ならすべて一致扱いとする
            if (!hasCode)
            {
                return true;
            }

            var normalizedCommandCode = NormalizeCodeQuery(commandCode);
            if (string.IsNullOrWhiteSpace(normalizedCommandCode))
            {
                return false;
            }

            // 1文字入力時は前方一致、2文字入力時は完全一致で絞り込む
            return normalizedCode.Length == 1
                ? normalizedCommandCode.StartsWith(normalizedCode, StringComparison.OrdinalIgnoreCase)
                : string.Equals(normalizedCommandCode, normalizedCode, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 1〜2 文字コード入力を正規化します。
        /// </summary>
        private static string NormalizeCodeQuery(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var normalized = new string(value
                .Trim()
                .ToUpperInvariant()
                .Where(char.IsAsciiLetter)
                .Take(2)
                .ToArray());

            return normalized;
        }

        /// <summary>
        /// 一覧上の配置順インデックスから 2 文字キー（AA〜ZZ）を生成します。
        /// </summary>
        private static string BuildEntryCode(int index)
        {
            var normalizedIndex = Math.Clamp(index, 0, (26 * 26) - 1);
            var major = normalizedIndex / 26;
            var minor = normalizedIndex % 26;

            var first = (char)('A' + major);
            var second = (char)('A' + minor);
            return string.Concat(first, second);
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