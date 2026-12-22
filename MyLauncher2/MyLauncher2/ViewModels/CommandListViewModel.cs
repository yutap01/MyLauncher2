using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using MyLauncher2.Models;
using MyLauncher2.Services;

namespace MyLauncher2.ViewModels
{
    /// <summary>
    /// ランチャー画面のコマンド一覧状態、検索フィルタ、および使用統計連携を管理します。
    /// </summary>
    public partial class CommandListViewModel : INotifyPropertyChanged
    {
        #region 定数

        public const string AllCategoryOption = "すべて";
        public const string SortByUsageCount = "実行回数";
        public const string SortByLastUsedAt = "最終実行";
        public const string SortByTitle = "タイトル";

        #endregion

        #region フィールド

        private readonly List<LauncherCommand> _allCommands = new();
        private readonly CommandUsageStatsStoreService? _usageStatsStore;
        private string _searchText = string.Empty;
        private string _searchKeyword = string.Empty;
        private string _selectedMajorCategory = AllCategoryOption;
        private string _selectedMinorCategory = AllCategoryOption;
        private string _selectedSortOption = SortByUsageCount;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// <see cref="CommandListViewModel"/> の新しいインスタンスを初期化します。
        /// </summary>
        /// <param name="usageStatsStore">使用統計ストアサービス。未指定時は <c>null</c> を使用します。</param>
        public CommandListViewModel(CommandUsageStatsStoreService? usageStatsStore = null)
        {
            _usageStatsStore = usageStatsStore;

            SortOptions.Add(SortByUsageCount);
            SortOptions.Add(SortByLastUsedAt);
            SortOptions.Add(SortByTitle);

            MajorCategoryOptions.Add(AllCategoryOption);
            MinorCategoryOptions.Add(AllCategoryOption);
        }

        #endregion

        #region プロパティ

        /// <summary>
        /// フィルタおよび使用統計ソートを適用した表示用コマンド一覧を取得します。
        /// </summary>
        public ObservableCollection<LauncherCommand> VisibleCommands { get; } = new();

        /// <summary>
        /// 大分類選択肢を取得します。
        /// </summary>
        public ObservableCollection<string> MajorCategoryOptions { get; } = new();

        /// <summary>
        /// 小分類選択肢を取得します。
        /// </summary>
        public ObservableCollection<string> MinorCategoryOptions { get; } = new();

        /// <summary>
        /// ソート選択肢を取得します。
        /// </summary>
        public ObservableCollection<string> SortOptions { get; } = new();

        /// <summary>
        /// CodeInputBox の 1〜2 文字コード入力を取得または設定します。
        /// </summary>
        public string SearchText
        {
            get => _searchText;
            set
            {
                var nextValue = value ?? string.Empty;
                if (_searchText == nextValue)
                {
                    return;
                }

                _searchText = nextValue;
                OnPropertyChanged();
                ApplyFilterAndSort();
            }
        }

        /// <summary>
        /// タイトル・種別向けの検索キーワードを取得または設定します。
        /// </summary>
        public string SearchKeyword
        {
            get => _searchKeyword;
            set
            {
                var nextValue = value ?? string.Empty;
                if (_searchKeyword == nextValue)
                {
                    return;
                }

                _searchKeyword = nextValue;
                OnPropertyChanged();
                ApplyFilterAndSort();
            }
        }

        /// <summary>
        /// 選択中の大分類を取得または設定します。
        /// </summary>
        public string SelectedMajorCategory
        {
            get => _selectedMajorCategory;
            set
            {
                var nextValue = string.IsNullOrWhiteSpace(value) ? AllCategoryOption : value;
                if (string.Equals(_selectedMajorCategory, nextValue, StringComparison.Ordinal))
                {
                    return;
                }

                _selectedMajorCategory = nextValue;
                OnPropertyChanged();
                RebuildMinorCategoryOptions();
                ApplyFilterAndSort();
            }
        }

        /// <summary>
        /// 選択中の小分類を取得または設定します。
        /// </summary>
        public string SelectedMinorCategory
        {
            get => _selectedMinorCategory;
            set
            {
                var nextValue = string.IsNullOrWhiteSpace(value) ? AllCategoryOption : value;
                if (string.Equals(_selectedMinorCategory, nextValue, StringComparison.Ordinal))
                {
                    return;
                }

                _selectedMinorCategory = nextValue;
                OnPropertyChanged();
                ApplyFilterAndSort();
            }
        }

