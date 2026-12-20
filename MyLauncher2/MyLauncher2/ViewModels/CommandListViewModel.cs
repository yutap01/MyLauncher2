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
        #region フィールド

        private readonly List<LauncherCommand> _allCommands = new();
        private readonly CommandUsageStatsStoreService? _usageStatsStore;
        private string _searchText = string.Empty;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// <see cref="CommandListViewModel"/> の新しいインスタンスを初期化します。
        /// </summary>
        /// <param name="usageStatsStore">使用統計ストアサービス。未指定時は <c>null</c> を使用します。</param>
        public CommandListViewModel(CommandUsageStatsStoreService? usageStatsStore = null)
        {
            // 使用統計ストアを保持し、未指定時は Title 昇順へフォールバックさせる
            _usageStatsStore = usageStatsStore;
        }

        #endregion

        #region プロパティ

        /// <summary>
        /// フィルタおよび使用統計ソートを適用した表示用コマンド一覧を取得します。
        /// </summary>
        public ObservableCollection<LauncherCommand> VisibleCommands { get; } = new();

        /// <summary>
        /// 現在の検索キーワードを取得または設定します。
        /// </summary>
        public string SearchText
        {
            get => _searchText;
            set
            {
                // 同一値の場合は不要な再評価と通知を抑止する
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

        #endregion

        #region コマンド一覧操作

        /// <summary>
        /// 元となるコマンド一覧を差し替え、現在の検索語と使用統計を反映して表示一覧を更新します。
        /// </summary>
        /// <param name="commands">反映するコマンド一覧。</param>
        public void SetCommands(IEnumerable<LauncherCommand>? commands)
        {
            // 内部保持リストを最新状態へ置き換える
            _allCommands.Clear();
            if (commands is not null)
            {
                _allCommands.AddRange(commands.Where(command => command is not null));
            }

            ApplyFilterAndSort();
        }

        /// <summary>
        /// 現在の検索語と使用統計ストアを適用して表示一覧を更新します。
        /// </summary>
        public void ApplyFilterAndSort()
        {
            // FilteringAndSorting.cs 側の共通ロジックへ集約する
            RefreshCommandCollection(
                VisibleCommands,
                _allCommands,
                SearchText,
                _usageStatsStore);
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
            // 購読者が存在する場合のみ変更通知を送出する
            var handler = PropertyChanged;
            handler?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        #endregion
    }
}