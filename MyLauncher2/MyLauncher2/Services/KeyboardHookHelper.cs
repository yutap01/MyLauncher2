using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MyLauncher2.Services;

/// <summary>
/// 低レベルキーボードフックの構造体読み取りと修飾キー正規化を支援するヘルパーです。
/// </summary>
internal static class KeyboardHookHelper
{
    #region 定数

    /// <summary>
    /// 仮想キーコード: Shift。
    /// </summary>
    internal const int VkShift = 0x10;

    /// <summary>
    /// 仮想キーコード: Control。
    /// </summary>
    internal const int VkControl = 0x11;

    /// <summary>
    /// 仮想キーコード: Alt（Menu）。
    /// </summary>
    internal const int VkMenu = 0x12;

    /// <summary>
    /// 仮想キーコード: 左 Shift。
    /// </summary>
    internal const int VkLShift = 0xA0;

    /// <summary>
    /// 仮想キーコード: 右 Shift。
    /// </summary>
    internal const int VkRShift = 0xA1;

    /// <summary>
    /// 仮想キーコード: 左 Control。
    /// </summary>
    internal const int VkLControl = 0xA2;

    /// <summary>
    /// 仮想キーコード: 右 Control。
    /// </summary>
    internal const int VkRControl = 0xA3;

    /// <summary>
    /// 仮想キーコード: 左 Alt。
    /// </summary>
    internal const int VkLMenu = 0xA4;

    /// <summary>
    /// 仮想キーコード: 右 Alt。
    /// </summary>
    internal const int VkRMenu = 0xA5;

    /// <summary>
    /// 対象外修飾キーを表すセンチネル値。
    /// </summary>
    internal const int InvalidModifierKey = 0;

    #endregion

    #region メソッド

    /// <summary>
    /// アンマネージポインタから <see cref="KbdLlHookStruct"/> を読み取ります。
    /// </summary>
    /// <param name="lParam">フック構造体ポインタ。</param>
    /// <returns>読み取った構造体。</returns>
    internal static KbdLlHookStruct ReadHookStruct(IntPtr lParam)
    {
        return Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
    }

    /// <summary>
    /// 左右の修飾キーを共通修飾キーへ分類します。
    /// </summary>
    /// <param name="vkCode">仮想キーコード。</param>
    /// <returns>左キーかどうかのフラグと共通修飾キーコード（対象外は <c>0</c>）。</returns>
    internal static (bool IsLeft, int ModifierKey) ClassifySideModifier(int vkCode)
    {
        return vkCode switch
        {
            VkLShift => (true, VkShift),
            VkRShift => (false, VkShift),
            VkLControl => (true, VkControl),
            VkRControl => (false, VkControl),
            VkLMenu => (true, VkMenu),
            VkRMenu => (false, VkMenu),
            _ => (false, InvalidModifierKey)
        };
    }

    /// <summary>
    /// 左右の修飾キーを共通の仮想キーコードへ正規化します。
    /// </summary>
    /// <param name="virtualKey">元の仮想キーコード。</param>
    /// <returns>正規化後の仮想キーコード。</returns>
    internal static int NormalizeVirtualKey(int virtualKey)
    {
        return virtualKey switch
        {
            VkLShift or VkRShift => VkShift,
            VkLControl or VkRControl => VkControl,
            VkLMenu or VkRMenu => VkMenu,
            _ => virtualKey
        };
    }

    /// <summary>
    /// 外部指定の修飾キー群を共通修飾キーの集合へ正規化します。
    /// </summary>
    /// <param name="modifiers">修飾キーコード群。</param>
    /// <returns>正規化済みの修飾キー集合。</returns>
    internal static HashSet<int> NormalizeModifiers(IReadOnlyCollection<int> modifiers)
    {
        var result = new HashSet<int>();
        foreach (var modifier in modifiers)
        {
            var normalized = modifier switch
            {
                VkLShift or VkRShift or VkShift => VkShift,
                VkLControl or VkRControl or VkControl => VkControl,
                VkLMenu or VkRMenu or VkMenu => VkMenu,
                _ => InvalidModifierKey
            };

            if (normalized != InvalidModifierKey)
            {
                result.Add(normalized);
            }
        }

        return result;
    }

    #endregion

    #region 内部クラス

    /// <summary>
    /// Win32 <c>KBDLLHOOKSTRUCT</c> に対応する構造体です。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct KbdLlHookStruct
    {
        /// <summary>仮想キーコード。</summary>
        public uint VkCode;

        /// <summary>スキャンコード。</summary>
        public uint ScanCode;

        /// <summary>拡張キーフラグ等。</summary>
        public uint Flags;

        /// <summary>タイムスタンプ。</summary>
        public uint Time;

        /// <summary>追加情報。</summary>
        public UIntPtr DwExtraInfo;
    }

    #endregion
}