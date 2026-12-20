using System.Linq;
using MyLauncher2.Models;

namespace MyLauncher2.Models;

#region コマンドアイコン用パス解決

/// <summary>LauncherCommand からアイコン取得用の代表パスを解決する拡張メソッド群。</summary>
public static class LauncherCommandIconExtensions
{
    /// <summary>アイコン取得・キャッシュ無効化に利用する代表パスを返す。</summary>
    /// <param name="command">対象コマンド。</param>
    /// <returns>対象パス（該当しない種別は null）。</returns>
    public static string? GetIconTargetPath(this LauncherCommand command)
    {
        // 種別ごとの実際のプロパティ名へ合わせて取得する
        return command.Kind switch
        {
            LauncherCommandKind.Application => command.Target, // 実際のプロパティ名（例: Path / ExecutablePath）へ置換
            LauncherCommandKind.Folder => command.Target,      // 実際のプロパティ名へ置換
            LauncherCommandKind.File => command.Target,        // 実際のプロパティ名へ置換
            LauncherCommandKind.Composite => command.Steps?.FirstOrDefault()?.Target,
            _ => null
        };
    }
}

#endregion