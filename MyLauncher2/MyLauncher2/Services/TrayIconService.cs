using System.Drawing;
using System.Windows.Forms;

namespace MyLauncher2.Services;

/// <summary>
/// タスクトレイアイコンの常駐とコンテキストメニューを管理するサービス。
/// </summary>
public sealed class TrayIconService : IDisposable
{
    #region 内部クラス

    /// <summary>
    /// トレイメニューおよび通知表示で使用するラベル定数。
    /// </summary>
    private static class MenuLabels
    {
        /// <summary>
        /// 通知アイコンのツールチップ表示名。
        /// </summary>
        public const string TrayTooltip = "MyLauncher2";

        /// <summary>
        /// ランチャーを開くメニュー項目のラベル。
        /// </summary>
        public const string Open = "コマンド一覧を表示";

        /// <summary>
        /// 設定画面を開くメニュー項目のラベル。
        /// </summary>
        public const string Settings = "設定...";

        /// <summary>
        /// アプリケーションを終了するメニュー項目のラベル。
        /// </summary>
        public const string Exit = "終了";
    }

    #endregion

    #region 定数

    /// <summary>
    /// メニュー項目とコールバックを紐づける際のタグ既定値。
    /// </summary>
    private const string DefaultMenuTagPrefix = "TrayAction";

    #endregion

    #region フィールド

    /// <summary>
    /// ランチャー表示要求時に呼び出されるコールバック。
    /// </summary>
    private readonly Action _onShowRequested;

    /// <summary>
    /// 設定画面表示要求時に呼び出されるコールバック。
    /// </summary>
    private readonly Action _onSettingsRequested;

    /// <summary>
    /// アプリ終了要求時に呼び出されるコールバック。
    /// </summary>
    private readonly Action _onExitRequested;

    /// <summary>
    /// トレイ常駐用コンテキストメニュー。
    /// </summary>
    private readonly ContextMenuStrip _contextMenu;

    /// <summary>
    /// タスクトレイに表示する通知アイコン。
    /// </summary>
    private readonly NotifyIcon _notifyIcon;

    /// <summary>
    /// 破棄済みかどうかを示すフラグ。
    /// </summary>
    private bool _disposed;

    #endregion

    #region コンストラクタ

    /// <summary>
    /// <see cref="TrayIconService"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="onShowRequested">ランチャー表示要求時のコールバック。</param>
    /// <param name="onSettingsRequested">設定画面表示要求時のコールバック。</param>
    /// <param name="onExitRequested">アプリ終了要求時のコールバック。</param>
    /// <param name="icon">トレイに表示するアイコン。未指定時は既定アイコンを使用する。</param>
    public TrayIconService(
        Action onShowRequested,
        Action onSettingsRequested,
        Action onExitRequested,
        Icon? icon = null)
    {
        _onShowRequested = onShowRequested;
        _onSettingsRequested = onSettingsRequested;
        _onExitRequested = onExitRequested;

        _contextMenu = CreateContextMenu();
        _notifyIcon = CreateNotifyIcon(icon ?? SystemIcons.Application, _contextMenu);
    }

    #endregion

    #region プロパティ

    /// <summary>
    /// トレイアイコンが現在表示中かどうかを取得する。
    /// </summary>
    public bool IsVisible => !_disposed && _notifyIcon.Visible;

    #endregion

    #region メソッド

    /// <summary>
    /// タスクトレイアイコンと関連リソースを破棄する。
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        HideAndDisposeNotifyIcon();
        _contextMenu.Dispose();
    }

    /// <summary>
    /// トレイアイコン用のコンテキストメニューを生成する。
    /// </summary>
    /// <returns>構成済みの <see cref="ContextMenuStrip"/>。</returns>
    private ContextMenuStrip CreateContextMenu()
    {
        var menu = new ContextMenuStrip();

        menu.Items.Add(CreateMenuItem(MenuLabels.Open, _onShowRequested));
        menu.Items.Add(CreateMenuItem(MenuLabels.Settings, _onSettingsRequested));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(CreateMenuItem(MenuLabels.Exit, _onExitRequested));

        return menu;
    }

    /// <summary>
    /// クリックイベントを紐づけたメニュー項目を生成する。
    /// </summary>
    /// <param name="text">表示ラベル。</param>
    /// <param name="onClick">クリック時に実行する処理。</param>
    /// <returns>構成済みの <see cref="ToolStripMenuItem"/>。</returns>
    private ToolStripMenuItem CreateMenuItem(string text, Action onClick)
    {
        var item = new ToolStripMenuItem(text)
        {
            Tag = onClick,
            Name = $"{DefaultMenuTagPrefix}_{text}"
        };
        item.Click += OnMenuItemClick;
        return item;
    }

    /// <summary>
    /// タスクトレイに常駐させる <see cref="NotifyIcon"/> を生成する。
    /// </summary>
    /// <param name="icon">表示するアイコン。</param>
    /// <param name="menu">紐づけるコンテキストメニュー。</param>
    /// <returns>表示状態にした <see cref="NotifyIcon"/>。</returns>
    private NotifyIcon CreateNotifyIcon(Icon icon, ContextMenuStrip menu)
    {
        var notifyIcon = new NotifyIcon
        {
            Text = MenuLabels.TrayTooltip,
            Icon = icon,
            ContextMenuStrip = menu,
            Visible = true
        };

        notifyIcon.DoubleClick += OnNotifyIconDoubleClick;
        return notifyIcon;
    }

    /// <summary>
    /// 通知アイコンを非表示にしてから破棄する。
    /// </summary>
    private void HideAndDisposeNotifyIcon()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.DoubleClick -= OnNotifyIconDoubleClick;
        _notifyIcon.Dispose();
    }

    #endregion

    #region イベントハンドラ

    /// <summary>
    /// コンテキストメニュー項目のクリックを処理する。
    /// </summary>
    /// <param name="sender">イベント発生元のメニュー項目。</param>
    /// <param name="e">イベント引数。</param>
    private static void OnMenuItemClick(object? sender, EventArgs e)
    {
        if (sender is ToolStripMenuItem { Tag: Action onClick })
        {
            onClick();
        }
    }

    /// <summary>
    /// 通知アイコンのダブルクリックを処理する。
    /// </summary>
    /// <param name="sender">イベント発生元の通知アイコン。</param>
    /// <param name="e">イベント引数。</param>
    private void OnNotifyIconDoubleClick(object? sender, EventArgs e)
    {
        _onShowRequested();
    }

    #endregion
}