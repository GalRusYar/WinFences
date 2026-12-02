using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Newtonsoft.Json.Linq;

namespace Desktop_Fences
{
    /// <summary>
    /// Manages Android-style Folder Fences ("Папка-контейнер"):
    /// compact 1-icon footprint with a 2x2 preview of the first 4 shortcuts when closed,
    /// smoothly expanding into a scrollable fence container when clicked and collapsing back when closed.
    /// </summary>
    public static class FolderFenceManager
    {
        public const double ClosedWidth = 80.0;
        public const double ClosedHeight = 100.0;
        public const double DefaultExpandedWidth = 270.0;
        public const double DefaultExpandedHeight = 260.0;

        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const uint GA_ROOT = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        private sealed class FolderWindowState
        {
            public string FenceId { get; set; }
            public NonActivatingWindow Window { get; set; }
            public Border OuterBorder { get; set; }
            public DockPanel ExpandedPanel { get; set; }
            public Grid ClosedView { get; set; }
            public Border ClosedIconBox { get; set; }
            public UniformGrid PreviewGrid { get; set; }
            public TextBlock ClosedTitleLabel { get; set; }
            public TextBlock CloseButton { get; set; }
            public TextBox TitleTextBox { get; set; }
            public bool IsOpen { get; set; }
            public bool IsHovered { get; set; }
            public bool IsDragHighlighted { get; set; }
            public double ClosedX { get; set; }
            public double ClosedY { get; set; }
            public double OpenOriginX { get; set; }
            public double OpenOriginY { get; set; }
            public long LastStateChangeTick { get; set; }
            public int TransitionVersion { get; set; }
        }

        private static readonly Dictionary<string, FolderWindowState> _states = new Dictionary<string, FolderWindowState>(StringComparer.OrdinalIgnoreCase);
        private static string _activeOpenFolderId;
        private static string _pendingOutsideClickFenceId;

        public static bool HasOpenFolder => !string.IsNullOrEmpty(_activeOpenFolderId) && _states.ContainsKey(_activeOpenFolderId);

