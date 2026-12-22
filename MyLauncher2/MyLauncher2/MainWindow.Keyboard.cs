using System.Windows;
using System.Windows.Input;

namespace MyLauncher2.Views
{
    /// <summary>
    /// ランチャーウィンドウのフォーカス制御および Esc 操作を担当します。
    /// </summary>
    public partial class MainWindow : Window
    {
        #region フォーカス制御

        /// <summary>
        /// 再表示後に検索用テキストボックスへ入力フォーカスを復帰します。
        /// </summary>
        /// <param name="selectAll">既存テキストを全選択する場合は <c>true</c>。</param>
        /// <param name="clearText">フォーカス前に検索語を空にする場合は <c>true</c>。</param>
        public void FocusCodeInputBox(bool selectAll = true, bool clearText = false)
        {
            // ウィンドウのアクティブ化完了後にフォーカスを当てて取りこぼしを防ぐ
            Dispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Input,
                new Action(() =>
                {
                    if (FindName("CodeInputBox") is not System.Windows.Controls.TextBox searchBox)
                    {
                        return;
                    }

                    if (clearText && DataContext is ViewModels.CommandListViewModel vm)
                    {
                        vm.SearchText = string.Empty;
                    }

                    searchBox.Focus();
                    Keyboard.Focus(searchBox);

                    if (selectAll && !string.IsNullOrEmpty(searchBox.Text))
                    {
                        searchBox.SelectAll();
                    }
                }));
        }

        #endregion

        #region キーボード操作

        /// <summary>
        /// ウィンドウのキー押下を前処理し、Escape による非表示を制御します。
        /// </summary>
        /// <param name="e">キーボードイベント引数。</param>
        protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
        {
            // IME 変換中や修飾キー併用時は非表示トリガにしない
            if (e.Key == Key.ImeProcessed || Keyboard.Modifiers != ModifierKeys.None)
            {
                base.OnPreviewKeyDown(e);
                return;
            }

            if (e.Key == Key.Escape)
            {
                // 検索語が残っていればクリアを優先し、空なら非表示にする
                if (DataContext is ViewModels.CommandListViewModel vm && !string.IsNullOrEmpty(vm.SearchText))
                {
                    vm.SearchText = string.Empty;
                    e.Handled = true;
                    return;
                }

                Hide();
                e.Handled = true;
                return;
            }

            base.OnPreviewKeyDown(e);
        }

        #endregion
    }
}