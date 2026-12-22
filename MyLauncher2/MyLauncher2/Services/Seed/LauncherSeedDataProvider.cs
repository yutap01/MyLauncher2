// ファイルパス: Services/Seed/LauncherSeedDataProvider.cs（全文）
using System;
using System.Collections.Generic;
using System.Linq;
using MyLauncher2.Models;
using MyLauncher2.Models.Seed;

namespace MyLauncher2.Services.Seed;

/// <summary>
/// 起動時仮投入用の固定データ定義と整合性検証を提供します。
/// </summary>
public static class LauncherSeedDataProvider
{
    #region 定数

    // コード長と重複検証の基準
    private const int MinCodeLength = 1;
    private const int MaxCodeLength = 2;

    #endregion

    #region 公開メソッド

    // ファイルパス: Services/Seed/LauncherSeedDataProvider.cs（部分差し替え）
    /// <summary>
    /// 固定データカタログを生成します。
    /// </summary>
    /// <returns>検証済みの <see cref="LauncherSeedCatalog"/>。</returns>
    public static LauncherSeedCatalog CreateCatalog()
    {
        // 大分類（単体登録）
        var majorCategories = new[]
        {
        new MajorCategorySeed { Id = "maj-dev", Code = "D", Name = "開発" },
        new MajorCategorySeed { Id = "maj-life", Code = "L", Name = "生活・資料" },
    };

        // 小分類（大分類を参照）
        var minorCategories = new[]
        {
        new MinorCategorySeed { Id = "min-ide", MajorCategoryId = "maj-dev", Code = "ID", Name = "エディタ・IDE" },
        new MinorCategorySeed { Id = "min-git", MajorCategoryId = "maj-dev", Code = "GT", Name = "Git・ツール" },
        new MinorCategorySeed { Id = "min-doc", MajorCategoryId = "maj-life", Code = "DC", Name = "ドキュメント" },
    };

        // コマンド（初回起動直後でも実行できる既定値を投入）
        var commands = new[]
        {
        new CommandSeedItem
        {
            Code = "NT",
            Command = new LauncherCommand
            {
                Id = "cmd-notepad",
                Title = "メモ帳",
                Kind = LauncherCommandKind.Application,
                Target = "notepad.exe"
            },
        },
        new CommandSeedItem
        {
            Code = "EX",
            Command = new LauncherCommand
            {
                Id = "cmd-explorer",
                Title = "エクスプローラー",
                Kind = LauncherCommandKind.Application,
                Target = "explorer.exe"
            },
        },
        new CommandSeedItem
        {
            Code = "PS",
            Command = new LauncherCommand
            {
                Id = "cmd-powershell",
                Title = "PowerShell",
                Kind = LauncherCommandKind.Application,
                Target = "powershell.exe"
            },
        },
        new CommandSeedItem
        {
            Code = "GH",
            Command = new LauncherCommand
            {
                Id = "cmd-github",
                Title = "GitHub",
                Kind = LauncherCommandKind.Url,
                Target = "https://github.com/"
            },
        },
        new CommandSeedItem
        {
            Code = "ML",
            Command = new LauncherCommand
            {
                Id = "cmd-learn",
                Title = "Microsoft Learn",
                Kind = LauncherCommandKind.Url,
                Target = "https://learn.microsoft.com/"
            },
        },
        new CommandSeedItem
        {
            Code = "CP",
            Command = new LauncherCommand
            {
                Id = "cmd-clipboard-mail",
                Title = "定型文（メール）",
                Kind = LauncherCommandKind.Clipboard,
                Target = "お世話になっております。ご確認よろしくお願いいたします。"
            },
        },
        new CommandSeedItem
        {
            Code = "TG",
            Command = new LauncherCommand
            {
                Id = "cmd-clipboard-thanks",
                Title = "定型文（お礼）",
                Kind = LauncherCommandKind.Clipboard,
                Target = "ありがとうございます。引き続きよろしくお願いいたします。"
            },
        },
    };

        // 小分類 ↔ Command の多対多紐付け
        var assignments = new[]
        {
        new MinorCommandAssignmentSeed("min-ide", "cmd-powershell"),
        new MinorCommandAssignmentSeed("min-git", "cmd-powershell"),
        new MinorCommandAssignmentSeed("min-git", "cmd-github"),
        new MinorCommandAssignmentSeed("min-doc", "cmd-notepad"),
        new MinorCommandAssignmentSeed("min-doc", "cmd-explorer"),
        new MinorCommandAssignmentSeed("min-doc", "cmd-learn"),
        new MinorCommandAssignmentSeed("min-doc", "cmd-clipboard-mail"),
        new MinorCommandAssignmentSeed("min-doc", "cmd-clipboard-thanks"),
    };

        var catalog = new LauncherSeedCatalog
        {
            MajorCategories = majorCategories,
            MinorCategories = minorCategories,
            Commands = commands,
            Assignments = assignments,
        };

        ValidateCatalog(catalog);
        return catalog;
    }

