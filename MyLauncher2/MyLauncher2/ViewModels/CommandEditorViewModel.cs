// ファイルパス: ViewModels/CommandEditorViewModel.cs（全文）
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using MyLauncher2.Models;
using MyLauncher2.Services;

namespace MyLauncher2.ViewModels;

#region コマンド登録・編集 ViewModel

/// <summary>コマンド登録・編集画面の入力状態とリアルタイムアイコンプレビューを管理する ViewModel。</summary>
public sealed class CommandEditorViewModel : INotifyPropertyChanged
{
    /// <summary>実アイコンキャッシュサービス。</summary>
    private readonly IconCacheService _iconCacheService;

    /// <summary>フォールバックアイコンサービス。</summary>
    private readonly FallbackIconService _fallbackIconService;

    /// <summary>編集開始時の元ターゲットパス（保存時のキャッシュ無効化用）。</summary>
    private readonly string? _originalTargetPath;

    /// <summary>コマンド種別。</summary>
    private LauncherCommandKind _kind;

    /// <summary>表示タイトル。</summary>
    private string _title;

    /// <summary>実行対象パス、URL、またはクリップボード文字列。</summary>
    private string _target;

    /// <summary>プレビュー表示用のアイコンソース。</summary>
    private ImageSource _previewIcon;

    /// <summary>登録・編集 ViewModel を初期化する。</summary>
    /// <param name="command">編集対象または新規コマンド。</param>
    /// <param name="iconCacheService">実アイコンキャッシュサービス。</param>
    /// <param name="fallbackIconService">フォールバックアイコンサービス。</param>
    public CommandEditorViewModel(
        LauncherCommand command,
        IconCacheService iconCacheService,
        FallbackIconService fallbackIconService)
    {
        ArgumentNullException.ThrowIfNull(command);

        // 依存関係と初期値を保持
        _iconCacheService = iconCacheService ?? throw new ArgumentNullException(nameof(iconCacheService));
        _fallbackIconService = fallbackIconService ?? throw new ArgumentNullException(nameof(fallbackIconService));

        _originalTargetPath = command.GetIconTargetPath();
        _kind = command.Kind;
        _title = command.Title;
        _target = command.Target;
        _previewIcon = ResolvePreviewIcon();
    }

    /// <summary>プロパティ変更通知イベント。</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>コマンド種別。</summary>
    public LauncherCommandKind Kind
    {
        get => _kind;
        set
        {
            if (_kind == value)
            {
                return;
            }

            _kind = value;
            OnPropertyChanged();
            UpdatePreviewIcon();
        }
    }

    /// <summary>コマンド表示タイトル。</summary>
    public string Title
    {
        get => _title;
        set
        {
            if (string.Equals(_title, value, StringComparison.Ordinal))
            {
                return;
            }

            _title = value;
            OnPropertyChanged();
        }
    }

    /// <summary>対象パス、URL、またはクリップボード文字列。</summary>
    public string Target
    {
        get => _target;
        set
        {
            if (string.Equals(_target, value, StringComparison.Ordinal))
            {
                return;
            }

            _target = value;
            OnPropertyChanged();
            UpdatePreviewIcon();
        }
    }

    /// <summary>登録・編集画面に表示するプレビューアイコン。</summary>
    public ImageSource PreviewIcon
    {
        get => _previewIcon;
        private set
        {
            if (ReferenceEquals(_previewIcon, value))
            {
                return;
            }

            _previewIcon = value;
            OnPropertyChanged();
        }
    }

    /// <summary>保存確定時に古いパスのキャッシュを無効化し、最新アイコンを温める。</summary>
    public void OnSaved()
    {
        // シェル対象種別の場合のみ代表パスでキャッシュ無効化を判定
        var currentTargetPath = ResolveCurrentIconTargetPath();
        if (!string.Equals(_originalTargetPath, currentTargetPath, StringComparison.OrdinalIgnoreCase))
        {
            _iconCacheService.Invalidate(_originalTargetPath);
        }

        _ = _fallbackIconService.ResolveIcon(_kind, currentTargetPath, _iconCacheService, largeIcon: true);
    }

    /// <summary>現在の入力値からプレビューアイコンを再計算する。</summary>
    private void UpdatePreviewIcon()
    {
        // 入力変更に合わせてプレビューを更新
        PreviewIcon = ResolvePreviewIcon();
    }

    /// <summary>プレビュー用のアイコンソースを解決する。</summary>
    private ImageSource ResolvePreviewIcon()
    {
        var targetPath = ResolveCurrentIconTargetPath();
        return _fallbackIconService.ResolveIcon(_kind, targetPath, _iconCacheService, largeIcon: true);
    }

    /// <summary>現在の種別と入力値からアイコン解決用の代表パスを返す。</summary>
    private string? ResolveCurrentIconTargetPath()
    {
        // シェルアイコン対象種別のみパスを返す
        return _kind switch
        {
            LauncherCommandKind.Application => _target,
            LauncherCommandKind.Folder => _target,
            LauncherCommandKind.File => _target,
            _ => null
        };
    }

    /// <summary>PropertyChanged イベントを発行する。</summary>
    /// <param name="propertyName">変更されたプロパティ名。</param>
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        // 購読者へプロパティ変更を通知
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

#endregion