        /// <summary>
        /// 選択中の並び替え種別を取得または設定します。
        /// </summary>
        public string SelectedSortOption
        {
            get => _selectedSortOption;
            set
            {
                var nextValue = string.IsNullOrWhiteSpace(value) ? SortByUsageCount : value;
                if (string.Equals(_selectedSortOption, nextValue, StringComparison.Ordinal))
                {
                    return;
                }

                _selectedSortOption = nextValue;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsSortByUsageCount));
                OnPropertyChanged(nameof(IsSortByLastUsedAt));
                OnPropertyChanged(nameof(IsSortByTitle));
                ApplyFilterAndSort();
            }
        }

        /// <summary>
        /// 実行回数ソートが選択されているかを取得または設定します。
        /// </summary>
        public bool IsSortByUsageCount
        {
            get => string.Equals(SelectedSortOption, SortByUsageCount, StringComparison.Ordinal);
            set
            {
                if (value)
                {
                    SelectedSortOption = SortByUsageCount;
                }
            }
        }

        /// <summary>
        /// 最終実行ソートが選択されているかを取得または設定します。
        /// </summary>
        public bool IsSortByLastUsedAt
        {
            get => string.Equals(SelectedSortOption, SortByLastUsedAt, StringComparison.Ordinal);
            set
            {
                if (value)
                {
                    SelectedSortOption = SortByLastUsedAt;
                }
            }
        }

        /// <summary>
        /// タイトルソートが選択されているかを取得または設定します。
        /// </summary>
        public bool IsSortByTitle
        {
            get => string.Equals(SelectedSortOption, SortByTitle, StringComparison.Ordinal);
            set
            {
                if (value)
                {
                    SelectedSortOption = SortByTitle;
                }
            }
        }

        #endregion

        #region コマンド一覧操作

        /// <summary>
        /// 元となるコマンド一覧を差し替え、現在の検索語と使用統計を反映して表示一覧を更新します。
        /// </summary>
        /// <param name="commands">反映するコマンド一覧。</param>
        public void SetCommands(IEnumerable<LauncherCommand>? commands)
        {
            _allCommands.Clear();
            if (commands is not null)
            {
                _allCommands.AddRange(commands.Where(command => command is not null));
            }

            RebuildCategoryOptions();
            ApplyFilterAndSort();
        }

        /// <summary>
        /// 現在の検索語と使用統計ストアを適用して表示一覧を更新します。
        /// </summary>
        public void ApplyFilterAndSort()
        {
            RefreshCommandCollection(
                targetCollection: VisibleCommands,
                sourceCommands: _allCommands,
                codeInput: SearchText,
                searchKeyword: SearchKeyword,
                selectedMajorCategory: SelectedMajorCategory,
                selectedMinorCategory: SelectedMinorCategory,
                selectedSortOption: SelectedSortOption,
                usageStatsStore: _usageStatsStore);
        }

        /// <summary>
        /// 大分類・小分類の選択肢を再構築します。
        /// </summary>
        private void RebuildCategoryOptions()
        {
            var majorCategories = _allCommands
                .Select(command => command.MajorCategoryName)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.CurrentCulture)
                .OrderBy(name => name, StringComparer.CurrentCulture)
                .ToList();

            MajorCategoryOptions.Clear();
            MajorCategoryOptions.Add(AllCategoryOption);
            foreach (var category in majorCategories)
            {
                MajorCategoryOptions.Add(category!);
            }

            if (!MajorCategoryOptions.Contains(SelectedMajorCategory))
            {
                _selectedMajorCategory = AllCategoryOption;
                OnPropertyChanged(nameof(SelectedMajorCategory));
            }

            RebuildMinorCategoryOptions();
        }

        /// <summary>
        /// 選択中大分類に応じて小分類の選択肢を再構築します。
        /// </summary>
        private void RebuildMinorCategoryOptions()
        {
            var majorFilter = SelectedMajorCategory;

            var minorCategories = _allCommands
                .Where(command => majorFilter == AllCategoryOption
                    || string.Equals(command.MajorCategoryName, majorFilter, StringComparison.CurrentCulture))
                .SelectMany(command => command.MinorCategoryNames)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.CurrentCulture)
                .OrderBy(name => name, StringComparer.CurrentCulture)
                .ToList();

            MinorCategoryOptions.Clear();
            MinorCategoryOptions.Add(AllCategoryOption);
            foreach (var category in minorCategories)
            {
                MinorCategoryOptions.Add(category);
            }

            if (!MinorCategoryOptions.Contains(SelectedMinorCategory))
            {
                _selectedMinorCategory = AllCategoryOption;
                OnPropertyChanged(nameof(SelectedMinorCategory));
            }
        }

        #endregion

        #region INotifyPropertyChanged

        /// <summary>
        /// プロパティ値が変更されたときに発生します。
        /// </summary>
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>
        /// <see cref="PropertyChanged"/> イベントを発火します。
        /// </summary>
        /// <param name="propertyName">変更されたプロパティ名。省略時は呼び出し元メンバ名が使われます。</param>
        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            var handler = PropertyChanged;
            handler?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        #endregion
    }
}