        public static bool IsFolderFence(dynamic fence)
        {
            try
            {
                return string.Equals(fence?.ItemsType?.ToString(), "Folder", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsShortcutFence(dynamic fence)
        {
            try
            {
                string type = fence?.ItemsType?.ToString();
                return string.Equals(type, "Data", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(type, "Folder", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsFolderWindow(NonActivatingWindow win)
        {
            string id = win?.Tag?.ToString();
            return !string.IsNullOrEmpty(id) && _states.ContainsKey(id);
        }

        public static bool IsFolderOpen(NonActivatingWindow win)
        {
            string id = win?.Tag?.ToString();
            return IsFolderOpen(id);
        }

        public static bool IsFolderOpen(string fenceId)
        {
            return !string.IsNullOrEmpty(fenceId) &&
                   _states.TryGetValue(fenceId, out var state) &&
                   state.IsOpen;
        }

        public static bool WasRecentlyStateChanged(string fenceId, long thresholdMs = 350)
        {
            if (string.IsNullOrEmpty(fenceId) || !_states.TryGetValue(fenceId, out var state))
                return false;
            return (Environment.TickCount64 - state.LastStateChangeTick) < thresholdMs;
        }

        public static string GenerateUniqueFolderName()
        {
            string baseName = LocalizationManager.T("Folder");
            if (string.IsNullOrWhiteSpace(baseName)) baseName = "Folder";

            string candidate = baseName;
            int counter = 2;
            try
            {
                var existingTitles = FenceDataManager.FenceData?
                    .Select(f => (string)(f?.Title?.ToString() ?? ""))
                    .Where(t => !string.IsNullOrEmpty(t))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase) ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                while (existingTitles.Contains(candidate))
                {
                    candidate = $"{baseName} {counter++}";
                }
            }
            catch { }

            return candidate;
        }

        public static void EnsureFolderDefaults(IDictionary<string, object> fenceDict)
        {
            if (fenceDict == null) return;

            double x = fenceDict.ContainsKey("X") ? Utility.TryParseDoubleInvariant(fenceDict["X"], 20) : 20;
            double y = fenceDict.ContainsKey("Y") ? Utility.TryParseDoubleInvariant(fenceDict["Y"], 20) : 20;

            if (!fenceDict.ContainsKey("ClosedX") || Utility.TryParseDoubleInvariant(fenceDict["ClosedX"], double.NaN) is double cx && double.IsNaN(cx))
                fenceDict["ClosedX"] = x;

            if (!fenceDict.ContainsKey("ClosedY") || Utility.TryParseDoubleInvariant(fenceDict["ClosedY"], double.NaN) is double cy && double.IsNaN(cy))
                fenceDict["ClosedY"] = y;

            double expW = fenceDict.ContainsKey("ExpandedWidth") ? Utility.TryParseDoubleInvariant(fenceDict["ExpandedWidth"], 0) : 0;
            if (expW < 160) fenceDict["ExpandedWidth"] = DefaultExpandedWidth;

            double expH = fenceDict.ContainsKey("ExpandedHeight") ? Utility.TryParseDoubleInvariant(fenceDict["ExpandedHeight"], 0) : 0;
            if (expH < 140) fenceDict["ExpandedHeight"] = DefaultExpandedHeight;

            fenceDict["Width"] = ClosedWidth;
            fenceDict["Height"] = ClosedHeight;
            fenceDict["UnrolledHeight"] = fenceDict["ExpandedHeight"];
            fenceDict["IsRolled"] = "false";
            fenceDict["TabsEnabled"] = "false";
        }

        public static (double X, double Y) GetClosedPosition(dynamic fence)
        {
            double x = Utility.TryParseDoubleInvariant(GetProperty(fence, "ClosedX"), double.NaN);
            double y = Utility.TryParseDoubleInvariant(GetProperty(fence, "ClosedY"), double.NaN);

            if (double.IsNaN(x)) x = Utility.TryParseDoubleInvariant(GetProperty(fence, "X"), 20);
            if (double.IsNaN(y)) y = Utility.TryParseDoubleInvariant(GetProperty(fence, "Y"), 20);
            return (x, y);
        }

        public static (double Width, double Height) GetExpandedSize(dynamic fence)
        {
            double w = Utility.TryParseDoubleInvariant(GetProperty(fence, "ExpandedWidth"), DefaultExpandedWidth);
            double h = Utility.TryParseDoubleInvariant(GetProperty(fence, "ExpandedHeight"), DefaultExpandedHeight);
            return (Math.Max(180, w), Math.Max(150, h));
        }

        public static void ClearAll()
        {
            _states.Clear();
            _activeOpenFolderId = null;
            _pendingOutsideClickFenceId = null;
        }

        public static void UnregisterFolderFence(string fenceId)
        {
            if (string.IsNullOrEmpty(fenceId)) return;
            _states.Remove(fenceId);
            if (string.Equals(_activeOpenFolderId, fenceId, StringComparison.OrdinalIgnoreCase))
                _activeOpenFolderId = null;
            if (string.Equals(_pendingOutsideClickFenceId, fenceId, StringComparison.OrdinalIgnoreCase))
                _pendingOutsideClickFenceId = null;
        }

        public static void SetupFolderFenceUI(
            NonActivatingWindow win,
            dynamic fence,
            Border outerBorder,
            DockPanel expandedPanel,
            Grid titleGrid,
            TextBox titleTextBox,
            Func<dynamic, ContextMenu> buildClosedContextMenu)
        {
            string fenceId = fence.Id?.ToString() ?? win.Tag?.ToString();
            if (string.IsNullOrEmpty(fenceId)) return;

            var (closedX, closedY) = GetClosedPosition((object)fence);

            // Add collapse/close button in Column 2 of the expanded titlebar
            TextBlock closeButton = new TextBlock
            {
                Name = "FolderCloseIcon",
                Text = "✕",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 5, 4, 0),
                ToolTip = LocalizationManager.T("Close folder"),
                Opacity = 0.65
            };
            closeButton.MouseEnter += (s, e) => closeButton.Opacity = 1.0;
            closeButton.MouseLeave += (s, e) => closeButton.Opacity = 0.65;
            closeButton.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ChangedButton == MouseButton.Left)
                {
                    e.Handled = true;
                    CloseFolderFence(win, animate: true);
                }
            };
            Grid.SetColumn(closeButton, 2);
            titleGrid.Children.Add(closeButton);

            // Build Closed Folder View (Android folder icon: 68x68 rounded container + 2x2 mini-icons + title below)
            Grid closedView = new Grid
            {
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            closedView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(72) });
            closedView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border closedIconBox = new Border
            {
                Width = 68,
                Height = 68,
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(7),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            UniformGrid previewGrid = new UniformGrid
            {
                Rows = 2,
                Columns = 2,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            closedIconBox.Child = previewGrid;
            Grid.SetRow(closedIconBox, 0);
            closedView.Children.Add(closedIconBox);

            TextBlock closedTitleLabel = new TextBlock
            {
                Text = fence.Title?.ToString() ?? "",
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 28,
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(2, 1, 2, 0),
                Foreground = Brushes.White
            };
            Grid.SetRow(closedTitleLabel, 1);
            closedView.Children.Add(closedTitleLabel);

            // Host both Expanded and Closed views inside outerBorder
            Grid switchGrid = new Grid();
            outerBorder.Child = switchGrid;
            switchGrid.Children.Add(expandedPanel);
            switchGrid.Children.Add(closedView);

            // Start in closed state
            expandedPanel.Visibility = Visibility.Collapsed;
            closedView.Visibility = Visibility.Visible;
            win.ResizeMode = ResizeMode.NoResize;
            win.Width = ClosedWidth;
            win.Height = ClosedHeight;
            win.Left = closedX;
            win.Top = closedY;

            var state = new FolderWindowState
            {
                FenceId = fenceId,
                Window = win,
                OuterBorder = outerBorder,
                ExpandedPanel = expandedPanel,
                ClosedView = closedView,
                ClosedIconBox = closedIconBox,
                PreviewGrid = previewGrid,
                ClosedTitleLabel = closedTitleLabel,
                CloseButton = closeButton,
                TitleTextBox = titleTextBox,
                IsOpen = false,
                ClosedX = closedX,
                ClosedY = closedY,
                OpenOriginX = closedX,
                OpenOriginY = closedY,
                LastStateChangeTick = 0
            };
            _states[fenceId] = state;

            // Attach click vs drag on ClosedView
            bool trackingClosedPress = false;
            bool didDragClosed = false;
            Point pressScreenDip = default;

            closedView.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ChangedButton != MouseButton.Left) return;
                trackingClosedPress = true;
                didDragClosed = false;
                try { pressScreenDip = closedView.PointToScreen(e.GetPosition(closedView)); } catch { }
                closedView.CaptureMouse();
                e.Handled = true;
            };

            closedView.MouseMove += (s, e) =>
            {
                if (!trackingClosedPress) return;
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    trackingClosedPress = false;
                    if (closedView.IsMouseCaptured) closedView.ReleaseMouseCapture();
                    return;
                }

                try
                {
                    Point currentScreenDip = closedView.PointToScreen(e.GetPosition(closedView));
                    double dx = Math.Abs(currentScreenDip.X - pressScreenDip.X);
                    double dy = Math.Abs(currentScreenDip.Y - pressScreenDip.Y);
                    if (dx >= 5.0 || dy >= 5.0)
                    {
                        trackingClosedPress = false;
                        if (closedView.IsMouseCaptured) closedView.ReleaseMouseCapture();

                        var liveFence = GetLiveFence(fenceId);
                        bool isLocked = liveFence?.IsLocked?.ToString().ToLower() == "true";
                        if (!isLocked)
                        {
                            didDragClosed = true;
                            win.DragMove();
                        }
                    }
                }
                catch
                {
                    trackingClosedPress = false;
                    if (closedView.IsMouseCaptured) closedView.ReleaseMouseCapture();
                }
            };

            closedView.MouseLeftButtonUp += (s, e) =>
            {
                bool wasTracking = trackingClosedPress;
                trackingClosedPress = false;
                if (closedView.IsMouseCaptured) closedView.ReleaseMouseCapture();

                if (wasTracking && !didDragClosed)
                {
                    var liveFence = GetLiveFence(fenceId) ?? fence;
                    OpenFolderFence(win, liveFence);
                    e.Handled = true;
                }
                didDragClosed = false;
            };

            closedView.MouseEnter += (s, e) =>
            {
                state.IsHovered = true;
                if (!state.IsOpen) ApplyClosedVisuals(win, GetLiveFence(fenceId) ?? fence);
            };

            closedView.MouseLeave += (s, e) =>
            {
                state.IsHovered = false;
                if (!state.IsOpen) ApplyClosedVisuals(win, GetLiveFence(fenceId) ?? fence);
            };

            // Context menu when right-clicking the closed folder icon
            if (buildClosedContextMenu != null)
            {
                closedView.ContextMenu = buildClosedContextMenu(fence);
            }

            // Drag feedback when hovering files/icons over closed folder
            win.DragEnter += (s, e) =>
            {
                if (!state.IsOpen)
                {
                    state.IsDragHighlighted = true;
                    ApplyClosedVisuals(win, GetLiveFence(fenceId) ?? fence);
                }
            };
            win.DragLeave += (s, e) =>
            {
                if (state.IsDragHighlighted)
                {
                    state.IsDragHighlighted = false;
                    if (!state.IsOpen) ApplyClosedVisuals(win, GetLiveFence(fenceId) ?? fence);
                }
            };
            win.Drop += (s, e) =>
            {
                if (state.IsDragHighlighted)
                {
                    state.IsDragHighlighted = false;
                    if (!state.IsOpen) ApplyClosedVisuals(win, GetLiveFence(fenceId) ?? fence);
                }
            };

            // Escape closes open folder when focused
            win.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && state.IsOpen && !IconDragDropManager.IsDragging)
                {
                    if (titleTextBox != null && titleTextBox.IsVisible) return;
                    CloseFolderFence(win, animate: true);
                    e.Handled = true;
                }
            };

