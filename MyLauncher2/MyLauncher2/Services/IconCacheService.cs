// ファイルパス: Services/IconCacheService.cs（全文）
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace MyLauncher2.Services;

#region アプリケーションアイコン取得・キャッシュサービス

/// <summary>実行ファイル等の実アイコンを取得し、Freeze 済み BitmapSource と PNG ディスクキャッシュを管理するサービス。</summary>
public sealed class IconCacheService
{
    /// <summary>PNG キャッシュ保存先ディレクトリのパス。</summary>
    private readonly string _cacheDirectory;

    /// <summary>キャッシュキーと Freeze 済みアイコンを保持するメモリキャッシュ。</summary>
    private readonly ConcurrentDictionary<string, BitmapSource> _memoryCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>キャッシュキーごとのファイルアクセス排他用ロック辞書。</summary>
    private readonly ConcurrentDictionary<string, object> _fileLocks = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>既定のキャッシュ先（%LocalAppData%\MyLauncher2\IconCache）で初期化する。</summary>
    public IconCacheService()
        : this(GetDefaultCacheDirectory())
    {
    }

    /// <summary>キャッシュディレクトリを指定して初期化する。</summary>
    /// <param name="cacheDirectory">PNG キャッシュ保存先フォルダ。</param>
    public IconCacheService(string cacheDirectory)
    {
        // キャッシュフォルダを確定
        _cacheDirectory = cacheDirectory;
    }

    /// <summary>キャッシュディレクトリのフルパスを取得する。</summary>
    public string CacheDirectory => _cacheDirectory;

    #region 取得・キャッシュ操作

    /// <summary>指定パスの実アイコンを取得する（メモリ → ディスク PNG → Win32 抽出の順）。</summary>
    /// <param name="targetPath">実行ファイルやショートカット等のパス。</param>
    /// <param name="largeIcon">大きいアイコン（32px相当）を優先する場合は true。</param>
    /// <returns>取得できた場合は Freeze 済み BitmapSource、失敗時は null。</returns>
    public BitmapSource? GetOrExtractIcon(string? targetPath, bool largeIcon = true)
    {
        // 入力パスの妥当性確認
        if (string.IsNullOrWhiteSpace(targetPath) || !File.Exists(targetPath))
        {
            return null;
        }

        // パス・サイズ・最終更新時刻からキャッシュキーを算出
        var cacheKey = BuildCacheKey(targetPath, largeIcon);

        // 1. メモリキャッシュヒット
        if (_memoryCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var fileLock = _fileLocks.GetOrAdd(cacheKey, static _ => new object());
        lock (fileLock)
        {
            // ロック再確認
            if (_memoryCache.TryGetValue(cacheKey, out cached))
            {
                return cached;
            }

            var pngPath = Path.Combine(_cacheDirectory, cacheKey + ".png");

            // 2. ディスク PNG キャッシュヒット
            var diskBitmap = TryLoadPngFrozen(pngPath);
            if (diskBitmap is not null)
            {
                _memoryCache[cacheKey] = diskBitmap;
                return diskBitmap;
            }

            // 3. Win32 から実アイコン抽出 → PNG 保存 → Freeze 化
            var extracted = ExtractFrozenBitmap(targetPath, largeIcon);
            if (extracted is null)
            {
                return null;
            }

            TrySavePngAtomic(extracted, pngPath);
            _memoryCache[cacheKey] = extracted;
            return extracted;
        }
    }

    /// <summary>指定パスのメモリキャッシュを無効化する。</summary>
    /// <param name="targetPath">対象パス。</param>
    public void Invalidate(string? targetPath)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            return;
        }

        var fullPath = Path.GetFullPath(targetPath);
        var prefix = ComputeSha256Prefix(fullPath);

