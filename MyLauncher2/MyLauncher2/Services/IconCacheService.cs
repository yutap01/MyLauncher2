// ファイルパス: Services/IconCacheService.cs（全文・_pathKeys 逆引き無効化と PNG 削除対応）
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using MyLauncher2.Models;

namespace MyLauncher2.Services;

#region アプリケーション・シェルアイコン取得キャッシュサービス

/// <summary>実行ファイル・フォルダ・関連付けファイルの実アイコンを取得し、Freeze 済み BitmapSource と PNG ディスクキャッシュを管理するサービス。</summary>
public sealed class IconCacheService
{
    /// <summary>拡張子関連付けアイコン取得時に使用する通常ファイル属性。</summary>
    private const uint FileAttributeNormal = 0x00000080;

    /// <summary>PNG キャッシュ保存先ディレクトリのパス。</summary>
    private readonly string _cacheDirectory;

    /// <summary>キャッシュキーと Freeze 済みアイコンを保持するメモリキャッシュ。</summary>
    private readonly ConcurrentDictionary<string, BitmapSource> _memoryCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>キャッシュキーごとのファイルアクセス排他用ロック辞書。</summary>
    private readonly ConcurrentDictionary<string, object> _fileLocks = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>正規化済み対象パスと、紐づくキャッシュキー集合を管理する逆引き辞書です。</summary>
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _pathKeys =
        new(StringComparer.OrdinalIgnoreCase);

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

    /// <summary>コマンド種別に応じた実アイコンまたは関連付けアイコンを取得する（未対応種別は null）。</summary>
    /// <param name="kind">コマンド種別。</param>
    /// <param name="targetPath">対象パス。</param>
    /// <param name="largeIcon">大きいアイコン（32px相当）を優先する場合は true。</param>
    /// <returns>取得できた場合は Freeze 済み BitmapSource、未対応または失敗時は null。</returns>
    public BitmapSource? GetIconForCommand(LauncherCommandKind kind, string? targetPath, bool largeIcon = true)
    {
        // シェル抽出の対象種別のみ解決
        return kind switch
        {
            LauncherCommandKind.Application => GetFileIcon(targetPath, largeIcon, allowExtensionFallback: false),
            LauncherCommandKind.File => GetFileIcon(targetPath, largeIcon, allowExtensionFallback: true),
            LauncherCommandKind.Folder => GetFolderIcon(targetPath, largeIcon),
            _ => null
        };
    }

    /// <summary>指定パスの実アイコンを取得する（メモリ → ディスク PNG → Win32 抽出の順）。</summary>
    /// <param name="targetPath">実行ファイルやショートカット等のパス。</param>
    /// <param name="largeIcon">大きいアイコン（32px相当）を優先する場合は true。</param>
    /// <returns>取得できた場合は Freeze 済み BitmapSource、失敗時は null。</returns>
    public BitmapSource? GetOrExtractIcon(string? targetPath, bool largeIcon = true)
    {
        // 既存互換のためファイル抽出経路へ委譲
        return GetFileIcon(targetPath, largeIcon, allowExtensionFallback: false);
    }

