// ファイルパス: App.Commands.cs（全文・コマンド永続化）
using System;
using MyLauncher2.Models;
using MyLauncher2.Services;

namespace MyLauncher2;

public partial class App
{
    #region フィールド

    // コマンド永続化ストアとメモリ上のドキュメント参照
    private CommandStoreService? _commandStoreService;
    private CommandsDocument? _commandsDocument;

    #endregion

    #region 初期化・CRUD

    /// <summary>
    /// <see cref="CommandStoreService"/> を初期化し、<c>Commands.json</c> を読み込みます。
    /// </summary>
    private void InitializeCommandStore()
    {
        // 起動時は読み込みのみ行い、未存在でも自動生成しない
        var commandsPath = ResolveAppDataFilePath(CommandsFileName);
        var store = new CommandStoreService(commandsPath);

        _commandStoreService = store;
        _commandsDocument = store.Load();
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
        PersistCommandsWithBackup();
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

        // ID 一致する要素を探して差し替える
        var index = _commandsDocument.Commands.FindIndex(item => item.Id == command.Id);
        if (index < 0)
        {
            return false;
        }

        // 差し替え完了後に設定とバックアップを更新する
        _commandsDocument.Commands[index] = command;
        PersistCommandsWithBackup();
        return true;
    }

    /// <summary>
    /// 指定 ID のコマンドを削除し、毎回 <c>Commands.json</c> の保存と1世代バックアップ更新を行います。
    /// </summary>
    /// <param name="commandId">削除するコマンドの ID。</param>
    /// <returns>対象が見つかり削除・保存できた場合は <c>true</c>。</returns>
    public bool RemoveCommandAndSave(string commandId)
    {
        if (string.IsNullOrWhiteSpace(commandId) || _commandsDocument is null)
        {
            return false;
        }

        // 対象が存在しない場合は不要なディスク書き込みを避ける
        var removedCount = _commandsDocument.Commands.RemoveAll(item => item.Id == commandId);
        if (removedCount <= 0)
        {
            return false;
        }

        // 削除結果を即座に反映する
        PersistCommandsWithBackup();
        return true;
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