        foreach (var key in _memoryCache.Keys)
        {
            if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                _memoryCache.TryRemove(key, out _);
            }
        }
    }

    /// <summary>メモリキャッシュをクリアする。</summary>
    public void ClearMemoryCache()
    {
        // 参照を解放して GC 回収を促す
        _memoryCache.Clear();
    }

    #endregion

    #region 抽出・PNG保存・正規化

    /// <summary>既定の IconCache フォルダパスを返す。</summary>
    private static string GetDefaultCacheDirectory()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "MyLauncher2", "IconCache");
    }

    /// <summary>ファイルパスとメタデータから一意のキャッシュキーを生成する。</summary>
    private static string BuildCacheKey(string targetPath, bool largeIcon)
    {
        var fullPath = Path.GetFullPath(targetPath);
        var info = new FileInfo(fullPath);
        var sizeMode = largeIcon ? "L" : "S";
        var raw = $"{fullPath}|{info.Length}|{info.LastWriteTimeUtc.Ticks}|{sizeMode}";
        return ComputeSha256Prefix(raw);
    }

    /// <summary>文字列の SHA-256 先頭 32 文字（16進）を返す。</summary>
    private static string ComputeSha256Prefix(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash)[..32];
    }

    /// <summary>ディスク上の PNG を読み込み、Freeze 済み BitmapSource を返す。</summary>
    private static BitmapSource? TryLoadPngFrozen(string pngPath)
    {
        if (!File.Exists(pngPath))
        {
            return null;
        }

        try
        {
            // ファイルロックを残さないよう MemoryStream 経由でデコード
            var bytes = File.ReadAllBytes(pngPath);
            using var stream = new MemoryStream(bytes);

            var decoder = BitmapDecoder.Create(
                stream,
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);

            var frame = decoder.Frames[0];
            if (frame.CanFreeze && !frame.IsFrozen)
            {
                frame.Freeze();
            }

            return frame;
        } catch
        {
            // 破損キャッシュは破棄して再抽出させる
            return null;
        }
    }

    /// <summary>Win32 SHGetFileInfo から実アイコンを抽出し、Freeze 済み BitmapSource へ変換する。</summary>
    private static BitmapSource? ExtractFrozenBitmap(string targetPath, bool largeIcon)
    {
        var flags = NativeMethods.ShgfiIcon | (largeIcon ? NativeMethods.ShgfiLargeIcon : NativeMethods.ShgfiSmallIcon);
        var result = NativeMethods.SHGetFileInfo(
            targetPath,
            0,
            out var shinfo,
            (uint)Marshal.SizeOf<NativeMethods.ShFileInfo>(),
            flags);

        if (result == IntPtr.Zero || shinfo.hIcon == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            // hIcon を必ず DestroyIcon で解放する
            var bitmapSource = Imaging.CreateBitmapSourceFromHIcon(
                shinfo.hIcon,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());

            if (bitmapSource.CanFreeze && !bitmapSource.IsFrozen)
            {
                bitmapSource.Freeze();
            }

            return bitmapSource;
        } catch
        {
            return null;
        } finally
        {
            NativeMethods.DestroyIcon(shinfo.hIcon);
        }
    }

    /// <summary>BitmapSource を PNG として一時ファイル経由でアトミック保存する。</summary>
    private void TrySavePngAtomic(BitmapSource source, string pngPath)
    {
        try
        {
            Directory.CreateDirectory(_cacheDirectory);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));

            var tempPath = pngPath + ".tmp";
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                encoder.Save(fs);
            }

            File.Move(tempPath, pngPath, overwrite: true);
        } catch
        {
            // キャッシュ保存失敗でもメモリ上の BitmapSource は利用可能
        }
    }

    #endregion

    #region Win32 相互運用

    /// <summary>シェルアイコン取得用の Win32 API と定数・構造体を定義する。</summary>
    private static class NativeMethods
    {
        /// <summary>アイコンハンドルを取得するフラグ。</summary>
        public const uint ShgfiIcon = 0x000000100;

        /// <summary>大きいアイコン（32px相当）を要求するフラグ。</summary>
        public const uint ShgfiLargeIcon = 0x000000000;

        /// <summary>小さいアイコン（16px相当）を要求するフラグ。</summary>
        public const uint ShgfiSmallIcon = 0x000000001;

        /// <summary>SHGetFileInfo API に渡すファイル情報構造体。</summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct ShFileInfo
        {
            /// <summary>抽出されたアイコンハンドル。</summary>
            public IntPtr hIcon;

            /// <summary>システムイメージリスト内のアイコンインデックス。</summary>
            public int iIcon;

            /// <summary>ファイル属性。</summary>
            public uint dwAttributes;

            /// <summary>表示名。</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;

            /// <summary>種類名。</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        /// <summary>ファイルやフォルダに関連付けられたシェル情報を取得する。</summary>
        /// <param name="pszPath">対象パス。</param>
        /// <param name="dwFileAttributes">ファイル属性。</param>
        /// <param name="psfi">取得結果を格納する構造体。</param>
        /// <param name="cbFileInfo">構造体のバイトサイズ。</param>
        /// <param name="uFlags">取得オプションフラグ。</param>
        /// <returns>成功時は 0 以外のポインタ、失敗時は IntPtr.Zero。</returns>
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SHGetFileInfo(
            string pszPath,
            uint dwFileAttributes,
            out ShFileInfo psfi,
            uint cbFileInfo,
            uint uFlags);

        /// <summary>アイコンハンドルを破棄してネイティブメモリを解放する。</summary>
        /// <param name="hIcon">破棄するアイコンハンドル。</param>
        /// <returns>解放に成功した場合は true。</returns>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DestroyIcon(IntPtr hIcon);
    }

    #endregion
}

#endregion