    /// <summary>指定パスのメモリキャッシュおよびディスク PNG キャッシュを無効化する。</summary>
    /// <param name="targetPath">対象パス。</param>
    public void Invalidate(string? targetPath)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            return;
        }

        var fullPath = TryGetFullPath(targetPath);
        if (fullPath is null)
        {
            return;
        }

        // 逆引き登録済みの全キャッシュキー（L/S や更新履歴違い含む）を除去
        if (_pathKeys.TryRemove(fullPath, out var keys))
        {
            foreach (var cacheKey in keys.Keys)
            {
                _memoryCache.TryRemove(cacheKey, out _);
                TryDeletePngCache(cacheKey);
            }
        }
    }

    /// <summary>メモリキャッシュをクリアする。</summary>
    public void ClearMemoryCache()
    {
        // 参照を解放して GC 回収を促す
        _memoryCache.Clear();
        _pathKeys.Clear();
    }

    #endregion

    #region 種別別取得・キャッシュ解決

    /// <summary>フォルダのシェルアイコンを取得してキャッシュする。</summary>
    /// <param name="folderPath">フォルダパス。</param>
    /// <param name="largeIcon">大きいアイコン（32px相当）を優先する場合は true。</param>
    /// <returns>取得できた場合は Freeze 済み BitmapSource、失敗時は null。</returns>
    private BitmapSource? GetFolderIcon(string? folderPath, bool largeIcon)
    {
        // フォルダ存在確認
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return null;
        }

        var fullPath = TryGetFullPath(folderPath);
        if (fullPath is null)
        {
            return null;
        }

        var sizeMode = largeIcon ? "L" : "S";
        var cacheKey = ComputeSha256Prefix($"DIR|{fullPath}|{sizeMode}");

        return GetOrExtractWithCache(
            cacheKey,
            fullPath,
            () => ExtractFrozenBitmap(fullPath, fileAttributes: 0, useFileAttributes: false, largeIcon));
    }

    /// <summary>ファイルまたは拡張子関連付けのアイコンを取得してキャッシュする。</summary>
    /// <param name="filePath">ファイルパス。</param>
    /// <param name="largeIcon">大きいアイコン（32px相当）を優先する場合は true。</param>
    /// <param name="allowExtensionFallback">実体がない場合に拡張子から関連付けアイコンを引くか。</param>
    /// <returns>取得できた場合は Freeze 済み BitmapSource、失敗時は null。</returns>
    private BitmapSource? GetFileIcon(string? filePath, bool largeIcon, bool allowExtensionFallback)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return null;
        }

        var sizeMode = largeIcon ? "L" : "S";

        // 実ファイルが存在する場合はパス・サイズ・更新時刻でキャッシュ
        if (File.Exists(filePath))
        {
            var fullPath = TryGetFullPath(filePath);
            if (fullPath is null)
            {
                return null;
            }

            var info = new FileInfo(fullPath);
            var cacheKey = ComputeSha256Prefix($"FILE|{fullPath}|{info.Length}|{info.LastWriteTimeUtc.Ticks}|{sizeMode}");

            return GetOrExtractWithCache(
                cacheKey,
                fullPath,
                () => ExtractFrozenBitmap(fullPath, fileAttributes: 0, useFileAttributes: false, largeIcon));
        }

        // File 種別のみ、未存在でも拡張子から関連付けアイコンを解決（他ファイルへ影響するため _pathKeys には登録しない）
        if (!allowExtensionFallback)
        {
            return null;
        }

        var ext = Path.GetExtension(filePath);
        if (string.IsNullOrWhiteSpace(ext))
        {
            return null;
        }

        var extKey = ComputeSha256Prefix($"EXT|{ext.ToLowerInvariant()}|{sizeMode}");
        return GetOrExtractWithCache(
            extKey,
            sourcePath: null,
            () => ExtractFrozenBitmap($"dummy{ext}", FileAttributeNormal, useFileAttributes: true, largeIcon));
    }

    /// <summary>メモリ・ディスク PNG キャッシュを参照し、未ヒット時のみ抽出と保存を行う。</summary>
    /// <param name="cacheKey">キャッシュキー。</param>
    /// <param name="sourcePath">逆引き無効化に使う正規化済み対象パス（拡張子フォールバック時は null）。</param>
    /// <param name="extractor">実アイコン抽出デリゲート。</param>
    /// <returns>取得できた場合は Freeze 済み BitmapSource、失敗時は null。</returns>
    private BitmapSource? GetOrExtractWithCache(
        string cacheKey,
        string? sourcePath,
        Func<BitmapSource?> extractor)
    {
        // 1. メモリキャッシュヒット
        if (_memoryCache.TryGetValue(cacheKey, out var cached))
        {
            RegisterPathKey(sourcePath, cacheKey);
            return cached;
        }

        var fileLock = _fileLocks.GetOrAdd(cacheKey, static _ => new object());
        lock (fileLock)
        {
            // ロック再確認
            if (_memoryCache.TryGetValue(cacheKey, out cached))
            {
                RegisterPathKey(sourcePath, cacheKey);
                return cached;
            }

            var pngPath = Path.Combine(_cacheDirectory, cacheKey + ".png");

            // 2. ディスク PNG キャッシュヒット
            var diskBitmap = TryLoadPngFrozen(pngPath);
            if (diskBitmap is not null)
            {
                _memoryCache[cacheKey] = diskBitmap;
                RegisterPathKey(sourcePath, cacheKey);
                return diskBitmap;
            }

            // 3. Win32 から実アイコン抽出 → PNG 保存 → Freeze 化
            var extracted = extractor();
            if (extracted is null)
            {
                return null;
            }

            TrySavePngAtomic(extracted, pngPath);
            _memoryCache[cacheKey] = extracted;
            RegisterPathKey(sourcePath, cacheKey);
            return extracted;
        }
    }

    /// <summary>対象パスとキャッシュキーの逆引き関係を登録します。</summary>
    /// <param name="sourcePath">正規化済み対象パス。</param>
    /// <param name="cacheKey">登録するキャッシュキー。</param>
    private void RegisterPathKey(string? sourcePath, string cacheKey)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return;
        }

        // 同一パスの複数サイズ（L/S）や更新履歴キーを束ねる
        var keySet = _pathKeys.GetOrAdd(
            sourcePath,
            static _ => new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase));
        keySet.TryAdd(cacheKey, 0);
    }

    #endregion

    #region 抽出・PNG保存・補助

    /// <summary>既定の IconCache フォルダパスを返す。</summary>
    private static string GetDefaultCacheDirectory()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "MyLauncher2", "IconCache");
    }

    /// <summary>パスをフルパスへ正規化します。無効なパス文字列の場合は null を返します。</summary>
    private static string? TryGetFullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        } catch
        {
            return null;
        }
    }

    /// <summary>指定キャッシュキーに対応するディスク PNG をベストエフォートで削除します。</summary>
    private void TryDeletePngCache(string cacheKey)
    {
        try
        {
            var pngPath = Path.Combine(_cacheDirectory, cacheKey + ".png");
            if (File.Exists(pngPath))
            {
                File.Delete(pngPath);
            }
        } catch
        {
            // 削除失敗でも後続の無効化処理を継続する
        }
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

    /// <summary>Win32 SHGetFileInfo から実アイコンまたは関連付けアイコンを抽出し、Freeze 済み BitmapSource へ変換する。</summary>
    private static BitmapSource? ExtractFrozenBitmap(
        string targetPath,
        uint fileAttributes,
        bool useFileAttributes,
        bool largeIcon)
    {
        var flags = NativeMethods.ShgfiIcon
            | (largeIcon ? NativeMethods.ShgfiLargeIcon : NativeMethods.ShgfiSmallIcon)
            | (useFileAttributes ? NativeMethods.ShgfiUseFileAttributes : 0);

        var result = NativeMethods.SHGetFileInfo(
            targetPath,
            fileAttributes,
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

        /// <summary>実在確認を行わず dwFileAttributes を用いて関連付けアイコンを取得するフラグ。</summary>
        public const uint ShgfiUseFileAttributes = 0x000000010;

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