    /// <summary>
    /// 固定データカタログのコード長・重複・参照整合性を検証します。
    /// </summary>
    /// <param name="catalog">検証対象のカタログ。</param>
    public static void ValidateCatalog(LauncherSeedCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        // 大分類の ID・コード検証
        var majorIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ValidateCodes(
            catalog.MajorCategories.Select(x => x.Code),
            "MajorCategory");
        foreach (var major in catalog.MajorCategories)
        {
            EnsureUniqueId(majorIds, major.Id, "MajorCategory");
        }

        // 小分類の ID・コード・親大分類参照検証
        var minorIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ValidateCodes(
            catalog.MinorCategories.Select(x => x.Code),
            "MinorCategory");
        foreach (var minor in catalog.MinorCategories)
        {
            EnsureUniqueId(minorIds, minor.Id, "MinorCategory");
            if (!majorIds.Contains(minor.MajorCategoryId))
            {
                throw new InvalidOperationException(
                    $"MinorCategory '{minor.Id}' references unknown MajorCategoryId '{minor.MajorCategoryId}'.");
            }
        }

        // コマンドの ID・コード検証
        var commandIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ValidateCodes(
            catalog.Commands.Select(x => x.Code),
            "Command");
        foreach (var item in catalog.Commands)
        {
            EnsureUniqueId(commandIds, item.Command.Id, "Command");
        }

        // 多対多紐付けの参照整合性と重複検証
        var assignmentSet = new HashSet<MinorCommandAssignmentSeed>();
        foreach (var assignment in catalog.Assignments)
        {
            if (!minorIds.Contains(assignment.MinorCategoryId))
            {
                throw new InvalidOperationException(
                    $"Assignment references unknown MinorCategoryId '{assignment.MinorCategoryId}'.");
            }

            if (!commandIds.Contains(assignment.CommandId))
            {
                throw new InvalidOperationException(
                    $"Assignment references unknown CommandId '{assignment.CommandId}'.");
            }

            if (!assignmentSet.Add(assignment))
            {
                throw new InvalidOperationException(
                    $"Duplicate assignment: MinorCategoryId='{assignment.MinorCategoryId}', CommandId='{assignment.CommandId}'.");
            }
        }
    }

    #endregion

    #region 内部ヘルパー

    /// <summary>
    /// 1〜2文字のアルファベットコード形式と重複を検証します。
    /// </summary>
    private static void ValidateCodes(IEnumerable<string> codes, string scope)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in codes)
        {
            var code = raw?.Trim().ToUpperInvariant() ?? string.Empty;
            if (code.Length is < MinCodeLength or > MaxCodeLength || !code.All(char.IsAsciiLetter))
            {
                throw new InvalidOperationException(
                    $"{scope} code '{raw}' must be 1-2 ASCII letters.");
            }

            if (!seen.Add(code))
            {
                throw new InvalidOperationException($"Duplicate {scope} code '{code}'.");
            }
        }
    }

    /// <summary>
    /// 一意識別子の重複を検証します。
    /// </summary>
    private static void EnsureUniqueId(HashSet<string> seenIds, string id, string scope)
    {
        if (string.IsNullOrWhiteSpace(id) || !seenIds.Add(id))
        {
            throw new InvalidOperationException($"Duplicate or empty {scope} Id '{id}'.");
        }
    }

    #endregion
}