using System;
using System.Collections.Generic;
using System.Linq;
using MyLauncher2.Models;
using MyLauncher2.Models.Seed;
using MyLauncher2.Services;
using MyLauncher2.Services.Seed;

namespace MyLauncher2;

/// <summary>
/// コマンドストアの初期化、固定データ仮投入、および CRUD 永続化を担当する部分クラスです。
/// </summary>
public partial class App
{
    #region フィールド

    /// <summary>
    /// コマンド永続化ストアのインスタンスです。
    /// </summary>
    private CommandStoreService? _commandStoreService;

    /// <summary>
    /// メモリ上で管理するコマンドドキュメントです。
    /// </summary>
    private CommandsDocument? _commandsDocument;

    /// <summary>
    /// 起動時仮投入・整合性検証に用いる固定データカタログです。
    /// </summary>
    private LauncherSeedCatalog? _seedCatalog;

    #endregion

    #region 初期化・CRUD

    /// <summary>
    /// 起動時検証用に固定データカタログを生成して保持します。
    /// </summary>
    private void PrepareSeedCatalogForStartup()
    {
        // 実在するストア反映APIへ接続するまでは、メモリ上の整合性検証のみ行う
        _seedCatalog = LauncherSeedDataProvider.CreateCatalog();
    }

    /// <summary>
    /// <see cref="CommandStoreService"/> を初期化し、<c>Commands.json</c> または固定データをメモリへ読み込みます。
    /// </summary>
    private void InitializeCommandStore()
    {
        // 永続化先パスを解決してストアを初期化する（既存コンストラクタに合わせて調整）
        var commandsPath = ResolveAppDataFilePath(CommandsFileName);
        _commandStoreService = new CommandStoreService(commandsPath);

        // 既存ストアからドキュメントを読み込む（未作成・null 時は既定ドキュメントを使用）
        var document = _commandStoreService.Load() ?? new CommandsDocument();
        _commandsDocument = document;

        var seedCatalog = LauncherSeedDataProvider.CreateCatalog();

        // 既存データへカテゴリ階層を補完する
        var enriched = EnrichCommandsFromSeedCatalog(_commandsDocument, seedCatalog);

        // コマンドが空の場合のみ固定データを投入し、初期状態を永続化する
        if (_commandsDocument.Commands.Count == 0)
        {
            ApplySeedCatalogToMemory(seedCatalog, _commandsDocument);
            enriched = true;
        }

        // カテゴリ定義をシードと既存コマンドから補完する
        var categoriesUpdated = EnsureCategoryDefinitions(_commandsDocument, seedCatalog);
        if (enriched || categoriesUpdated)
        {
            PersistCommandsWithBackup();
        }
    }

    /// <summary>
    /// メモリ上の最新コマンド一覧スナップショットを取得します。
    /// </summary>
    /// <returns>現在のコマンド一覧。未初期化時は空配列。</returns>
    public IReadOnlyList<LauncherCommand> GetCommandsSnapshot()
    {
        if (_commandsDocument is null)
        {
            return Array.Empty<LauncherCommand>();
        }

        return _commandsDocument.Commands.ToList();
    }

    /// <summary>
    /// 大分類定義のスナップショットを取得します。
    /// </summary>
    public IReadOnlyList<CommandMajorCategory> GetMajorCategoriesSnapshot()
    {
        if (_commandsDocument is null)
        {
            return Array.Empty<CommandMajorCategory>();
        }

        return _commandsDocument.MajorCategories
            .Select(item => new CommandMajorCategory { Id = item.Id, Name = item.Name })
            .ToList();
    }

    /// <summary>
    /// 小分類定義のスナップショットを取得します。
    /// </summary>
    public IReadOnlyList<CommandMinorCategory> GetMinorCategoriesSnapshot()
    {
        if (_commandsDocument is null)
        {
            return Array.Empty<CommandMinorCategory>();
        }

        return _commandsDocument.MinorCategories
            .Select(item => new CommandMinorCategory
            {
                Id = item.Id,
                MajorCategoryId = item.MajorCategoryId,
                Name = item.Name
            })
            .ToList();
    }

    /// <summary>
    /// 大分類を追加して保存します。
    /// </summary>
    public bool AddMajorCategoryAndSave(string name)
    {
        if (_commandsDocument is null)
        {
            return false;
        }

        var trimmed = name?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return false;
        }

