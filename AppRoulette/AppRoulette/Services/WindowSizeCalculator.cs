namespace AppRoulette.Services
{
    /// <summary>
    /// 表示スケールと画面の作業領域に合わせて、ウィンドウの既定の位置とサイズ、
    /// 最小のサイズを計算するクラス。
    /// 座標とサイズは、いずれも画面のピクセル（物理ピクセル）で扱います。
    /// </summary>
    public static class WindowSizeCalculator
    {
        /// <summary>表示スケール 100% のときの、タイトル バーの高さ。</summary>
        private const int TITLE_BAR_HEIGHT = 32;

        /// <summary>
        /// 表示スケール 100% のときに、画面の中に出ていてほしい
        /// タイトル バーの幅。マウスでつかんで動かせる広さです。
        /// </summary>
        private const int MIN_REACHABLE_WIDTH = 100;

        /// <summary>
        /// ウィンドウの既定の位置とサイズを計算します。
        /// サイズは表示スケールに合わせて拡大し、作業領域より大きい場合は作業領域に収めます。
        /// 位置は、現在の位置が指定されていればその位置を作業領域に収まるようにずらし、
        /// 指定されていなければ作業領域の中央にします。
        /// </summary>
        /// <param name="baseWidth">表示スケール 100% のときの幅。</param>
        /// <param name="baseHeight">表示スケール 100% のときの高さ。</param>
        /// <param name="scale">表示スケールの倍率（125% なら 1.25）。0 以下の場合は 1 とみなします。</param>
        /// <param name="workArea">ウィンドウを表示する画面の作業領域（タスクバーを除いた領域）。</param>
        /// <param name="currentX">現在のウィンドウの X 座標。中央に置く場合は null。</param>
        /// <param name="currentY">現在のウィンドウの Y 座標。中央に置く場合は null。</param>
        /// <returns>ウィンドウの位置とサイズ。</returns>
        public static WindowPositionInfo CalculateDefaultBounds(
            int baseWidth,
            int baseHeight,
            double scale,
            WindowPositionInfo workArea,
            int? currentX = null,
            int? currentY = null)
        {
            var (width, height) = CalculateSize(
                baseWidth, baseHeight, scale, workArea);

            var x = currentX.HasValue
                ? Math.Clamp(currentX.Value, workArea.X, workArea.X + workArea.Width - width)
                : workArea.X + (workArea.Width - width) / 2;
            var y = currentY.HasValue
                ? Math.Clamp(currentY.Value, workArea.Y, workArea.Y + workArea.Height - height)
                : workArea.Y + (workArea.Height - height) / 2;

            return new WindowPositionInfo
            {
                X = x,
                Y = y,
                Width = width,
                Height = height,
            };
        }

        /// <summary>
        /// 表示スケールに合わせて拡大したサイズを計算します。
        /// 作業領域より大きい場合は作業領域に収めます。
        /// 既定のサイズと、最小のサイズを求めるのに使います。
        /// </summary>
        /// <param name="baseWidth">表示スケール 100% のときの幅。</param>
        /// <param name="baseHeight">表示スケール 100% のときの高さ。</param>
        /// <param name="scale">表示スケールの倍率（125% なら 1.25）。0 以下の場合は 1 とみなします。</param>
        /// <param name="workArea">ウィンドウを表示する画面の作業領域（タスクバーを除いた領域）。</param>
        /// <returns>幅と高さ。</returns>
        public static (int Width, int Height) CalculateSize(
            int baseWidth,
            int baseHeight,
            double scale,
            WindowPositionInfo workArea)
        {
            var effectiveScale = scale > 0 ? scale : 1.0;
            return (
                Math.Min(ScaleSize(baseWidth, effectiveScale), workArea.Width),
                Math.Min(
                    ScaleSize(baseHeight, effectiveScale), workArea.Height));
        }

        /// <summary>
        /// ウィンドウのタイトル バーの位置とサイズを計算します。
        /// </summary>
        /// <param name="window">ウィンドウの位置とサイズ。</param>
        /// <param name="scale">表示スケールの倍率。0 以下の場合は 1 とみなします。</param>
        /// <returns>タイトル バーの位置とサイズ。</returns>
        public static WindowPositionInfo CalculateTitleBar(
            WindowPositionInfo window,
            double scale) =>
            new()
            {
                X = window.X,
                Y = window.Y,
                Width = window.Width,
                Height = ScaleSize(
                    TITLE_BAR_HEIGHT, scale > 0 ? scale : 1.0),
            };

        /// <summary>
        /// タイトル バーが、つかんで動かせるだけ画面の中に出ているかどうかを
        /// 返します。最小化しているウィンドウや、外したモニターにあった
        /// ウィンドウの位置を、使わないようにするためのものです。
        /// </summary>
        /// <param name="titleBar">
        /// タイトル バー（<see cref="CalculateTitleBar"/>）。
        /// </param>
        /// <param name="scale">表示スケールの倍率。0 以下の場合は 1 とみなします。</param>
        /// <param name="workArea">タイトル バーに一番近い画面の作業領域。</param>
        /// <returns>画面の中に出ている場合は <c>true</c>。</returns>
        public static bool IsTitleBarReachable(
            WindowPositionInfo titleBar,
            double scale,
            WindowPositionInfo workArea)
        {
            var visibleWidth =
                Math.Min(
                    titleBar.X + titleBar.Width,
                    workArea.X + workArea.Width)
                - Math.Max(titleBar.X, workArea.X);
            var centerY = titleBar.Y + titleBar.Height / 2;
            return visibleWidth >= ScaleSize(
                    MIN_REACHABLE_WIDTH, scale > 0 ? scale : 1.0)
                && centerY >= workArea.Y
                && centerY < workArea.Y + workArea.Height;
        }

        /// <summary>
        /// サイズに表示スケールの倍率を掛け、小数点以下を四捨五入します。
        /// </summary>
        /// <param name="size">表示スケール 100% のときのサイズ。</param>
        /// <param name="scale">表示スケールの倍率。</param>
        /// <returns>拡大したサイズ。</returns>
        private static int ScaleSize(int size, double scale) =>
            (int)Math.Round(size * scale, MidpointRounding.AwayFromZero);
    }
}
