// ファイルパス: Models/Seed/LauncherSeedModels.cs（全文）
using System;
using System.Collections.Generic;

namespace MyLauncher2.Models.Seed;

/// <summary>
/// ランチャーの起動時固定データセットを表します。
/// </summary>
public sealed class LauncherSeedCatalog
{
    #region プロパティ

    /// <summary>
    /// 単体登録する大分類一覧を取得または初期化します。
    /// </summary>
    public IReadOnlyList<MajorCategorySeed> MajorCategories { get; init; } = Array.Empty<MajorCategorySeed>();

    /// <summary>
    /// 大分類を参照する小分類一覧を取得または初期化します。
    /// </summary>
    public IReadOnlyList<MinorCategorySeed> MinorCategories { get; init; } = Array.Empty<MinorCategorySeed>();

    /// <summary>
    /// 単体登録するコマンド一覧を取得または初期化します。
    /// </summary>
    public IReadOnlyList<CommandSeedItem> Commands { get; init; } = Array.Empty<CommandSeedItem>();

    /// <summary>
    /// 小分類とコマンドの多対多紐付け一覧を取得または初期化します。
    /// </summary>
    public IReadOnlyList<MinorCommandAssignmentSeed> Assignments { get; init; } = Array.Empty<MinorCommandAssignmentSeed>();

    #endregion
}

/// <summary>
/// 大分類の固定定義を表します。
/// </summary>
public sealed class MajorCategorySeed
{
    #region プロパティ

    /// <summary>
    /// 大分類の一意識別子を取得または初期化します。
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// 1〜2文字の選択コードを取得または初期化します。
    /// </summary>
    public required string Code { get; init; }

    /// <summary>
    /// 表示名を取得または初期化します。
    /// </summary>
    public required string Name { get; init; }

    #endregion
}

/// <summary>
/// 小分類の固定定義を表します。
/// </summary>
public sealed class MinorCategorySeed
{
    #region プロパティ

    /// <summary>
    /// 小分類の一意識別子を取得または初期化します。
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// 所属先の大分類 ID を取得または初期化します。
    /// </summary>
    public required string MajorCategoryId { get; init; }

    /// <summary>
    /// 1〜2文字の選択コードを取得または初期化します。
    /// </summary>
    public required string Code { get; init; }

    /// <summary>
    /// 表示名を取得または初期化します。
    /// </summary>
    public required string Name { get; init; }

    #endregion
}

/// <summary>
/// 単体登録するコマンドと選択コードの固定定義を表します。
/// </summary>
public sealed class CommandSeedItem
{
    #region プロパティ

    /// <summary>
    /// 1〜2文字の選択コードを取得または初期化します。
    /// </summary>
    public required string Code { get; init; }

    /// <summary>
    /// 格納する <see cref="LauncherCommand"/> インスタンスを取得または初期化します。
    /// </summary>
    public required LauncherCommand Command { get; init; }

    #endregion
}

/// <summary>
/// 小分類とコマンドの多対多紐付けを表します。
/// </summary>
/// <param name="MinorCategoryId">小分類 ID。</param>
/// <param name="CommandId">コマンド ID。</param>
public readonly record struct MinorCommandAssignmentSeed(string MinorCategoryId, string CommandId);