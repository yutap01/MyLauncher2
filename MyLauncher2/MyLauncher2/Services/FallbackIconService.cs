// ファイルパス: Services/FallbackIconService.cs（全文）
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MyLauncher2.Models;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;
using MediaFontFamily = System.Windows.Media.FontFamily;
using MediaPen = System.Windows.Media.Pen;
using WpfFlowDirection = System.Windows.FlowDirection;
using WpfFontStretches = System.Windows.FontStretches;
using WpfFontStyles = System.Windows.FontStyles;
using WpfFontWeights = System.Windows.FontWeights;
using WpfPoint = System.Windows.Point;
using WpfRect = System.Windows.Rect;

namespace MyLauncher2.Services;

#region フォールバックアイコンサービス

/// <summary>コマンド種別ごとの既定アイコンを生成・キャッシュし、実アイコン取得失敗時のフォールバックを提供するサービス。</summary>
public sealed class FallbackIconService
{
    /// <summary>大きいアイコン描画時の基準ピクセルサイズ。</summary>
    private const int LargePixelSize = 32;

    /// <summary>小さいアイコン描画時の基準ピクセルサイズ。</summary>
    private const int SmallPixelSize = 16;

    /// <summary>種別・サイズごとの Freeze 済みフォールバックアイコンキャッシュ。</summary>
    private readonly ConcurrentDictionary<IconCacheKey, BitmapSource> _cache = new();

    /// <summary>既定のフォールバックアイコンサービスを初期化する。</summary>
    public FallbackIconService()
    {
        // 遅延生成のため初期化時はキャッシュのみ確保
    }

    #region 取得・解決

    /// <summary>コマンド種別に応じた Freeze 済みフォールバックアイコンを取得する。</summary>
    /// <param name="kind">コマンド種別。</param>
    /// <param name="largeIcon">大きいアイコン（32px相当）を返す場合は true。</param>
    /// <returns>Freeze 済みの BitmapSource。</returns>
    public BitmapSource GetFallbackIcon(LauncherCommandKind kind, bool largeIcon = true)
    {
        // サイズ区分と種別からキャッシュキーを組み立てる
        var pixelSize = largeIcon ? LargePixelSize : SmallPixelSize;
        var key = new IconCacheKey(kind, pixelSize);

        return _cache.GetOrAdd(key, static k => CreateRenderedIcon(k.Kind, k.PixelSize));
    }

    /// <summary>シェル／実アイコンを優先解決し、取得不可時や非対応種別はフォールバックへ切り替える。</summary>
    /// <param name="kind">コマンド種別。</param>
    /// <param name="targetPath">対象パス。</param>
    /// <param name="iconCacheService">実アイコン／関連付けアイコンキャッシュサービス（任意）。</param>
    /// <param name="largeIcon">大きいアイコン（32px相当）を優先する場合は true。</param>
    /// <returns>Freeze 済みの BitmapSource。</returns>
    public BitmapSource ResolveIcon(
        LauncherCommandKind kind,
        string? targetPath,
        IconCacheService? iconCacheService,
        bool largeIcon = true)
    {
        // Application / Folder / File はシェル取得を優先し、失敗時や非対象種別はフォールバックへ
        var resolved = iconCacheService?.GetIconForCommand(kind, targetPath, largeIcon);
        return resolved ?? GetFallbackIcon(kind, largeIcon);
    }

    /// <summary>キャッシュをクリアする。</summary>
    public void ClearCache()
    {
        // 保持中の BitmapSource 参照を解放
        _cache.Clear();
    }

    #endregion

    #region 描画・キー構造体

    /// <summary>種別とピクセルサイズから一意のフォールバックアイコンを生成して Freeze する。</summary>
    /// <param name="kind">コマンド種別。</param>
    /// <param name="pixelSize">描画ピクセルサイズ。</param>
    /// <returns>Freeze 済みの BitmapSource。</returns>
    private static BitmapSource CreateRenderedIcon(LauncherCommandKind kind, int pixelSize)
    {
        // 種別ごとのアクセント色とバッジ文字を決定
        var (accentColor, glyph) = ResolveVisualStyle(kind);
        var drawingGroup = new DrawingGroup();

        using (var dc = drawingGroup.Open())
        {
            // 角丸背景パネルを描画
            var rect = new WpfRect(0, 0, pixelSize, pixelSize);
            var radius = pixelSize * 0.22;
            MediaBrush backgroundBrush = new SolidColorBrush(accentColor);
            backgroundBrush.Freeze();

            var borderPen = new MediaPen(MediaBrushes.White, Math.Max(1.0, pixelSize * 0.05));
            borderPen.Freeze();

            dc.DrawRoundedRectangle(backgroundBrush, borderPen, rect, radius, radius);

            // 中央の識別グリフ（英字/記号）を描画
            var fontSize = Math.Max(8.0, pixelSize * 0.44);
            var formattedText = new FormattedText(
                glyph,
                CultureInfo.InvariantCulture,
                WpfFlowDirection.LeftToRight,
                new Typeface(
                    new MediaFontFamily("Segoe UI"),
                    WpfFontStyles.Normal,
                    WpfFontWeights.Bold,
                    WpfFontStretches.Normal),
                fontSize,
                MediaBrushes.White,
                1.0);

            var textOrigin = new WpfPoint(
                (pixelSize - formattedText.Width) / 2.0,
                (pixelSize - formattedText.Height) / 2.0);
            dc.DrawText(formattedText, textOrigin);
        }

        drawingGroup.Freeze();

        // DrawingImage を RenderTargetBitmap へ焼き込んで完全 Freeze 化
        var drawingImage = new DrawingImage(drawingGroup);
        drawingImage.Freeze();

        var renderTarget = new RenderTargetBitmap(pixelSize, pixelSize, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var vdc = visual.RenderOpen())
        {
            vdc.DrawImage(drawingImage, new WpfRect(0, 0, pixelSize, pixelSize));
        }

        renderTarget.Render(visual);
        if (renderTarget.CanFreeze && !renderTarget.IsFrozen)
        {
            renderTarget.Freeze();
        }

        return renderTarget;
    }

    /// <summary>コマンド種別に対応する色と識別ラベルを返す。</summary>
    /// <param name="kind">コマンド種別。</param>
    /// <returns>背景色と表示グリフのタプル。</returns>
    private static (MediaColor AccentColor, string Glyph) ResolveVisualStyle(LauncherCommandKind kind)
    {
        // 種別ごとの視認性を確保する配色
        return kind switch
        {
            LauncherCommandKind.Application => (MediaColor.FromRgb(0x25, 0x63, 0xEB), "A"),
            LauncherCommandKind.Folder => (MediaColor.FromRgb(0xD9, 0x77, 0x06), "D"),
            LauncherCommandKind.File => (MediaColor.FromRgb(0x47, 0x55, 0x69), "F"),
            LauncherCommandKind.Url => (MediaColor.FromRgb(0x0D, 0x94, 0x88), "U"),
            LauncherCommandKind.Clipboard => (MediaColor.FromRgb(0x7C, 0x3A, 0xED), "C"),
            LauncherCommandKind.Composite => (MediaColor.FromRgb(0xDB, 0x27, 0x77), "M"),
            _ => (MediaColor.FromRgb(0x64, 0x74, 0x8B), "?")
        };
    }

    /// <summary>フォールバックアイコンキャッシュ用の複合キー構造体。</summary>
    private readonly record struct IconCacheKey(
        LauncherCommandKind Kind,
        int PixelSize);

    #endregion
}

#endregion