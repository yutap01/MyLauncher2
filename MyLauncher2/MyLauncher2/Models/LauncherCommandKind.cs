namespace MyLauncher2.Models;

/// <summary>
/// ランチャーに登録するコマンドの実行種別を表します。
/// </summary>
public enum LauncherCommandKind
{
    /// <summary>
    /// アプリケーションまたは実行ファイルの起動。
    /// </summary>
    Application = 0,

    /// <summary>
    /// フォルダ（既定エクスプローラー起動や VS Code 連携などのサブコマンド対象）。
    /// </summary>
    Folder = 1,

    /// <summary>
    /// ファイル（既定アプリ起動や「場所を開く」などのサブコマンド対象）。
    /// </summary>
    File = 2,

    /// <summary>
    /// URL（ブラウザ起動やリンクコピーなどのサブコマンド対象）。
    /// </summary>
    Url = 3,

    /// <summary>
    /// クリップボードへのテキスト格納。
    /// </summary>
    Clipboard = 4,

    /// <summary>
    /// 複数コマンドの順次実行。
    /// </summary>
    Composite = 5
}