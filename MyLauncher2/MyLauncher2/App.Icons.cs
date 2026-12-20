using MyLauncher2.Services;

namespace MyLauncher2;

public partial class App
{
    /// <summary>実アイコン・関連付けアイコンのキャッシュサービス。</summary>
    private IconCacheService? _iconCacheService;

    /// <summary>種別ごとのフォールバックアイコンサービス。</summary>
    private FallbackIconService? _fallbackIconService;

    /// <summary>共有のアイコンキャッシュサービスを取得する。</summary>
    public IconCacheService IconCache => _iconCacheService ??= new IconCacheService();

    /// <summary>共有のフォールバックアイコンサービスを取得する。</summary>
    public FallbackIconService FallbackIcons => _fallbackIconService ??= new FallbackIconService();
}