        if (_commandsDocument.MajorCategories.Any(item => string.Equals(item.Name, trimmed, StringComparison.CurrentCulture)))
        {
            return false;
        }

        _commandsDocument.MajorCategories.Add(new CommandMajorCategory
        {
            Id = NormalizeCategoryId("maj", trimmed),
            Name = trimmed
        });

        PersistCommandsWithBackup();
        RefreshCommandListViewModel();
        return true;
    }

    /// <summary>
    /// 指定大分類に小分類を追加して保存します。
    /// </summary>
    public bool AddMinorCategoryAndSave(string majorCategoryId, string name)
    {
        if (_commandsDocument is null)
        {
            return false;
        }

        var normalizedMajorId = majorCategoryId?.Trim();
        var trimmedName = name?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedMajorId) || string.IsNullOrWhiteSpace(trimmedName))
        {
            return false;
        }

        var major = _commandsDocument.MajorCategories.FirstOrDefault(item => string.Equals(item.Id, normalizedMajorId, StringComparison.OrdinalIgnoreCase));
        if (major is null)
        {
            return false;
        }

        if (_commandsDocument.MinorCategories.Any(item =>
            string.Equals(item.MajorCategoryId, normalizedMajorId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(item.Name, trimmedName, StringComparison.CurrentCulture)))
        {
            return false;
        }

        _commandsDocument.MinorCategories.Add(new CommandMinorCategory
        {
            Id = NormalizeCategoryId("min", $"{major.Name}-{trimmedName}"),
            MajorCategoryId = normalizedMajorId,
            Name = trimmedName
        });

        PersistCommandsWithBackup();
        RefreshCommandListViewModel();
        return true;
    }

    /// <summary>
    /// 大分類名を更新して保存します。
    /// </summary>
    public bool UpdateMajorCategoryAndSave(string majorCategoryId, string name)
    {
        if (_commandsDocument is null)
        {
            return false;
        }

        var normalizedMajorId = majorCategoryId?.Trim();
        var trimmedName = name?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedMajorId) || string.IsNullOrWhiteSpace(trimmedName))
        {
            return false;
        }

        var major = _commandsDocument.MajorCategories.FirstOrDefault(item => string.Equals(item.Id, normalizedMajorId, StringComparison.OrdinalIgnoreCase));
        if (major is null)
        {
            return false;
        }

        if (_commandsDocument.MajorCategories.Any(item =>
            !string.Equals(item.Id, normalizedMajorId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(item.Name, trimmedName, StringComparison.CurrentCulture)))
        {
            return false;
        }

        major.Name = trimmedName;
        foreach (var command in _commandsDocument.Commands.Where(command => string.Equals(command.MajorCategoryId, normalizedMajorId, StringComparison.OrdinalIgnoreCase)))
        {
            command.MajorCategoryName = trimmedName;
        }

        PersistCommandsWithBackup();
        RefreshCommandListViewModel();
        return true;
    }

    /// <summary>
    /// 小分類名を更新して保存します。
    /// </summary>
    public bool UpdateMinorCategoryAndSave(string minorCategoryId, string name)
    {
        if (_commandsDocument is null)
        {
            return false;
        }

        var normalizedMinorId = minorCategoryId?.Trim();
        var trimmedName = name?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedMinorId) || string.IsNullOrWhiteSpace(trimmedName))
        {
            return false;
        }

        var minor = _commandsDocument.MinorCategories.FirstOrDefault(item => string.Equals(item.Id, normalizedMinorId, StringComparison.OrdinalIgnoreCase));
        if (minor is null)
        {
            return false;
        }

        if (_commandsDocument.MinorCategories.Any(item =>
            !string.Equals(item.Id, normalizedMinorId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(item.MajorCategoryId, minor.MajorCategoryId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(item.Name, trimmedName, StringComparison.CurrentCulture)))
        {
            return false;
        }

        minor.Name = trimmedName;

        foreach (var command in _commandsDocument.Commands)
        {
            for (var index = 0; index < command.MinorCategoryIds.Count; index++)
            {
                if (!string.Equals(command.MinorCategoryIds[index], normalizedMinorId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (index < command.MinorCategoryNames.Count)
                {
                    command.MinorCategoryNames[index] = trimmedName;
                }
                else
                {
                    command.MinorCategoryNames.Add(trimmedName);
                }
            }
        }

        PersistCommandsWithBackup();
        RefreshCommandListViewModel();
        return true;
    }

    /// <summary>
    /// 大分類を削除して保存します（配下小分類も削除）。
    /// </summary>
    public bool RemoveMajorCategoryAndSave(string majorCategoryId)
    {
        if (_commandsDocument is null || string.IsNullOrWhiteSpace(majorCategoryId))
        {
            return false;
        }

        var normalizedMajorId = majorCategoryId.Trim();
        var removedMajor = _commandsDocument.MajorCategories.RemoveAll(item => string.Equals(item.Id, normalizedMajorId, StringComparison.OrdinalIgnoreCase));
        if (removedMajor <= 0)
        {
            return false;
        }

        var removedMinorIds = _commandsDocument.MinorCategories
            .Where(item => string.Equals(item.MajorCategoryId, normalizedMajorId, StringComparison.OrdinalIgnoreCase))
            .Select(item => item.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        _commandsDocument.MinorCategories.RemoveAll(item => string.Equals(item.MajorCategoryId, normalizedMajorId, StringComparison.OrdinalIgnoreCase));

        foreach (var command in _commandsDocument.Commands)
        {
            if (string.Equals(command.MajorCategoryId, normalizedMajorId, StringComparison.OrdinalIgnoreCase))
            {
                command.MajorCategoryId = null;
                command.MajorCategoryName = null;
            }

            if (removedMinorIds.Count > 0)
            {
                RemoveMinorReferences(command, removedMinorIds);
            }
        }

        PersistCommandsWithBackup();
        RefreshCommandListViewModel();
        return true;
    }

    /// <summary>
    /// 小分類を削除して保存します。
    /// </summary>
    public bool RemoveMinorCategoryAndSave(string minorCategoryId)
    {
        if (_commandsDocument is null || string.IsNullOrWhiteSpace(minorCategoryId))
        {
            return false;
        }

        var normalizedMinorId = minorCategoryId.Trim();
        var removed = _commandsDocument.MinorCategories.RemoveAll(item => string.Equals(item.Id, normalizedMinorId, StringComparison.OrdinalIgnoreCase));
        if (removed <= 0)
        {
            return false;
        }

        var removedMinorIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { normalizedMinorId };
        foreach (var command in _commandsDocument.Commands)
        {
            RemoveMinorReferences(command, removedMinorIds);
        }

        PersistCommandsWithBackup();
        RefreshCommandListViewModel();
        return true;
    }

    /// <summary>
    /// コマンドから指定小分類参照を取り除きます。
    /// </summary>
    private static void RemoveMinorReferences(LauncherCommand command, HashSet<string> removedMinorIds)
    {
        if (command.MinorCategoryIds.Count == 0)
        {
            return;
        }

        var keptIds = new List<string>();
        var keptNames = new List<string>();

        for (var index = 0; index < command.MinorCategoryIds.Count; index++)
        {
            var minorId = command.MinorCategoryIds[index];
            if (removedMinorIds.Contains(minorId))
            {
                continue;
            }

            keptIds.Add(minorId);
            if (index < command.MinorCategoryNames.Count)
            {
                keptNames.Add(command.MinorCategoryNames[index]);
            }
        }

        command.MinorCategoryIds = keptIds;
        command.MinorCategoryNames = keptNames;
    }

    /// <summary>
    /// 既存コマンドへシード定義の大分類・小分類情報を補完します。
    /// </summary>
    /// <param name="targetDocument">補完対象ドキュメント。</param>
    /// <param name="catalog">シードカタログ。</param>
    private static bool EnrichCommandsFromSeedCatalog(CommandsDocument targetDocument, LauncherSeedCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(targetDocument);
        ArgumentNullException.ThrowIfNull(catalog);

        var majorById = catalog.MajorCategories
            .ToDictionary(item => item.Id, item => item, StringComparer.OrdinalIgnoreCase);

        var minorById = catalog.MinorCategories
            .ToDictionary(item => item.Id, item => item, StringComparer.OrdinalIgnoreCase);

        var minorIdsByCommandId = catalog.Assignments
            .GroupBy(item => item.CommandId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.Select(item => item.MinorCategoryId).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                StringComparer.OrdinalIgnoreCase);

        var updated = false;
        foreach (var command in targetDocument.Commands)
        {
            if (command is null)
            {
                continue;
            }

            updated |= ApplySeedHierarchyForCommand(command, majorById, minorById, minorIdsByCommandId);
        }

        return updated;
    }

    /// <summary>
    /// 固定データカタログをメモリ上の <see cref="CommandsDocument"/> へ反映します。
    /// </summary>
    /// <param name="catalog">反映する固定データカタログ。</param>
    /// <param name="targetDocument">反映先のドキュメント。</param>
    private void ApplySeedCatalogToMemory(LauncherSeedCatalog catalog, CommandsDocument targetDocument)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(targetDocument);

        // 後続の参照・検証用にカタログを保持する
        _seedCatalog = catalog;

        var majorById = catalog.MajorCategories
            .ToDictionary(item => item.Id, item => item, StringComparer.OrdinalIgnoreCase);

        var minorById = catalog.MinorCategories
            .ToDictionary(item => item.Id, item => item, StringComparer.OrdinalIgnoreCase);

        var minorIdsByCommandId = catalog.Assignments
            .GroupBy(item => item.CommandId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.Select(item => item.MinorCategoryId).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                StringComparer.OrdinalIgnoreCase);

        // 重複を避けつつ固定コマンドをメモリ上へ投入する（ディスク自動保存はしない）
        var existingIds = targetDocument.Commands.Select(command => command.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var item in catalog.Commands)
        {
            if (existingIds.Add(item.Command.Id))
            {
                ApplySeedHierarchyForCommand(item.Command, majorById, minorById, minorIdsByCommandId);
                targetDocument.Commands.Add(item.Command);
            }
        }
    }

    /// <summary>
    /// シード定義からコマンドへ大分類・小分類情報を反映します。
    /// </summary>
    /// <param name="command">反映対象コマンド。</param>
    /// <param name="majorById">大分類辞書。</param>
    /// <param name="minorById">小分類辞書。</param>
    /// <param name="minorIdsByCommandId">コマンドID別小分類ID辞書。</param>
    /// <returns>反映結果が変更された場合は <c>true</c>。</returns>
    private static bool ApplySeedHierarchyForCommand(
        LauncherCommand command,
        IReadOnlyDictionary<string, MajorCategorySeed> majorById,
        IReadOnlyDictionary<string, MinorCategorySeed> minorById,
        IReadOnlyDictionary<string, List<string>> minorIdsByCommandId)
    {
        if (command is null)
        {
            return false;
        }

        if (!minorIdsByCommandId.TryGetValue(command.Id, out var minorIds) || minorIds.Count == 0)
        {
            return false;
        }

        var resolvedMinorIds = minorIds
            .Where(minorById.ContainsKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var resolvedMinorNames = resolvedMinorIds
            .Select(minorId => minorById[minorId].Name)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var majorCategory = resolvedMinorIds
            .Select(minorId => minorById[minorId].MajorCategoryId)
            .Select(majorId => majorById.TryGetValue(majorId, out var major) ? major : null)
            .FirstOrDefault(major => major is not null);

        var majorCategoryId = majorCategory?.Id;
        var majorCategoryName = majorCategory?.Name;

        var changed = false;

        if (!string.Equals(command.MajorCategoryId, majorCategoryId, StringComparison.OrdinalIgnoreCase))
        {
            command.MajorCategoryId = majorCategoryId;
            changed = true;
        }

        if (!string.Equals(command.MajorCategoryName, majorCategoryName, StringComparison.Ordinal))
        {
            command.MajorCategoryName = majorCategoryName;
            changed = true;
        }

        if (!command.MinorCategoryIds.SequenceEqual(resolvedMinorIds, StringComparer.OrdinalIgnoreCase))
        {
            command.MinorCategoryIds = resolvedMinorIds;
            changed = true;
        }

        if (!command.MinorCategoryNames.SequenceEqual(resolvedMinorNames, StringComparer.Ordinal))
        {
            command.MinorCategoryNames = resolvedMinorNames;
            changed = true;
        }

        return changed;
    }

    /// <summary>
    /// カテゴリ定義をシードと既存コマンドから補完します。
    /// </summary>
    private static bool EnsureCategoryDefinitions(CommandsDocument document, LauncherSeedCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);

        var changed = false;

        document.MajorCategories ??= new List<CommandMajorCategory>();
        document.MinorCategories ??= new List<CommandMinorCategory>();

        foreach (var major in catalog.MajorCategories)
        {
            if (document.MajorCategories.Any(item => string.Equals(item.Id, major.Id, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            document.MajorCategories.Add(new CommandMajorCategory { Id = major.Id, Name = major.Name });
            changed = true;
        }

        foreach (var minor in catalog.MinorCategories)
        {
            if (document.MinorCategories.Any(item => string.Equals(item.Id, minor.Id, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            document.MinorCategories.Add(new CommandMinorCategory
            {
                Id = minor.Id,
                MajorCategoryId = minor.MajorCategoryId,
                Name = minor.Name
            });
            changed = true;
        }

        foreach (var command in document.Commands)
        {
            if (command is null || string.IsNullOrWhiteSpace(command.MajorCategoryName))
            {
                continue;
            }

            var majorId = command.MajorCategoryId;
            if (string.IsNullOrWhiteSpace(majorId))
            {
                majorId = NormalizeCategoryId("maj", command.MajorCategoryName);
                command.MajorCategoryId = majorId;
                changed = true;
            }

            var major = document.MajorCategories.FirstOrDefault(item => string.Equals(item.Id, majorId, StringComparison.OrdinalIgnoreCase));
            if (major is null)
            {
                document.MajorCategories.Add(new CommandMajorCategory { Id = majorId, Name = command.MajorCategoryName });
                changed = true;
            }

            for (var index = 0; index < command.MinorCategoryNames.Count; index++)
            {
                var minorName = command.MinorCategoryNames[index];
                if (string.IsNullOrWhiteSpace(minorName))
                {
                    continue;
                }

                var minorId = index < command.MinorCategoryIds.Count && !string.IsNullOrWhiteSpace(command.MinorCategoryIds[index])
                    ? command.MinorCategoryIds[index]
                    : NormalizeCategoryId("min", $"{command.MajorCategoryName}-{minorName}");

                if (index >= command.MinorCategoryIds.Count)
                {
                    command.MinorCategoryIds.Add(minorId);
                    changed = true;
                }

                if (document.MinorCategories.Any(item => string.Equals(item.Id, minorId, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                document.MinorCategories.Add(new CommandMinorCategory
                {
                    Id = minorId,
                    MajorCategoryId = majorId,
                    Name = minorName
                });
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>
    /// 表示名から保存用カテゴリ ID を生成します。
    /// </summary>
    private static string NormalizeCategoryId(string prefix, string rawName)
    {
        var sanitized = new string(rawName
            .Trim()
            .ToLowerInvariant()
            .Where(character => char.IsAsciiLetterOrDigit(character) || character == '-')
            .ToArray());

        if (string.IsNullOrWhiteSpace(sanitized))
        {
            sanitized = Guid.NewGuid().ToString("N")[..8];
        }

        return $"{prefix}-{sanitized}";
    }

    /// <summary>
    /// コマンドを追加し、毎回 <c>Commands.json</c> の保存と1世代バックアップ更新を行います。
    /// </summary>
    /// <param name="command">追加するコマンド。</param>
    public void AddCommandAndSave(LauncherCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (_commandsDocument is null)
        {
            return;
        }

        // メモリ上の定義を更新した直後にバックアップ付きで永続化する
        _commandsDocument.Commands.Add(command);
        EnsureCategoryDefinitions(_commandsDocument, _seedCatalog ?? LauncherSeedDataProvider.CreateCatalog());
        PersistCommandsWithBackup();
        RefreshCommandListViewModel();
    }

    /// <summary>
    /// 既存コマンドを更新し、毎回 <c>Commands.json</c> の保存と1世代バックアップ更新を行います。
    /// </summary>
    /// <param name="command">更新後のコマンド（<see cref="LauncherCommand.Id"/> で対象を特定）。</param>
    /// <returns>対象が見つかり更新・保存できた場合は <c>true</c>。</returns>
    public bool UpdateCommandAndSave(LauncherCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (_commandsDocument is null)
        {
            return false;
        }

        // ID 一致する要素を探して差し替える（変更前コマンドを退避）
        var index = _commandsDocument.Commands.FindIndex(item => item.Id == command.Id);
        if (index < 0)
        {
            return false;
        }

        var previousCommand = _commandsDocument.Commands[index];

        // 差し替え完了後に設定とバックアップを更新する
        _commandsDocument.Commands[index] = command;
        EnsureCategoryDefinitions(_commandsDocument, _seedCatalog ?? LauncherSeedDataProvider.CreateCatalog());
        PersistCommandsWithBackup();

        // 更新前後のコマンドから抽出したパス双方のキャッシュを無効化する
        var pathsToInvalidate = ExtractIconTargetPaths(previousCommand)
            .Concat(ExtractIconTargetPaths(command));
        InvalidateIconCacheForPaths(pathsToInvalidate);
        RefreshCommandListViewModel();
        return true;
    }

    /// <summary>
    /// 指定 ID のコマンドを削除し、毎回 <c>Commands.json</c> の保存と1世代バックアップ更新、およびアイコンキャッシュの無効化を行います。
    /// </summary>
    /// <param name="commandId">削除するコマンドの ID。</param>
    /// <returns>対象が見つかり削除・保存できた場合は <c>true</c>。</returns>
    public bool RemoveCommandAndSave(string commandId)
    {
        if (string.IsNullOrWhiteSpace(commandId) || _commandsDocument is null)
        {
            return false;
        }

        // 削除後に参照できないため、対象コマンド群を先に控える
        var removedCommands = _commandsDocument.Commands
            .Where(item => item.Id == commandId)
            .ToList();

        // 対象が存在しない場合は不要なディスク書き込みを避ける
        var removedCount = _commandsDocument.Commands.RemoveAll(item => item.Id == commandId);
        if (removedCount <= 0)
        {
            return false;
        }

        // 削除結果を即座に反映してからアイコンキャッシュを失効する
        PersistCommandsWithBackup();
        var pathsToInvalidate = removedCommands.SelectMany(ExtractIconTargetPaths);
        InvalidateIconCacheForPaths(pathsToInvalidate);
        RefreshCommandListViewModel();
        return true;
    }

    /// <summary>
    /// <see cref="LauncherCommand"/> からアイコンキャッシュ無効化対象となるパスを抽出します。
    /// </summary>
    /// <param name="command">対象コマンド。</param>
    /// <returns>失効対象パスの列挙。</returns>
    private static System.Collections.Generic.IEnumerable<string> ExtractIconTargetPaths(LauncherCommand command)
    {
        if (command is null)
        {
            yield break;
        }

        switch (command.Kind)
        {
            case LauncherCommandKind.Application:
            case LauncherCommandKind.File:
            case LauncherCommandKind.Folder:
                // 実在する起動先プロパティ名へ差し替える（例: Target / Path / ExecutablePath）
                if (!string.IsNullOrWhiteSpace(command.Target))
                {
                    yield return command.Target;
                }
                break;

            case LauncherCommandKind.Composite:
                // Composite ステップにパスを保持している場合はここへ追加する
                break;

            case LauncherCommandKind.Url:
            case LauncherCommandKind.Clipboard:
            default:
                yield break;
        }
    }

    /// <summary>
    /// 指定された複数パスのアイコンキャッシュを重複なく無効化します。
    /// </summary>
    private void InvalidateIconCacheForPaths(params string?[] targetPaths)
    {
        InvalidateIconCacheForPaths((System.Collections.Generic.IEnumerable<string?>)targetPaths);
    }

    /// <summary>
    /// コレクション内の対象パスについて、アイコンキャッシュを無効化します。
    /// </summary>
    private void InvalidateIconCacheForPaths(System.Collections.Generic.IEnumerable<string?> targetPaths)
    {
        if (_iconCacheService is null)
        {
            return;
        }

        // 同一パスの連続無効化を避ける
        var distinctPaths = targetPaths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var path in distinctPaths)
        {
            _iconCacheService.Invalidate(path);
        }
    }

    /// <summary>
    /// メモリ上のコマンド定義変更を即座に <c>Commands.json</c> へ保存し、1世代バックアップを更新します。
    /// </summary>
    private void PersistCommandsWithBackup()
    {
        if (_commandStoreService is null || _commandsDocument is null)
        {
            return;
        }

        // ストア経由でアトミック置換と1世代退避を実行する
        _commandStoreService.Save(_commandsDocument);
    }

    #endregion
}