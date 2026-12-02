using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Forms; // For Screen.AllScreens
using System.Windows.Media; // For VisualTreeHelper

namespace Desktop_Fences
{
    public static class SnapManager
    {
        private const double SnapThreshold = 20; // Reduced slightly for tighter feel
        private const double MinGap = 10;        // Gap between snapped fences

        // Recursion guard to prevent the "fighting" loop
        private static bool _isSnapping = false;
        private static System.Windows.Threading.DispatcherTimer _saveDebounceTimer;

        internal static void BeginProgrammaticMove() => _isSnapping = true;
        internal static void EndProgrammaticMove() => _isSnapping = false;

        internal static void ScheduleDebouncedSave()
        {
            if (_saveDebounceTimer == null)
            {
                _saveDebounceTimer = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(300)
                };
                _saveDebounceTimer.Tick += (s, e) =>
                {
                    _saveDebounceTimer.Stop();
                    FenceDataManager.SaveFenceData();
                };
            }
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        public static void AddSnapping(NonActivatingWindow win, IDictionary<string, object> fenceData)
        {
            win.LocationChanged += (sender, e) =>
            {
                // 1. Prevent Recursive Calls
                if (_isSnapping) return;

                if (FenceManager.IsInTransition(win.Tag?.ToString())) return;

                // 2. Only snap if the user is actually doing the moving ( Mouse is Down )
                // This prevents weird jumps during programmatic animations or restore
                if (Control.MouseButtons != MouseButtons.Left) return;

                _isSnapping = true;

                try
                {
                    var allFences = System.Windows.Application.Current.Windows.OfType<NonActivatingWindow>().ToList();
                    var (newLeft, newTop) = CalculateSnapPosition(win, allFences);

                    // Only apply if changed to reduce render jitter
                    if (Math.Abs(win.Left - newLeft) > 0.1 || Math.Abs(win.Top - newTop) > 0.1)
                    {
                        win.Left = newLeft;
                        win.Top = newTop;
                        fenceData["X"] = newLeft;
                        fenceData["Y"] = newTop;
                        ScheduleDebouncedSave();
                    }
                }
                finally
                {
                    _isSnapping = false;
                }
            };
        }

        private static (double, double) CalculateSnapPosition(NonActivatingWindow current, List<NonActivatingWindow> allFences)
        {
            if (!SettingsManager.IsSnapEnabled) return (current.Left, current.Top);

            double currentLeft = current.Left;
            double currentTop = current.Top;
            double currentRight = currentLeft + current.Width;
            double currentBottom = currentTop + current.Height;

            // We look for the SMALLEST adjustment needed to snap
            double minDeltaX = double.MaxValue;
            double minDeltaY = double.MaxValue;

            // 1. Snap to Other Fences
            foreach (var other in allFences)
            {
                if (other == current || !other.IsVisible) continue;

                double otherLeft = other.Left;
                double otherTop = other.Top;
                double otherRight = otherLeft + other.Width;
                double otherBottom = otherTop + other.Height;

                // Horizontal Checks
                // Snap Right Side to Other's Left
                CheckSnap(currentRight, otherLeft - MinGap, ref minDeltaX);
                // Snap Left Side to Other's Right
                CheckSnap(currentLeft, otherRight + MinGap, ref minDeltaX);
                // Align Lefts
                CheckSnap(currentLeft, otherLeft, ref minDeltaX);
                // Align Rights
                CheckSnap(currentRight, otherRight, ref minDeltaX);

                // Vertical Checks
                // Snap Bottom to Other's Top
                CheckSnap(currentBottom, otherTop - MinGap, ref minDeltaY);
                // Snap Top to Other's Bottom
                CheckSnap(currentTop, otherBottom + MinGap, ref minDeltaY);
                // Align Tops
                CheckSnap(currentTop, otherTop, ref minDeltaY);
                // Align Bottoms
                CheckSnap(currentBottom, otherBottom, ref minDeltaY);
            }

            // 2. Snap to Screen Edges (Per-Monitor DPI Aware)
            foreach (var screen in Screen.AllScreens)
            {
                var centerPt = new System.Drawing.Point(
                    screen.Bounds.Left + screen.Bounds.Width / 2,
                    screen.Bounds.Top + screen.Bounds.Height / 2);
                double dpiScale = Utility.GetMonitorDpiScale(centerPt);

                // Convert Pixel bounds to WPF Coordinates
                double sLeft = screen.Bounds.Left / dpiScale;
                double sTop = screen.Bounds.Top / dpiScale;
                double sRight = screen.Bounds.Right / dpiScale;
                double sBottom = screen.Bounds.Bottom / dpiScale;

                // Horizontal Screen Snaps
                CheckSnap(currentLeft, sLeft, ref minDeltaX);
                CheckSnap(currentRight, sRight, ref minDeltaX);

                // Vertical Screen Snaps
                CheckSnap(currentTop, sTop, ref minDeltaY);
                CheckSnap(currentBottom, sBottom, ref minDeltaY);
            }

            // 3. Apply the smallest valid delta found
            double finalX = (Math.Abs(minDeltaX) < double.MaxValue) ? currentLeft + minDeltaX : currentLeft;
            double finalY = (Math.Abs(minDeltaY) < double.MaxValue) ? currentTop + minDeltaY : currentTop;

            return (finalX, finalY);
        }

        // Helper to check if a snap point is closer than the current best
        private static void CheckSnap(double currentPos, double targetPos, ref double minDelta)
        {
            double delta = targetPos - currentPos;

            // Check if within threshold AND closer than any previous match
            if (Math.Abs(delta) <= SnapThreshold && Math.Abs(delta) < Math.Abs(minDelta))
            {
                minDelta = delta;
            }
        }
    }
}