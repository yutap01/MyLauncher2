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
        /// 条件を適用し、表示順にキー採番済みのコマンド列を生成します。
        /// </summary>
        public static IReadOnlyList<LauncherCommand> BuildFilteredAndSortedCommands(
            IEnumerable<LauncherCommand>? commands,
            string? codeInput,
            string? searchKeyword,
            string? selectedMajorCategory,
            string? selectedMinorCategory,
            string? selectedSortOption,
            CommandUsageStatsStoreService? usageStatsStore)
        {
            if (commands is null)
            {
                return Array.Empty<LauncherCommand>();
            }

            var majorFilter = string.IsNullOrWhiteSpace(selectedMajorCategory) ? AllCategoryOption : selectedMajorCategory;
            var minorFilter = string.IsNullOrWhiteSpace(selectedMinorCategory) ? AllCategoryOption : selectedMinorCategory;

            var filtered = commands
                .Where(command => command is not null)
                .Where(command => MatchesMajorMinor(command, majorFilter, minorFilter))
                .Where(command => MatchesSearchKeyword(command, searchKeyword));

            var ordered = OrderCommands(filtered, selectedSortOption, usageStatsStore).ToList();

            for (var index = 0; index < ordered.Count; index++)
            {
                var command = ordered[index];
                command.ShortcutHint = BuildEntryCode(index);

                var effectiveUsageCount = GetEffectiveUsageCount(command, usageStatsStore);
                command.UsageCount = (int)Math.Min(int.MaxValue, Math.Max(0, effectiveUsageCount));
            }

            var normalizedCode = NormalizeCodeQuery(codeInput);
            var hasCode = !string.IsNullOrWhiteSpace(normalizedCode);

            return ordered
                .Where(command => MatchesCodeQuery(command.ShortcutHint, normalizedCode!, hasCode))
                .ToList();
        }

        /// <summary>
        /// 対象コレクションを最新のフィルタ・ソート結果で置き換えます。
        /// </summary>
        public static void RefreshCommandCollection(
            ObservableCollection<LauncherCommand> targetCollection,
            IEnumerable<LauncherCommand>? sourceCommands,
            string? codeInput,
            string? searchKeyword,
            string? selectedMajorCategory,
            string? selectedMinorCategory,
            string? selectedSortOption,
            CommandUsageStatsStoreService? usageStatsStore)
        {
            var sorted = BuildFilteredAndSortedCommands(
                sourceCommands,
                codeInput,
                searchKeyword,
                selectedMajorCategory,
                selectedMinorCategory,
                selectedSortOption,
                usageStatsStore);

            targetCollection.Clear();
            foreach (var command in sorted)
            {
                targetCollection.Add(command);
            }
        }

        /// <summary>
        /// 大分類・小分類条件への一致を判定します。
        /// </summary>
        private static bool MatchesMajorMinor(
            LauncherCommand command,
            string? selectedMajorCategory,
            string? selectedMinorCategory)
        {
            var majorMatched = selectedMajorCategory == AllCategoryOption
                || string.Equals(command.MajorCategoryName, selectedMajorCategory, StringComparison.CurrentCulture);

            if (!majorMatched)
            {
                return false;
            }

            return selectedMinorCategory == AllCategoryOption
                || command.MinorCategoryNames.Any(name => string.Equals(name, selectedMinorCategory, StringComparison.CurrentCulture));
        }

        /// <summary>
        /// タイトル・種別・ターゲットに対する検索一致を判定します。
        /// </summary>
        private static bool MatchesSearchKeyword(LauncherCommand command, string? searchKeyword)
        {
            if (string.IsNullOrWhiteSpace(searchKeyword))
            {
                return true;
            }

            var keyword = searchKeyword.Trim();
            return ContainsIgnoreCase(command.Title, keyword)
                || ContainsIgnoreCase(command.Target, keyword)
                || ContainsIgnoreCase(command.Kind.ToString(), keyword)
                || ContainsIgnoreCase(command.MajorCategoryName, keyword)
                || ContainsIgnoreCase(command.MinorCategoryDisplay, keyword);
        }

        /// <summary>
        /// 並び替え種別に応じた順序を返します。
        /// </summary>
        private static IOrderedEnumerable<LauncherCommand> OrderCommands(
            IEnumerable<LauncherCommand> commands,
            string? selectedSortOption,
            CommandUsageStatsStoreService? usageStatsStore)
        {
            return selectedSortOption switch
            {
                SortByTitle => commands
                    .OrderBy(command => command.Title ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(command => command.Id ?? string.Empty, StringComparer.OrdinalIgnoreCase),

                SortByLastUsedAt => commands
                    .OrderByDescending(command => GetEffectiveLastUsedAt(command, usageStatsStore) ?? DateTimeOffset.MinValue)
                    .ThenBy(command => command.Title ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(command => command.Id ?? string.Empty, StringComparer.OrdinalIgnoreCase),

                _ => commands
                    .OrderByDescending(command => GetEffectiveUsageCount(command, usageStatsStore))
                    .ThenByDescending(command => GetEffectiveLastUsedAt(command, usageStatsStore) ?? DateTimeOffset.MinValue)
                    .ThenBy(command => command.Title ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(command => command.Id ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            };
        }

        /// <summary>
        /// 指定したコマンドがコード入力に一致するかを判定します。
        /// </summary>
        private static bool MatchesCodeQuery(
            string? commandCode,
            string normalizedCode,
            bool hasCode)
        {
            if (!hasCode)
            {
                return true;
            }

            var normalizedCommandCode = NormalizeCodeQuery(commandCode);
            if (string.IsNullOrWhiteSpace(normalizedCommandCode))
            {
                return false;
            }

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
        /// 文字列に指定の部分文字列が含まれるかを判定します。
        /// </summary>
        private static bool ContainsIgnoreCase(string? source, string keyword)
        {
            return !string.IsNullOrWhiteSpace(source)
                && source.Contains(keyword, StringComparison.CurrentCultureIgnoreCase);
        }

        /// <summary>
        /// ストア値とコマンド側キャッシュの大きい方から実効使用回数を取得します。
        /// </summary>
        private static long GetEffectiveUsageCount(
            LauncherCommand command,
            CommandUsageStatsStoreService? usageStatsStore)
        {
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

        #endregion
    }
}