            win.Closed += (s, e) => UnregisterFolderFence(fenceId);

            RefreshClosedPreview(win, fence);
            ApplyClosedVisuals(win, fence);
        }

        public static void OpenFolderFence(NonActivatingWindow win, dynamic fence = null)
        {
            if (win == null) return;
            string fenceId = win.Tag?.ToString();
            if (string.IsNullOrEmpty(fenceId) || !_states.TryGetValue(fenceId, out var state)) return;
            if (state.IsOpen) return;

            // Close any other open folder first (Android 1-folder-open behavior)
            CloseActiveFolderIfAny(exceptFenceId: fenceId, animate: true);

            dynamic liveFence = GetLiveFence(fenceId) ?? fence;
            if (liveFence == null) return;

            // Stop any running animation and capture true closed position
            win.BeginAnimation(Window.LeftProperty, null);
            win.BeginAnimation(Window.TopProperty, null);
            win.BeginAnimation(Window.WidthProperty, null);
            win.BeginAnimation(Window.HeightProperty, null);

            state.ClosedX = win.Left;
            state.ClosedY = win.Top;

            var (expW, expH) = GetExpandedSize((object)liveFence);
            var (targetX, targetY) = CalculateExpandedPosition(state.ClosedX, state.ClosedY, expW, expH);

            state.OpenOriginX = targetX;
            state.OpenOriginY = targetY;
            state.IsOpen = true;
            state.IsHovered = false;
            state.IsDragHighlighted = false;
            state.LastStateChangeTick = Environment.TickCount64;
            int transitionVersion = ++state.TransitionVersion;
            _activeOpenFolderId = fenceId;

            FenceManager.AddToTransition(fenceId);

            // Switch visual tree to expanded fence view
            state.ClosedView.Visibility = Visibility.Collapsed;
            state.ExpandedPanel.Visibility = Visibility.Visible;
            state.ExpandedPanel.Opacity = 0.0;

            string customColor = GetProperty(liveFence, "CustomColor");
            Utility.ApplyTintAndColorToFence(win, string.IsNullOrEmpty(customColor) ? SettingsManager.SelectedColor : customColor);

            var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
            var duration = TimeSpan.FromMilliseconds(200);

            var animLeft = new DoubleAnimation(state.ClosedX, targetX, duration) { EasingFunction = easeOut };
            var animTop = new DoubleAnimation(state.ClosedY, targetY, duration) { EasingFunction = easeOut };
            var animWidth = new DoubleAnimation(ClosedWidth, expW, duration) { EasingFunction = easeOut };
            var animHeight = new DoubleAnimation(ClosedHeight, expH, duration) { EasingFunction = easeOut };
            var animFade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = easeOut };

