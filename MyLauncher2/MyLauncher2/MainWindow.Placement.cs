using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MyLauncher2.Views
{
    /// <summary>
    /// アクティブモニタ基準のウィンドウ中央配置を担当します。
    /// </summary>
    public partial class MainWindow : Window
    {
        #region 画面中央配置

        /// <summary>
        /// 現在のカーソルまたはウィンドウが属するモニタの作業領域中央へウィンドウを配置します。
        /// </summary>
        public void CenterOnActiveMonitor()
        {
            // 作業領域（DIP）を取得できない場合は現在位置を維持する
            var workAreaDip = GetActiveMonitorWorkAreaDip();
            if (workAreaDip.IsEmpty)
            {
                return;
            }

            // 初回表示前でも算出できるよう ActualWidth/ActualHeight を優先し Width/Height へフォールバックする
            var width = ActualWidth > 0 ? ActualWidth : Width;
            var height = ActualHeight > 0 ? ActualHeight : Height;
            if (double.IsNaN(width) || double.IsNaN(height) || width <= 0 || height <= 0)
            {
                return;
            }

            // 作業領域の中央を算出し、画面端からはみ出さないようクランプする
            var targetLeft = workAreaDip.Left + (workAreaDip.Width - width) / 2.0;
            var targetTop = workAreaDip.Top + (workAreaDip.Height - height) / 2.0;

            Left = Math.Max(workAreaDip.Left, Math.Min(targetLeft, workAreaDip.Right - width));
            Top = Math.Max(workAreaDip.Top, Math.Min(targetTop, workAreaDip.Bottom - height));
        }

        /// <summary>
        /// アクティブモニタの作業領域を WPF 論理ピクセル（DIP）で取得します。
        /// </summary>
        /// <returns>作業領域の矩形。取得失敗時は <see cref="Rect.Empty"/>。</returns>
        private Rect GetActiveMonitorWorkAreaDip()
        {
            // 既存側で定義済みの GetCursorPos(out POINT) を利用してカーソル座標を取得する
            var hasCursor = GetCursorPos(out var cursorPoint);
            var hwnd = new WindowInteropHelper(this).Handle;
            var cursorNativePoint = new NativePoint
            {
                X = cursorPoint.X,
                Y = cursorPoint.Y
            };

            // カーソル座標または自ウィンドウハンドルから最寄りモニタを特定する
            var monitorHandle = hasCursor
                ? MonitorFromPoint(cursorNativePoint, MonitorDefaultToNearest)
                : MonitorFromWindow(hwnd, MonitorDefaultToNearest);

            if (monitorHandle == IntPtr.Zero)
            {
                return Rect.Empty;
            }

            var monitorInfo = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitorHandle, ref monitorInfo))
            {
                return Rect.Empty;
            }

            // 物理ピクセルを現在の CompositionTarget の DPI スケールで DIP へ変換する
            var source = PresentationSource.FromVisual(this);
            var transform = source?.CompositionTarget?.TransformFromDevice;
            if (transform is null)
            {
                return new Rect(
                    monitorInfo.rcWork.Left,
                    monitorInfo.rcWork.Top,
                    monitorInfo.rcWork.Right - monitorInfo.rcWork.Left,
                    monitorInfo.rcWork.Bottom - monitorInfo.rcWork.Top);
            }

            var topLeft = transform.Value.Transform(new System.Windows.Point(monitorInfo.rcWork.Left, monitorInfo.rcWork.Top));
            var bottomRight = transform.Value.Transform(new System.Windows.Point(monitorInfo.rcWork.Right, monitorInfo.rcWork.Bottom));

            return new Rect(topLeft, bottomRight);
        }

        /// <summary>
        /// アクティブモニタの作業領域中央へ配置してからランチャーウィンドウを表示します。
        /// </summary>
        public void ShowAtActiveMonitor()
        {
            // 初回表示前やレイアウト未確定時はサイズを確定させてから中央座標を計算する
            if (!IsLoaded || ActualWidth <= 0 || ActualHeight <= 0)
            {
                Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                Arrange(new Rect(DesiredSize));
            }

            // 表示直前にカーソル／ウィンドウ基準のモニタ中央へ配置する
            CenterOnActiveMonitor();

            if (!IsVisible)
            {
                Show();
            }

            // 表示後の DPI 変換確定に合わせて中央位置を再補正し、アクティブ化する
            CenterOnActiveMonitor();
            Activate();
        }

        #endregion

        #region Win32 相互運用

        /// <summary>
        /// 対象座標またはウィンドウから最も近いモニタを選択するフラグ値。
        /// </summary>
        private const uint MonitorDefaultToNearest = 2;

        /// <summary>
        /// Win32 API で使用する 2 次元座標（物理ピクセル）を表します。
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            /// <summary>X 座標（物理ピクセル）。</summary>
            public int X;

            /// <summary>Y 座標（物理ピクセル）。</summary>
            public int Y;
        }

        /// <summary>
        /// Win32 API で使用する矩形領域（物理ピクセル）を表します。
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            /// <summary>左端座標（物理ピクセル）。</summary>
            public int Left;

            /// <summary>上端座標（物理ピクセル）。</summary>
            public int Top;

            /// <summary>右端座標（物理ピクセル）。</summary>
            public int Right;

            /// <summary>下端座標（物理ピクセル）。</summary>
            public int Bottom;
        }

        /// <summary>
        /// Win32 <c>GetMonitorInfo</c> API から取得するモニタ情報を表します。
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            /// <summary>構造体サイズ（バイト単位）。</summary>
            public int cbSize;

            /// <summary>モニタ全体の領域（物理ピクセル）。</summary>
            public NativeRect rcMonitor;

            /// <summary>タスクバー等を除いた作業領域（物理ピクセル）。</summary>
            public NativeRect rcWork;

            /// <summary>モニタ属性フラグ。</summary>
            public uint dwFlags;
        }

        /// <summary>
        /// 指定した座標に最も近いモニタのハンドルを取得します。
        /// </summary>
        /// <param name="pt">判定対象の座標。</param>
        /// <param name="dwFlags">該当なし時のフォールバック動作フラグ。</param>
        /// <returns>モニタハンドル。</returns>
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(NativePoint pt, uint dwFlags);

        /// <summary>
        /// 指定したウィンドウに最も近いモニタのハンドルを取得します。
        /// </summary>
        /// <param name="hwnd">対象ウィンドウハンドル。</param>
        /// <param name="dwFlags">該当なし時のフォールバック動作フラグ。</param>
        /// <returns>モニタハンドル。</returns>
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        /// <summary>
        /// 指定したモニタの情報を取得します。
        /// </summary>
        /// <param name="hMonitor">対象モニタハンドル。</param>
        /// <param name="lpmi">モニタ情報を受け取る構造体。</param>
        /// <returns>取得に成功した場合は <c>true</c>、それ以外は <c>false</c>。</returns>
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

        #endregion
    }
}