            animHeight.Completed += (s, e) =>
            {
                if (transitionVersion != state.TransitionVersion) return;

                win.BeginAnimation(Window.LeftProperty, null);
                win.BeginAnimation(Window.TopProperty, null);
                win.BeginAnimation(Window.WidthProperty, null);
                win.BeginAnimation(Window.HeightProperty, null);
                state.ExpandedPanel.BeginAnimation(UIElement.OpacityProperty, null);

                if (state.IsOpen)
                {
                    win.Left = targetX;
                    win.Top = targetY;
                    win.Width = expW;
                    win.Height = expH;
                    state.ExpandedPanel.Opacity = 1.0;

                    var currentLive = GetLiveFence(fenceId);
                    bool isLocked = currentLive?.IsLocked?.ToString().ToLower() == "true";
                    win.ResizeMode = isLocked ? ResizeMode.NoResize : ResizeMode.CanResizeWithGrip;
                }

                FenceManager.RemoveFromTransition(fenceId);
            };

            win.BeginAnimation(Window.LeftProperty, animLeft);
            win.BeginAnimation(Window.TopProperty, animTop);
            win.BeginAnimation(Window.WidthProperty, animWidth);
            win.BeginAnimation(Window.HeightProperty, animHeight);
            state.ExpandedPanel.BeginAnimation(UIElement.OpacityProperty, animFade);
        }

        public static void CloseFolderFence(NonActivatingWindow win, bool animate = true)
        {
            if (win == null) return;
            string fenceId = win.Tag?.ToString();
            if (string.IsNullOrEmpty(fenceId) || !_states.TryGetValue(fenceId, out var state)) return;
            if (!state.IsOpen) return;

            // Cancel active rename if open
            if (state.TitleTextBox != null && state.TitleTextBox.IsVisible)
            {
                state.TitleTextBox.Visibility = Visibility.Collapsed;
                win.EndKeyboardInteractiveEdit();
            }

            dynamic liveFence = GetLiveFence(fenceId);

            // Save latest expanded dimensions if user resized it
            double currentW = win.Width;
            double currentH = win.Height;
            if (liveFence != null && currentW >= 160 && currentH >= 140)
            {
                UpdateFenceDictionary(fenceId, dict =>
                {
                    dict["ExpandedWidth"] = currentW;
                    dict["ExpandedHeight"] = currentH;
                }, save: false);
            }

            // If user dragged the open folder window to a new area, shift ClosedX/ClosedY accordingly
            double deltaX = win.Left - state.OpenOriginX;
            double deltaY = win.Top - state.OpenOriginY;
            if (Math.Abs(deltaX) > 2.0 || Math.Abs(deltaY) > 2.0)
            {
                state.ClosedX += deltaX;
                state.ClosedY += deltaY;
                var clamped = ClampClosedToScreen(state.ClosedX, state.ClosedY);
                state.ClosedX = clamped.X;
                state.ClosedY = clamped.Y;
            }

            double targetX = state.ClosedX;
            double targetY = state.ClosedY;

            state.IsOpen = false;
            state.LastStateChangeTick = Environment.TickCount64;
            int transitionVersion = ++state.TransitionVersion;
            if (string.Equals(_activeOpenFolderId, fenceId, StringComparison.OrdinalIgnoreCase))
                _activeOpenFolderId = null;

            win.ResizeMode = ResizeMode.NoResize;

            UpdateFenceDictionary(fenceId, dict =>
            {
                dict["X"] = targetX;
                dict["Y"] = targetY;
                dict["ClosedX"] = targetX;
                dict["ClosedY"] = targetY;
                dict["Width"] = ClosedWidth;
                dict["Height"] = ClosedHeight;
            }, save: true);

            void FinishCollapse()
            {
                win.BeginAnimation(Window.LeftProperty, null);
                win.BeginAnimation(Window.TopProperty, null);
                win.BeginAnimation(Window.WidthProperty, null);
                win.BeginAnimation(Window.HeightProperty, null);
                state.ExpandedPanel.BeginAnimation(UIElement.OpacityProperty, null);

                win.Left = targetX;
                win.Top = targetY;
                win.Width = ClosedWidth;
                win.Height = ClosedHeight;

                state.ExpandedPanel.Visibility = Visibility.Collapsed;
                state.ExpandedPanel.Opacity = 1.0;
                state.ClosedView.Visibility = Visibility.Visible;

                var fresh = GetLiveFence(fenceId);
                RefreshClosedPreview(win, fresh);
                ApplyClosedVisuals(win, fresh);
                FenceManager.RemoveFromTransition(fenceId);
            }

            if (!animate)
            {
                FinishCollapse();
                return;
            }

            FenceManager.AddToTransition(fenceId);

            var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
            var duration = TimeSpan.FromMilliseconds(180);

            var animLeft = new DoubleAnimation(win.Left, targetX, duration) { EasingFunction = ease };
            var animTop = new DoubleAnimation(win.Top, targetY, duration) { EasingFunction = ease };
            var animWidth = new DoubleAnimation(win.Width, ClosedWidth, duration) { EasingFunction = ease };
            var animHeight = new DoubleAnimation(win.Height, ClosedHeight, duration) { EasingFunction = ease };
            var animFade = new DoubleAnimation(state.ExpandedPanel.Opacity, 0.0, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease };

            animHeight.Completed += (s, e) =>
            {
                if (transitionVersion != state.TransitionVersion) return;

                if (!state.IsOpen) FinishCollapse();
                else FenceManager.RemoveFromTransition(fenceId);
            };

            win.BeginAnimation(Window.LeftProperty, animLeft);
            win.BeginAnimation(Window.TopProperty, animTop);
            win.BeginAnimation(Window.WidthProperty, animWidth);
            win.BeginAnimation(Window.HeightProperty, animHeight);
            state.ExpandedPanel.BeginAnimation(UIElement.OpacityProperty, animFade);
        }

        public static void CloseActiveFolderIfAny(string exceptFenceId = null, bool animate = true)
        {
            if (string.IsNullOrEmpty(_activeOpenFolderId)) return;
            if (!string.IsNullOrEmpty(exceptFenceId) &&
                string.Equals(_activeOpenFolderId, exceptFenceId, StringComparison.OrdinalIgnoreCase))
                return;

            if (_states.TryGetValue(_activeOpenFolderId, out var state) && state.IsOpen && state.Window != null)
            {
                CloseFolderFence(state.Window, animate);
            }
        }

        public static void RefreshClosedPreview(NonActivatingWindow win, dynamic fence = null)
        {
            if (win == null) return;
            string fenceId = win.Tag?.ToString();
            if (string.IsNullOrEmpty(fenceId) || !_states.TryGetValue(fenceId, out var state)) return;

            dynamic liveFence = fence ?? GetLiveFence(fenceId);
            if (liveFence == null) return;

            try
            {
                string title = GetProperty(liveFence, "Title") ?? "";
                state.ClosedTitleLabel.Text = title;

                bool grayscale = string.Equals(GetProperty(liveFence, "GrayscaleIcons"), "true", StringComparison.OrdinalIgnoreCase);
                JArray items = liveFence is JObject jObj
                    ? jObj["Items"] as JArray
                    : liveFence.Items as JArray;

                var realItems = (items ?? new JArray())
                    .OfType<JObject>()
                    .OrderBy(i => i["DisplayOrder"]?.Type == JTokenType.Integer ? i["DisplayOrder"].Value<int>() : 0)
                    .Where(i => !(i["Filename"]?.ToString()?.StartsWith("INTERNAL_BLANK_", StringComparison.Ordinal) ?? false))
                    .ToList();

                int totalCount = realItems.Count;
                var top4 = realItems.Take(4).ToList();

                state.PreviewGrid.Children.Clear();

                for (int i = 0; i < 4; i++)
                {
                    if (i < top4.Count)
                    {
                        var itemObj = top4[i];
                        var itemDict = itemObj.ToObject<IDictionary<string, object>>();
                        var resolved = FenceManager.ResolveItemIconSource(itemDict, grayscale);

                        var img = new Image
                        {
                            Source = resolved.Icon,
                            Width = 22,
                            Height = 22,
                            Margin = new Thickness(1),
                            Stretch = Stretch.Uniform,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        state.PreviewGrid.Children.Add(img);
                    }
                    else if (totalCount == 0)
                    {
                        // Subtle 2x2 empty slots so an empty folder clearly looks like an Android folder container
                        state.PreviewGrid.Children.Add(new Border
                        {
                            Width = 17,
                            Height = 17,
                            CornerRadius = new CornerRadius(4),
                            Background = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)),
                            BorderBrush = new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)),
                            BorderThickness = new Thickness(1),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        });
                    }
                    else
                    {
                        state.PreviewGrid.Children.Add(new Border { Background = Brushes.Transparent });
                    }
                }

                state.ClosedView.ToolTip = totalCount > 0
                    ? $"{title} ({totalCount})"
                    : $"{title} — {LocalizationManager.T("Empty folder")}";
            }
            catch (Exception ex)
            {
                LogManager.Log(LogManager.LogLevel.Warn, LogManager.LogCategory.UI, $"Error refreshing folder preview: {ex.Message}");
            }
        }

        public static void RefreshTitle(string fenceId, string newTitle)
        {
            if (string.IsNullOrEmpty(fenceId) || !_states.TryGetValue(fenceId, out var state)) return;
            state.ClosedTitleLabel.Text = newTitle ?? "";
            RefreshClosedPreview(state.Window);
        }

        public static void ApplyClosedVisuals(NonActivatingWindow win, dynamic fence = null)
        {
            if (win == null) return;
            string fenceId = win.Tag?.ToString();
            if (string.IsNullOrEmpty(fenceId) || !_states.TryGetValue(fenceId, out var state)) return;
            if (state.IsOpen) return;

            dynamic liveFence = fence ?? GetLiveFence(fenceId);

            // Disable DWM blur & rounded region on outer window so bottom title stays crisp & unblurred
            state.OuterBorder.Background = Brushes.Transparent;
            state.OuterBorder.BorderBrush = null;
            state.OuterBorder.BorderThickness = new Thickness(0);
            Win11ThemeManager.ApplyWindowGlass(win, Colors.Transparent, 0, false);

            var palette = Win11ThemeManager.GetPalette();
            string customColor = GetProperty(liveFence, "CustomColor");
            string effectiveColor = !string.IsNullOrEmpty(customColor) ? customColor : SettingsManager.SelectedColor;
            Color baseColor = Utility.GetColorFromName(effectiveColor);

            int alphaBasis = SettingsManager.TintValue > 0 ? Math.Max(68, SettingsManager.TintValue) : 42;
            Color glass = Win11ThemeManager.ComputeGlassColor(
                baseColor,
                palette.IsDark,
                SettingsManager.GlassBrightness,
                SettingsManager.GlassTintStrength,
                alphaBasis);

            if (state.IsHovered && !state.IsDragHighlighted)
            {
                byte boostedA = (byte)Math.Min(235, glass.A + 22);
                glass = Color.FromArgb(boostedA, glass.R, glass.G, glass.B);
            }

            state.ClosedIconBox.Background = new SolidColorBrush(glass);

            // Border for closed container square
            if (state.IsDragHighlighted)
            {
                state.ClosedIconBox.BorderBrush = new SolidColorBrush(Win11ThemeManager.ReadWindowsAccentColor());
                state.ClosedIconBox.BorderThickness = new Thickness(2);
            }
            else
            {
                Brush customBorderBrush = null;
                double customThick = 0;
                try
                {
                    string borderColorName = GetProperty(liveFence, "FenceBorderColor");
                    int parsedThick = Convert.ToInt32(GetProperty(liveFence, "FenceBorderThickness") ?? "2");
                    if (!string.IsNullOrEmpty(borderColorName) && parsedThick > 0)
                    {
                        customBorderBrush = new SolidColorBrush(Utility.GetColorFromName(borderColorName));
                        customThick = Math.Min(2.0, parsedThick);
                    }
                }
                catch { }

                if (customBorderBrush != null && customThick > 0)
                {
                    state.ClosedIconBox.BorderBrush = customBorderBrush;
                    state.ClosedIconBox.BorderThickness = new Thickness(customThick);
                }
                else
                {
                    byte borderAlpha = state.IsHovered ? (byte)115 : (byte)65;
                    Color borderCol = palette.IsDark
                        ? Color.FromArgb(borderAlpha, 255, 255, 255)
                        : Color.FromArgb(borderAlpha, 0, 0, 0);
                    state.ClosedIconBox.BorderBrush = new SolidColorBrush(borderCol);
                    state.ClosedIconBox.BorderThickness = new Thickness(1);
                }
            }

            // Title label appearance
            Brush labelBrush = Brushes.White;
            try
            {
                string titleCol = GetProperty(liveFence, "TitleTextColor");
                string textCol = GetProperty(liveFence, "TextColor");
                string chosen = !string.IsNullOrEmpty(titleCol) ? titleCol : textCol;
                if (!string.IsNullOrEmpty(chosen))
                    labelBrush = new SolidColorBrush(Utility.GetColorFromName(chosen));
            }
            catch { }

            state.ClosedTitleLabel.Foreground = labelBrush;
            bool isBold = string.Equals(GetProperty(liveFence, "BoldTitleText"), "true", StringComparison.OrdinalIgnoreCase);
            state.ClosedTitleLabel.FontWeight = isBold ? FontWeights.Bold : FontWeights.SemiBold;

            bool disableShadow = string.Equals(GetProperty(liveFence, "DisableTextShadow"), "true", StringComparison.OrdinalIgnoreCase);
            state.ClosedTitleLabel.Effect = disableShadow
                ? null
                : new DropShadowEffect { Color = Colors.Black, Direction = 315, ShadowDepth = 1.5, BlurRadius = 3, Opacity = 0.85 };
        }

        public static void UpdateClosedPositionFromDrag(NonActivatingWindow win, double newLeft, double newTop, bool save)
        {
            string fenceId = win?.Tag?.ToString();
            if (string.IsNullOrEmpty(fenceId) || !_states.TryGetValue(fenceId, out var state)) return;
            if (state.IsOpen) return;

            state.ClosedX = newLeft;
            state.ClosedY = newTop;

            UpdateFenceDictionary(fenceId, dict =>
            {
                dict["X"] = newLeft;
                dict["Y"] = newTop;
                dict["ClosedX"] = newLeft;
                dict["ClosedY"] = newTop;
            }, save);
        }

        public static void HandleGlobalMouseButton(int msg, int screenX, int screenY)
        {
            if (!HasOpenFolder)
            {
                _pendingOutsideClickFenceId = null;
                return;
            }

            if (!_states.TryGetValue(_activeOpenFolderId, out var openState) || !openState.IsOpen || openState.Window == null)
            {
                _pendingOutsideClickFenceId = null;
                return;
            }

            if (msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN)
            {
                if ((Environment.TickCount64 - openState.LastStateChangeTick) < 220)
                {
                    _pendingOutsideClickFenceId = null;
                    return;
                }

                if (IsPointInsideWindowOrOwnedPopup(screenX, screenY, openState.Window))
                {
                    _pendingOutsideClickFenceId = null;
                }
                else
                {
                    _pendingOutsideClickFenceId = openState.FenceId;
                }
            }
            else if (msg == WM_LBUTTONUP || msg == WM_RBUTTONUP)
            {
                string targetFenceId = _pendingOutsideClickFenceId;
                _pendingOutsideClickFenceId = null;

                if (string.IsNullOrEmpty(targetFenceId) ||
                    !string.Equals(targetFenceId, _activeOpenFolderId, StringComparison.OrdinalIgnoreCase))
                    return;

                if ((Environment.TickCount64 - openState.LastStateChangeTick) < 220)
                    return;

                if (ShouldSuppressOutsideClose(openState))
                    return;

                if (IsPointInsideWindowOrOwnedPopup(screenX, screenY, openState.Window))
                    return;

                CloseFolderFence(openState.Window, animate: true);
            }
        }

        private static bool ShouldSuppressOutsideClose(FolderWindowState openState)
        {
            if (IconDragDropManager.IsDragging || IconDragDropManager.IsOleDragActive)
                return true;

            if (openState.TitleTextBox != null && openState.TitleTextBox.IsVisible)
                return true;

            // Keep open if any dialog/tool window is currently open
            bool hasOpenDialog = Application.Current.Windows.OfType<Window>()
                .Any(w => w.IsVisible && !(w is NonActivatingWindow) && w.Width > 0);
            if (hasOpenDialog) return true;

            return false;
        }

        private static bool IsPointInsideWindowOrOwnedPopup(int screenX, int screenY, NonActivatingWindow openWindow)
        {
            try
            {
                IntPtr openHwnd = new WindowInteropHelper(openWindow).Handle;
                if (openHwnd != IntPtr.Zero && GetWindowRect(openHwnd, out RECT rect))
                {
                    if (screenX >= rect.Left && screenX <= rect.Right &&
                        screenY >= rect.Top && screenY <= rect.Bottom)
                    {
                        return true;
                    }
                }

                IntPtr hitHwnd = WindowFromPoint(new POINT { X = screenX, Y = screenY });
                if (hitHwnd != IntPtr.Zero)
                {
                    IntPtr rootHwnd = GetAncestor(hitHwnd, GA_ROOT);
                    if (rootHwnd == IntPtr.Zero) rootHwnd = hitHwnd;

                    if (rootHwnd == openHwnd) return true;

                    GetWindowThreadProcessId(rootHwnd, out uint pid);
                    if (pid == GetCurrentProcessId())
                    {
                        // If the clicked window belongs to our process and is NOT another NonActivatingWindow,
                        // it's a ContextMenu, ToolTip, or popup belonging to our UI.
                        bool isOtherFence = Application.Current.Windows.OfType<NonActivatingWindow>()
                            .Any(w => w != openWindow && new WindowInteropHelper(w).Handle == rootHwnd);
                        if (!isOtherFence) return true;
                    }
                }
            }
            catch { }

            return false;
        }

        private static (double X, double Y) CalculateExpandedPosition(double closedX, double closedY, double expW, double expH)
        {
            double centerX = closedX + ClosedWidth / 2.0;
            double centerY = closedY + ClosedHeight / 2.0;
            double targetX = centerX - expW / 2.0;
            double targetY = centerY - expH / 2.0;

            try
            {
                var dpi = GetDpiScaleAtDip(centerX, centerY);
                var screen = System.Windows.Forms.Screen.FromPoint(
                    new System.Drawing.Point((int)(centerX * dpi), (int)(centerY * dpi)));
                var workArea = screen.WorkingArea;

                double workLeft = workArea.Left / dpi;
                double workTop = workArea.Top / dpi;
                double workRight = workArea.Right / dpi;
                double workBottom = workArea.Bottom / dpi;

                if (targetX + expW > workRight) targetX = workRight - expW - 6;
                if (targetY + expH > workBottom) targetY = workBottom - expH - 6;
                if (targetX < workLeft) targetX = workLeft + 6;
                if (targetY < workTop) targetY = workTop + 6;
            }
            catch { }

            return (targetX, targetY);
        }

        private static (double X, double Y) ClampClosedToScreen(double closedX, double closedY)
        {
            try
            {
                var dpi = GetDpiScaleAtDip(closedX, closedY);
                var screen = System.Windows.Forms.Screen.FromPoint(
                    new System.Drawing.Point((int)(closedX * dpi), (int)(closedY * dpi)));
                var workArea = screen.WorkingArea;

                double workLeft = workArea.Left / dpi;
                double workTop = workArea.Top / dpi;
                double workRight = workArea.Right / dpi;
                double workBottom = workArea.Bottom / dpi;

                if (closedX + ClosedWidth > workRight) closedX = workRight - ClosedWidth;
                if (closedY + ClosedHeight > workBottom) closedY = workBottom - ClosedHeight;
                if (closedX < workLeft) closedX = workLeft;
                if (closedY < workTop) closedY = workTop;
            }
            catch { }

            return (closedX, closedY);
        }

        private static double GetDpiScaleAtDip(double dipX, double dipY)
        {
            try
            {
                return Utility.GetMonitorDpiScale(new System.Drawing.Point((int)dipX, (int)dipY));
            }
            catch
            {
                return 1.0;
            }
        }

        private static dynamic GetLiveFence(string fenceId)
        {
            if (string.IsNullOrEmpty(fenceId) || FenceDataManager.FenceData == null) return null;
            return FenceDataManager.FenceData.FirstOrDefault(f => f.Id?.ToString() == fenceId);
        }

        private static string GetProperty(dynamic fence, string propName)
        {
            try
            {
                if (fence == null) return null;
                if (fence is JObject jObj) return jObj[propName]?.ToString();
                if (fence is IDictionary<string, object> dict && dict.TryGetValue(propName, out var val))
                    return val?.ToString();
                return fence.GetType().GetProperty(propName)?.GetValue(fence, null)?.ToString();
            }
            catch
            {
                return null;
            }
        }

        private static void UpdateFenceDictionary(string fenceId, Action<IDictionary<string, object>> updater, bool save)
        {
            try
            {
                int idx = FenceDataManager.FenceData?.FindIndex(f => f.Id?.ToString() == fenceId) ?? -1;
                if (idx < 0) return;

                dynamic live = FenceDataManager.FenceData[idx];
                bool isJObj = live is JObject;
                IDictionary<string, object> dict = live as IDictionary<string, object>
                    ?? ((JObject)live).ToObject<IDictionary<string, object>>();

                updater(dict);

                if (isJObj)
                {
                    FenceDataManager.FenceData[idx] = JObject.FromObject(dict);
                }

                if (save)
                {
                    FenceDataManager.SaveFenceData();
                }
            }
            catch (Exception ex)
            {
                LogManager.Log(LogManager.LogLevel.Warn, LogManager.LogCategory.FenceUpdate, $"Folder state save error: {ex.Message}");
            }
        }
    }
}
