using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Desktop_Fences
{
    /// <summary>
    /// Manages Windows 11 Fluent Design (Dark/Light Mode, Mica/Acrylic Glass,
    /// #202020/#2B2B2B/#383838/#60CDFF palette, 8px/4px geometry, Segoe UI Variable).
    /// </summary>
    public static class Win11ThemeManager
    {
        #region Win32 / DWM Interop

        private enum AccentState
        {
            ACCENT_DISABLED = 0,
            ACCENT_ENABLE_GRADIENT = 1,
            ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
            ACCENT_ENABLE_BLURBEHIND = 3,
            ACCENT_ENABLE_ACRYLICBLURBEHIND = 4,
            ACCENT_INVALID_STATE = 5
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public AccentState AccentState;
            public uint AccentFlags;
            public uint GradientColor; // 0xAABBGGRR
            public uint AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        private const int WCA_ACCENT_POLICY = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        #endregion

        public sealed class FluentPalette
        {
            public bool IsDark { get; init; }
            public Color BaseBg { get; init; }
            public Color CardBg { get; init; }
            public Color SidebarBg { get; init; }
            public Color ControlBg { get; init; }
            public Color ControlHoverBg { get; init; }
            public Color BorderColor { get; init; }
            public Color AccentColor { get; init; }
            public Color AccentTextColor { get; init; }
            public Color TextPrimary { get; init; }
            public Color TextSecondary { get; init; }
            public FontFamily UiFont { get; init; }

            public SolidColorBrush BaseBgBrush => new SolidColorBrush(BaseBg);
            public SolidColorBrush CardBgBrush => new SolidColorBrush(CardBg);
            public SolidColorBrush SidebarBgBrush => new SolidColorBrush(SidebarBg);
            public SolidColorBrush ControlBgBrush => new SolidColorBrush(ControlBg);
            public SolidColorBrush ControlHoverBgBrush => new SolidColorBrush(ControlHoverBg);
            public SolidColorBrush BorderBrush => new SolidColorBrush(BorderColor);
            public SolidColorBrush AccentBrush => new SolidColorBrush(AccentColor);
            public SolidColorBrush AccentTextBrush => new SolidColorBrush(AccentTextColor);
            public SolidColorBrush TextPrimaryBrush => new SolidColorBrush(TextPrimary);
            public SolidColorBrush TextSecondaryBrush => new SolidColorBrush(TextSecondary);
        }

        private static bool _initialized;
        private static bool _cachedSystemLightTheme = false;
        private static DateTime _lastThemeCheck = DateTime.MinValue;
        private static readonly ConditionalWeakTable<Window, RegionHookState> _regionHooks = new ConditionalWeakTable<Window, RegionHookState>();

        public static readonly FontFamily FluentFont = new FontFamily("Segoe UI Variable Text, Segoe UI Variable, Segoe UI");

        private sealed class RegionHookState
        {
            public int CornerRadius { get; set; }
            public bool IsAttached { get; set; }
        }

        public static event EventHandler ThemeChanged;

        public static bool IsDarkTheme
        {
            get
            {
                string mode = SettingsManager.ThemeMode ?? "Auto";
                if (string.Equals(mode, "Dark", StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase)) return false;
                return !_cachedSystemLightTheme;
            }
        }

        public static Color ReadWindowsAccentColor()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    if (key?.GetValue("AccentColor") is int abgr)
                    {
                        byte r = (byte)(abgr & 0xFF);
                        byte g = (byte)((abgr >> 8) & 0xFF);
                        byte b = (byte)((abgr >> 16) & 0xFF);
                        return Color.FromRgb(r, g, b);
                    }
                }
                return SystemParameters.WindowGlassColor;
            }
            catch { }
            return Color.FromRgb(0x60, 0xCD, 0xFF);
        }

        public static FluentPalette GetPalette()
        {
            bool isDark = IsDarkTheme;
            Color winAccent = ReadWindowsAccentColor();
            double lum = (0.299 * winAccent.R + 0.587 * winAccent.G + 0.114 * winAccent.B) / 255.0;
            Color accentText = lum > 0.58 ? Colors.Black : Colors.White;

            if (isDark)
            {
                return new FluentPalette
                {
                    IsDark = true,
                    BaseBg = Color.FromRgb(0x20, 0x20, 0x20),
                    CardBg = Color.FromArgb(185, 0x2B, 0x2B, 0x2B),
                    SidebarBg = Color.FromArgb(115, 0x0C, 0x0C, 0x0E),
                    ControlBg = Color.FromRgb(0x32, 0x32, 0x32),
                    ControlHoverBg = Color.FromRgb(0x3D, 0x3D, 0x3D),
                    BorderColor = Color.FromArgb(22, 255, 255, 255),
                    AccentColor = winAccent,
                    AccentTextColor = accentText,
                    TextPrimary = Color.FromRgb(0xFF, 0xFF, 0xFF),
                    TextSecondary = Color.FromRgb(0xA6, 0xA6, 0xA6),
                    UiFont = FluentFont
                };
            }

            return new FluentPalette
            {
                IsDark = false,
                BaseBg = Color.FromRgb(0xF3, 0xF3, 0xF3),
                CardBg = Color.FromArgb(215, 0xFF, 0xFF, 0xFF),
                SidebarBg = Color.FromArgb(115, 0xE6, 0xE8, 0xEC),
                ControlBg = Color.FromRgb(0xFB, 0xFB, 0xFB),
                ControlHoverBg = Color.FromRgb(0xF0, 0xF2, 0xF5),
                BorderColor = Color.FromArgb(22, 0, 0, 0),
                AccentColor = winAccent,
                AccentTextColor = accentText,
                TextPrimary = Color.FromRgb(0x1A, 0x1A, 0x1A),
                TextSecondary = Color.FromRgb(0x5E, 0x5E, 0x5E),
                UiFont = FluentFont
            };
        }

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _cachedSystemLightTheme = ReadSystemLightTheme();

            SystemEvents.UserPreferenceChanged += (s, e) =>
            {
                if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color)
                {
                    if ((DateTime.Now - _lastThemeCheck).TotalMilliseconds < 300) return;
                    _lastThemeCheck = DateTime.Now;

                    bool newLight = ReadSystemLightTheme();
                    if (newLight != _cachedSystemLightTheme)
                    {
                        _cachedSystemLightTheme = newLight;
                        Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            ThemeChanged?.Invoke(null, EventArgs.Empty);
                            RefreshAllOpenWindows();
                        }));
                    }
                }
            };
        }

        public static bool ReadSystemLightTheme()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val is int intVal) return intVal != 0;
                    }
                }
            }
            catch { }
            return false;
        }

        public static void NotifySettingsChanged()
        {
            _cachedSystemLightTheme = ReadSystemLightTheme();
            ThemeChanged?.Invoke(null, EventArgs.Empty);
            RefreshAllOpenWindows();
        }

        public static void RefreshAllOpenWindows()
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                Utility.UpdateFenceVisuals();
                foreach (Window win in Application.Current.Windows)
                {
                    if (win is NonActivatingWindow || !win.IsVisible) continue;
                    ApplyDialogThemeOnly(win);
                }
            }));
        }

        /// <summary>
        /// Computes a glass tint color from theme base (#202020 / #F3F3F3), tint color,
        /// brightness (0..100), tint strength (0..100), and opacity (0..100).
        /// </summary>
        public static Color ComputeGlassColor(Color tintColor, bool isDark, int brightness, int tintStrength, int opacity)
        {
            Color themeBase = isDark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3);

            double tintRatio = Math.Clamp(tintStrength, 0, 100) / 100.0;
            double r = themeBase.R * (1.0 - tintRatio) + tintColor.R * tintRatio;
            double g = themeBase.G * (1.0 - tintRatio) + tintColor.G * tintRatio;
            double b = themeBase.B * (1.0 - tintRatio) + tintColor.B * tintRatio;

            double brightFactor = (Math.Clamp(brightness, 0, 100) - 50) / 50.0;
            if (brightFactor > 0)
            {
                double lift = brightFactor * 0.65;
                r = r + (255 - r) * lift;
                g = g + (255 - g) * lift;
                b = b + (255 - b) * lift;
            }
            else if (brightFactor < 0)
            {
                double dim = 1.0 + brightFactor * 0.75;
                r *= dim;
                g *= dim;
                b *= dim;
            }

            byte alpha = (byte)Math.Round(Math.Clamp(opacity, 0, 100) * 2.55);
            return Color.FromArgb(
                alpha,
                (byte)Math.Clamp(Math.Round(r), 0, 255),
                (byte)Math.Clamp(Math.Round(g), 0, 255),
                (byte)Math.Clamp(Math.Round(b), 0, 255));
        }

        private static uint ToAbgrUint(Color c)
        {
            return ((uint)c.A << 24) | ((uint)c.B << 16) | ((uint)c.G << 8) | c.R;
        }

        public static void ApplyWindowGlass(Window win, Color glassColor, int cornerRadius, bool enableBlur)
        {
            if (win == null) return;

            Action apply = () =>
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd == IntPtr.Zero) return;

                int darkMode = IsDarkTheme ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

                int cornerPref = cornerRadius > 0 ? DWMWCP_ROUND : 1;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));

                AccentState state = AccentState.ACCENT_DISABLED;
                if (enableBlur && SettingsManager.EnableWin11Glass)
                {
                    state = string.Equals(SettingsManager.GlassBlurStyle, "BlurBehind", StringComparison.OrdinalIgnoreCase)
                        ? AccentState.ACCENT_ENABLE_BLURBEHIND
                        : AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND;
                }

                Color effective = glassColor;
                if (state == AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND && effective.A == 0)
                {
                    effective.A = 1;
                }

                var accent = new AccentPolicy
                {
                    AccentState = state,
                    AccentFlags = state == AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND ? 2u : 0u,
                    GradientColor = ToAbgrUint(effective),
                    AnimationId = 0
                };

                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    var data = new WindowCompositionAttributeData
                    {
                        Attribute = WCA_ACCENT_POLICY,
                        Data = ptr,
                        SizeOfData = size
                    };
                    SetWindowCompositionAttribute(hwnd, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }

                UpdateWindowRoundedRegion(win, hwnd, cornerRadius);
            };

            if (new WindowInteropHelper(win).Handle != IntPtr.Zero)
            {
                apply();
            }
            else
            {
                win.SourceInitialized += (s, e) => apply();
            }

            if (!_regionHooks.TryGetValue(win, out var hookState))
            {
                hookState = new RegionHookState { CornerRadius = cornerRadius };
                _regionHooks.Add(win, hookState);
            }
            else
            {
                hookState.CornerRadius = cornerRadius;
            }

            if (!hookState.IsAttached)
            {
                hookState.IsAttached = true;
                win.SizeChanged += (s, e) =>
                {
                    IntPtr hwnd = new WindowInteropHelper(win).Handle;
                    if (hwnd != IntPtr.Zero && _regionHooks.TryGetValue(win, out var st))
                    {
                        UpdateWindowRoundedRegion(win, hwnd, st.CornerRadius);
                    }
                };
            }
        }

        private static void UpdateWindowRoundedRegion(Window win, IntPtr hwnd, int cornerRadius)
        {
            if (cornerRadius <= 0 || win.ActualWidth <= 0 || win.ActualHeight <= 0)
            {
                SetWindowRgn(hwnd, IntPtr.Zero, true);
                return;
            }

            var dpi = VisualTreeHelper.GetDpi(win);
            int widthPx = (int)Math.Ceiling(win.ActualWidth * dpi.DpiScaleX);
            int heightPx = (int)Math.Ceiling(win.ActualHeight * dpi.DpiScaleY);
            int radiusPx = (int)Math.Round(cornerRadius * 2 * dpi.DpiScaleX);

            var rgn = CreateRoundRectRgn(0, 0, widthPx + 1, heightPx + 1, radiusPx, radiusPx);
            if (rgn != IntPtr.Zero)
            {
                if (SetWindowRgn(hwnd, rgn, true) == 0)
                {
                    DeleteObject(rgn);
                }
            }
        }

        /// <summary>
        /// Applies Windows 11 Fluent Glass (8px rounded corners, 1px #383838 border, Acrylic) to a fence window.
        /// </summary>
        public static void ApplyFenceGlass(NonActivatingWindow fence, Color baseTintColor, bool hasCustomBorder)
        {
            if (fence == null) return;
            var fenceBorder = fence.Content as Border;
            if (fenceBorder == null) return;

            var p = GetPalette();
            int cornerRadius = SettingsManager.EnableWin11Glass ? SettingsManager.GlassCornerRadius : 6;
            fenceBorder.CornerRadius = new CornerRadius(cornerRadius);

            if (!hasCustomBorder)
            {
                if (SettingsManager.EnableWin11Glass)
                {
                    fenceBorder.BorderBrush = new SolidColorBrush(p.IsDark
                        ? Color.FromRgb(0x38, 0x38, 0x38)
                        : Color.FromArgb(40, 0, 0, 0));
                    fenceBorder.BorderThickness = new Thickness(1);
                }
                else
                {
                    fenceBorder.BorderBrush = null;
                    fenceBorder.BorderThickness = new Thickness(0);
                }
            }

            if (SettingsManager.EnableWin11Glass)
            {
                int effectiveOpacity = Math.Clamp(SettingsManager.TintValue, 0, 100);
                Color glassColor = ComputeGlassColor(
                    baseTintColor,
                    p.IsDark,
                    SettingsManager.GlassBrightness,
                    SettingsManager.GlassTintStrength,
                    effectiveOpacity);

                byte wpfAlpha = (byte)Math.Round(glassColor.A * 0.35);
                fenceBorder.Background = new SolidColorBrush(Color.FromArgb(wpfAlpha, glassColor.R, glassColor.G, glassColor.B));

                Color dwmColor = Color.FromArgb((byte)Math.Max(1, (int)(glassColor.A * 0.78)), glassColor.R, glassColor.G, glassColor.B);
                ApplyWindowGlass(fence, dwmColor, cornerRadius, true);
            }
            else
            {
                fenceBorder.Background = SettingsManager.TintValue > 0
                    ? new SolidColorBrush(baseTintColor) { Opacity = SettingsManager.TintValue / 100.0 }
                    : Brushes.Transparent;
                ApplyWindowGlass(fence, Colors.Transparent, cornerRadius, false);
            }

            ApplyFluentScrollBarResource(fence, p);
            ApplyHoverResizeGripResource(fence);
        }

        private static void ApplyHoverResizeGripResource(Window win)
        {
            if (win == null || win.Resources.Contains(typeof(System.Windows.Controls.Primitives.ResizeGrip))) return;
            var gripStyle = new Style(typeof(System.Windows.Controls.Primitives.ResizeGrip));
            gripStyle.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0));
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85));
            gripStyle.Triggers.Add(hover);
            win.Resources[typeof(System.Windows.Controls.Primitives.ResizeGrip)] = gripStyle;
        }

        /// <summary>
        /// Applies Windows 11 Fluent Design (#202020 base, #2B2B2B cards, #383838 1px border, #60CDFF accent, 8px/4px corners)
        /// to any dialog or tool window.
        /// </summary>
        public static void ApplyDialogGlass(Window win, Border mainCard = null, Border headerBorder = null, int cornerRadius = 8)
        {
            if (win == null) return;

            if (mainCard == null && win.Content is Border rootBorder)
            {
                mainCard = rootBorder;
            }

            var p = GetPalette();
            win.FontFamily = FluentFont;
            win.FontSize = 14;

            Color accent = Utility.GetColorFromName(SettingsManager.SelectedColor);
            if (accent.A == 0) accent = p.AccentColor;

            int effectiveRadius = SettingsManager.EnableWin11Glass ? SettingsManager.GlassCornerRadius : cornerRadius;
            Color glassColor = ComputeGlassColor(
                accent,
                p.IsDark,
                SettingsManager.GlassBrightness,
                SettingsManager.GlassTintStrength,
                Math.Max(SettingsManager.GlassDialogOpacity, 35));

            if (SettingsManager.EnableWin11Glass)
            {
                win.Background = Brushes.Transparent;
                if (mainCard != null)
                {
                    mainCard.Margin = new Thickness(0);
                    mainCard.Effect = null; // No heavy shadows in Fluent Design
                    mainCard.CornerRadius = new CornerRadius(effectiveRadius);
                    mainCard.BorderBrush = new SolidColorBrush(p.IsDark
                        ? Color.FromRgb(0x38, 0x38, 0x38)
                        : Color.FromArgb(40, 0, 0, 0));
                    mainCard.BorderThickness = new Thickness(1);
                    mainCard.Background = new SolidColorBrush(Color.FromArgb(
                        (byte)Math.Clamp((int)(glassColor.A * 0.85), 90, 235),
                        glassColor.R,
                        glassColor.G,
                        glassColor.B));
                }

                if (headerBorder != null)
                {
                    headerBorder.CornerRadius = new CornerRadius(effectiveRadius, effectiveRadius, 0, 0);
                    headerBorder.Background = Brushes.Transparent;
                    headerBorder.BorderBrush = new SolidColorBrush(p.IsDark
                        ? Color.FromRgb(0x38, 0x38, 0x38)
                        : Color.FromArgb(25, 0, 0, 0));
                    headerBorder.BorderThickness = new Thickness(0, 0, 0, 1);
                }

                Color dwmColor = Color.FromArgb((byte)Math.Max(1, (int)glassColor.A), glassColor.R, glassColor.G, glassColor.B);
                ApplyWindowGlass(win, dwmColor, effectiveRadius, true);
            }
            else
            {
                ApplyWindowGlass(win, Colors.Transparent, 0, false);
            }

            ApplyFluentControlResources(win, p);
            ApplyDialogThemeOnly(win);
            LocalizationManager.TranslateWindow(win);
        }

        private static void ApplyFluentControlResources(Window win, FluentPalette p)
        {
            if (win == null) return;

            // Fluent Button Style (4px radius, 1px #383838 border, Segoe UI Variable 14px)
            var btnStyle = new Style(typeof(Button));
            btnStyle.Setters.Add(new Setter(Control.FontFamilyProperty, FluentFont));
            btnStyle.Setters.Add(new Setter(Control.FontSizeProperty, 14.0));
            btnStyle.Setters.Add(new Setter(Control.ForegroundProperty, p.TextPrimaryBrush));
            btnStyle.Setters.Add(new Setter(Control.BackgroundProperty, p.ControlBgBrush));
            btnStyle.Setters.Add(new Setter(Control.BorderBrushProperty, new SolidColorBrush(p.IsDark ? Color.FromRgb(0x38, 0x38, 0x38) : Color.FromArgb(30, 0, 0, 0))));
            btnStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            btnStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 6, 12, 6)));

            var btnTemplate = new ControlTemplate(typeof(Button));
            var btnBorderFactory = new FrameworkElementFactory(typeof(Border));
            btnBorderFactory.Name = "bd";
            btnBorderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            btnBorderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            btnBorderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            btnBorderFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            btnBorderFactory.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            var cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            cpFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cpFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            btnBorderFactory.AppendChild(cpFactory);
            btnTemplate.VisualTree = btnBorderFactory;

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Control.OpacityProperty, 0.9));
            btnTemplate.Triggers.Add(hoverTrigger);

            btnStyle.Setters.Add(new Setter(Control.TemplateProperty, btnTemplate));

            if (!win.Resources.Contains(typeof(Button)))
                win.Resources[typeof(Button)] = btnStyle;

            // Fluent TextBox Style (4px radius, #2B2B2B bg, 1px #383838 border)
            var tbStyle = new Style(typeof(TextBox));
            tbStyle.Setters.Add(new Setter(Control.FontFamilyProperty, FluentFont));
            tbStyle.Setters.Add(new Setter(Control.FontSizeProperty, 14.0));
            tbStyle.Setters.Add(new Setter(Control.ForegroundProperty, p.TextPrimaryBrush));
            tbStyle.Setters.Add(new Setter(Control.BackgroundProperty, p.CardBgBrush));
            tbStyle.Setters.Add(new Setter(Control.BorderBrushProperty, new SolidColorBrush(p.IsDark ? Color.FromRgb(0x38, 0x38, 0x38) : Color.FromArgb(40, 0, 0, 0))));
            tbStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            tbStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
            if (!win.Resources.Contains(typeof(TextBox)))
                win.Resources[typeof(TextBox)] = tbStyle;

            // Fluent ComboBox Style (dark/light #2B2B2B, 1px #383838, 4px radius, no white-on-white)
            var cbStyle = new Style(typeof(ComboBox));
            cbStyle.Setters.Add(new Setter(Control.FontFamilyProperty, FluentFont));
            cbStyle.Setters.Add(new Setter(Control.FontSizeProperty, 14.0));
            cbStyle.Setters.Add(new Setter(Control.ForegroundProperty, p.TextPrimaryBrush));
            cbStyle.Setters.Add(new Setter(Control.BackgroundProperty, p.ControlBgBrush));
            cbStyle.Setters.Add(new Setter(Control.BorderBrushProperty, new SolidColorBrush(p.IsDark ? Color.FromRgb(0x38, 0x38, 0x38) : Color.FromArgb(40, 0, 0, 0))));
            cbStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));

            var cbTemplate = new ControlTemplate(typeof(ComboBox));
            var cbRoot = new FrameworkElementFactory(typeof(Grid));

            var toggleBtn = new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.ToggleButton));
            toggleBtn.SetValue(FrameworkElement.FocusableProperty, false);
            toggleBtn.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new System.Windows.Data.Binding("IsDropDownOpen") { Mode = System.Windows.Data.BindingMode.TwoWay, RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            toggleBtn.SetValue(System.Windows.Controls.Primitives.ButtonBase.ClickModeProperty, ClickMode.Press);

            var toggleTemplate = new ControlTemplate(typeof(System.Windows.Controls.Primitives.ToggleButton));
            var toggleBorder = new FrameworkElementFactory(typeof(Border));
            toggleBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            toggleBorder.SetValue(Border.BackgroundProperty, p.ControlBgBrush);
            toggleBorder.SetValue(Border.BorderBrushProperty, new SolidColorBrush(p.IsDark ? Color.FromRgb(0x38, 0x38, 0x38) : Color.FromArgb(40, 0, 0, 0)));
            toggleBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            var toggleGrid = new FrameworkElementFactory(typeof(Grid));
            var col1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            col1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            var col2 = new FrameworkElementFactory(typeof(ColumnDefinition));
            col2.SetValue(ColumnDefinition.WidthProperty, new GridLength(24));
            toggleGrid.AppendChild(col1);
            toggleGrid.AppendChild(col2);
            var arrow = new FrameworkElementFactory(typeof(TextBlock));
            arrow.SetValue(TextBlock.TextProperty, "▾");
            arrow.SetValue(TextBlock.ForegroundProperty, p.TextSecondaryBrush);
            arrow.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            arrow.SetValue(Grid.ColumnProperty, 1);
            toggleGrid.AppendChild(arrow);
            toggleBorder.AppendChild(toggleGrid);
            toggleTemplate.VisualTree = toggleBorder;
            toggleBtn.SetValue(Control.TemplateProperty, toggleTemplate);

            var contentSite = new FrameworkElementFactory(typeof(ContentPresenter));
            contentSite.Name = "ContentSite";
            contentSite.SetValue(ContentPresenter.IsHitTestVisibleProperty, false);
            contentSite.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("SelectionBoxItem") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            contentSite.SetBinding(ContentPresenter.ContentTemplateProperty, new System.Windows.Data.Binding("SelectionBoxItemTemplate") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            contentSite.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 26, 0));
            contentSite.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            contentSite.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);

            var editableBox = new FrameworkElementFactory(typeof(TextBox));
            editableBox.Name = "PART_EditableTextBox";
            editableBox.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 2, 26, 2));
            editableBox.SetValue(Control.BackgroundProperty, Brushes.Transparent);
            editableBox.SetValue(Control.BorderThicknessProperty, new Thickness(0));
            editableBox.SetValue(Control.PaddingProperty, new Thickness(2, 0, 2, 0));
            editableBox.SetValue(Control.ForegroundProperty, p.TextPrimaryBrush);
            editableBox.SetValue(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, p.TextPrimaryBrush);
            editableBox.SetValue(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
            editableBox.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            editableBox.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding("Text") { Mode = System.Windows.Data.BindingMode.TwoWay, RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            editableBox.SetBinding(System.Windows.Controls.Primitives.TextBoxBase.IsReadOnlyProperty, new System.Windows.Data.Binding("IsReadOnly") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            var popup = new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.Popup));
            popup.SetValue(System.Windows.Controls.Primitives.Popup.PlacementProperty, System.Windows.Controls.Primitives.PlacementMode.Bottom);
            popup.SetBinding(System.Windows.Controls.Primitives.Popup.IsOpenProperty, new System.Windows.Data.Binding("IsDropDownOpen") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            popup.SetValue(System.Windows.Controls.Primitives.Popup.AllowsTransparencyProperty, true);
            popup.SetValue(FrameworkElement.FocusableProperty, false);
            popup.SetValue(System.Windows.Controls.Primitives.Popup.PopupAnimationProperty, System.Windows.Controls.Primitives.PopupAnimation.Slide);

            var dropBorder = new FrameworkElementFactory(typeof(Border));
            dropBorder.SetValue(Border.BackgroundProperty, new SolidColorBrush(p.IsDark ? Color.FromRgb(0x2B, 0x2B, 0x2B) : Color.FromRgb(0xFF, 0xFF, 0xFF)));
            dropBorder.SetValue(Border.BorderBrushProperty, new SolidColorBrush(p.IsDark ? Color.FromRgb(0x38, 0x38, 0x38) : Color.FromArgb(40, 0, 0, 0)));
            dropBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            dropBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            dropBorder.SetValue(Border.PaddingProperty, new Thickness(4));
            dropBorder.SetBinding(FrameworkElement.MinWidthProperty, new System.Windows.Data.Binding("ActualWidth") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            var scroll = new FrameworkElementFactory(typeof(ScrollViewer));
            var itemsPresenter = new FrameworkElementFactory(typeof(ItemsPresenter));
            scroll.AppendChild(itemsPresenter);
            dropBorder.AppendChild(scroll);
            popup.AppendChild(dropBorder);

            cbRoot.AppendChild(toggleBtn);
            cbRoot.AppendChild(contentSite);
            cbRoot.AppendChild(editableBox);
            cbRoot.AppendChild(popup);
            cbTemplate.VisualTree = cbRoot;

            var editableTrigger = new Trigger { Property = ComboBox.IsEditableProperty, Value = true };
            editableTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed, "ContentSite"));
            editableTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "PART_EditableTextBox"));
            cbTemplate.Triggers.Add(editableTrigger);

            cbStyle.Setters.Add(new Setter(Control.TemplateProperty, cbTemplate));

            var cbItemStyle = new Style(typeof(ComboBoxItem));
            cbItemStyle.Setters.Add(new Setter(Control.ForegroundProperty, p.TextPrimaryBrush));
            cbItemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            cbItemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 6, 8, 6)));
            cbStyle.Resources[typeof(ComboBoxItem)] = cbItemStyle;

            if (!win.Resources.Contains(typeof(ComboBox)))
                win.Resources[typeof(ComboBox)] = cbStyle;

            ApplyFluentScrollBarResource(win, p);
        }

        private static void ApplyFluentScrollBarResource(Window win, FluentPalette p)
        {
            if (win == null || win.Resources.Contains(typeof(System.Windows.Controls.Primitives.ScrollBar))) return;

            const string xaml = @"
<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
       xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
       TargetType=""{x:Type ScrollBar}"">
    <Setter Property=""Width"" Value=""10""/>
    <Setter Property=""Background"" Value=""Transparent""/>
    <Setter Property=""Template"">
        <Setter.Value>
            <ControlTemplate TargetType=""{x:Type ScrollBar}"">
                <Border CornerRadius=""5"" Background=""#28C8C8C8"" BorderBrush=""#2DFFFFFF"" BorderThickness=""1"" Margin=""0,2,2,2"">
                    <Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
                        <Track.Thumb>
                            <Thumb>
                                <Thumb.Template>
                                    <ControlTemplate TargetType=""{x:Type Thumb}"">
                                        <Border x:Name=""ThumbPill"" CornerRadius=""3"" Background=""#A5828287"" Margin=""2""/>
                                        <ControlTemplate.Triggers>
                                            <Trigger Property=""IsMouseOver"" Value=""True"">
                                                <Setter TargetName=""ThumbPill"" Property=""Background"" Value=""#DC5A5A5F""/>
                                            </Trigger>
                                        </ControlTemplate.Triggers>
                                    </ControlTemplate>
                                </Thumb.Template>
                            </Thumb>
                        </Track.Thumb>
                    </Track>
                </Border>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>";
            if (System.Windows.Markup.XamlReader.Parse(xaml) is Style sbStyle)
            {
                win.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = sbStyle;
            }
        }

        /// <summary>
        /// Updates foregrounds, cards (#2B2B2B), borders (#383838), and typography inside a dialog window.
        /// </summary>
        public static void ApplyDialogThemeOnly(Window win)
        {
            if (win == null || !SettingsManager.EnableWin11Glass) return;

            var p = GetPalette();
            Brush primaryFg = p.TextPrimaryBrush;
            Brush secondaryFg = p.TextSecondaryBrush;
            Brush cardBg = p.CardBgBrush;
            Brush sidebarBg = p.SidebarBgBrush;
            Brush borderBrush = new SolidColorBrush(p.IsDark ? Color.FromRgb(0x38, 0x38, 0x38) : Color.FromArgb(30, 0, 0, 0));

            if (win.Content is DependencyObject root)
            {
                AdaptVisualTree(root, p, primaryFg, secondaryFg, cardBg, sidebarBg, borderBrush);
            }
        }

        private static void AdaptVisualTree(
            DependencyObject node,
            FluentPalette p,
            Brush primaryFg,
            Brush secondaryFg,
            Brush cardBg,
            Brush sidebarBg,
            Brush borderBrush)
        {
            if (node == null) return;

            if (node is TextBlock tb)
            {
                tb.FontFamily = FluentFont;
                if (IsLightOrDarkNeutralBrush(tb.Foreground))
                {
                    tb.Foreground = IsMutedBrush(tb.Foreground) ? secondaryFg : primaryFg;
                }
            }
            else if (node is CheckBox cb)
            {
                cb.FontFamily = FluentFont;
                if (IsLightOrDarkNeutralBrush(cb.Foreground)) cb.Foreground = primaryFg;
            }
            else if (node is RadioButton rb)
            {
                rb.FontFamily = FluentFont;
                if (IsLightOrDarkNeutralBrush(rb.Foreground)) rb.Foreground = primaryFg;
            }
            else if (node is TextBox textBox)
            {
                textBox.FontFamily = FluentFont;
                textBox.Background = cardBg;
                textBox.Foreground = primaryFg;
                textBox.BorderBrush = borderBrush;
                textBox.CaretBrush = primaryFg;
            }
            else if (node is ComboBox combo)
            {
                combo.FontFamily = FluentFont;
                combo.Foreground = primaryFg;
                combo.BorderBrush = borderBrush;
            }
            else if (node is ListBox lb)
            {
                lb.FontFamily = FluentFont;
                lb.Background = cardBg;
                lb.Foreground = primaryFg;
                lb.BorderBrush = borderBrush;
            }
            else if (node is ScrollViewer sv)
            {
                if (sv.Background is SolidColorBrush svBg && IsLightNeutralSurface(svBg.Color))
                    sv.Background = Brushes.Transparent;
            }
            else if (node is GroupBox gb)
            {
                gb.FontFamily = FluentFont;
                if (IsLightOrDarkNeutralBrush(gb.Foreground)) gb.Foreground = primaryFg;
                if (gb.BorderBrush is SolidColorBrush gbBorder && IsLightNeutralSurface(gbBorder.Color))
                    gb.BorderBrush = borderBrush;
            }
            else if (node is Button btn)
            {
                if (btn.Background is SolidColorBrush btnBg && IsLightNeutralSurface(btnBg.Color))
                    btn.Background = p.ControlBgBrush;
                if (IsLightOrDarkNeutralBrush(btn.Foreground))
                    btn.Foreground = primaryFg;
                if (btn.BorderBrush is SolidColorBrush btnBorder && IsLightNeutralSurface(btnBorder.Color))
                    btn.BorderBrush = borderBrush;
            }
            else if (node is Border b && b != (b.Parent as Window)?.Content)
            {
                b.Effect = null; // Remove heavy shadows
                if (b.Background is SolidColorBrush sb && IsLightNeutralSurface(sb.Color))
                {
                    b.Background = IsSidebarSurface(sb.Color) ? sidebarBg : cardBg;
                    if (b.CornerRadius.TopLeft == 0) b.CornerRadius = new CornerRadius(8);
                    if (b.BorderBrush is SolidColorBrush bb && IsLightNeutralSurface(bb.Color))
                    {
                        b.BorderBrush = borderBrush;
                    }
                }
            }
            else if (node is Panel pnl)
            {
                if (pnl.Background is SolidColorBrush sb && IsLightNeutralSurface(sb.Color))
                {
                    pnl.Background = IsSidebarSurface(sb.Color) ? sidebarBg : Brushes.Transparent;
                }
            }

            foreach (object child in LogicalTreeHelper.GetChildren(node))
            {
                if (child is DependencyObject depChild)
                {
                    AdaptVisualTree(depChild, p, primaryFg, secondaryFg, cardBg, sidebarBg, borderBrush);
                }
            }
        }

        private static bool IsLightOrDarkNeutralBrush(Brush brush)
        {
            if (brush is not SolidColorBrush sb) return true;
            Color c = sb.Color;
            int max = Math.Max(c.R, Math.Max(c.G, c.B));
            int min = Math.Min(c.R, Math.Min(c.G, c.B));
            return (max - min) <= 35;
        }

        private static bool IsMutedBrush(Brush brush)
        {
            if (brush is not SolidColorBrush sb) return false;
            Color c = sb.Color;
            int avg = (c.R + c.G + c.B) / 3;
            return avg >= 85 && avg <= 165;
        }

        private static bool IsLightNeutralSurface(Color c)
        {
            if (c.A == 0) return false;
            int max = Math.Max(c.R, Math.Max(c.G, c.B));
            int min = Math.Min(c.R, Math.Min(c.G, c.B));
            return (max - min) <= 25 && c.R >= 225 && c.G >= 225 && c.B >= 225;
        }

        private static bool IsSidebarSurface(Color c)
        {
            int avg = (c.R + c.G + c.B) / 3;
            return avg >= 230 && avg <= 246;
        }

        /// <summary>
        /// Styles a WPF ContextMenu to match the active Windows 11 Dark/Light Fluent theme.
        /// </summary>
        public static void ApplyFluentContextMenu(ContextMenu menu)
        {
            if (menu == null) return;
            var p = GetPalette();
            Color menuBg = p.IsDark ? Color.FromRgb(0x2B, 0x2B, 0x2B) : Color.FromRgb(0xFA, 0xFA, 0xFA);
            Color menuBorder = p.IsDark ? Color.FromRgb(0x38, 0x38, 0x38) : Color.FromArgb(40, 0, 0, 0);
            Color hoverBg = p.IsDark ? Color.FromRgb(0x3A, 0x3A, 0x3A) : Color.FromRgb(0xEB, 0xEB, 0xEB);

            var cmTemplate = new ControlTemplate(typeof(ContextMenu));
            var cmBorder = new FrameworkElementFactory(typeof(Border));
            cmBorder.SetValue(Border.BackgroundProperty, new SolidColorBrush(menuBg));
            cmBorder.SetValue(Border.BorderBrushProperty, new SolidColorBrush(menuBorder));
            cmBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cmBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            cmBorder.SetValue(Border.PaddingProperty, new Thickness(4));
            var itemsPresenter = new FrameworkElementFactory(typeof(ItemsPresenter));
            cmBorder.AppendChild(itemsPresenter);
            cmTemplate.VisualTree = cmBorder;
            menu.Template = cmTemplate;
            menu.HasDropShadow = false;
            menu.Foreground = p.TextPrimaryBrush;
            menu.FontFamily = FluentFont;
            menu.FontSize = 13;

            var miTemplate = new ControlTemplate(typeof(MenuItem));
            var miBorder = new FrameworkElementFactory(typeof(Border));
            miBorder.Name = "ItemBorder";
            miBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            miBorder.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            miBorder.SetValue(Border.PaddingProperty, new Thickness(8, 6, 10, 6));

            var miGrid = new FrameworkElementFactory(typeof(Grid));
            var checkCol = new FrameworkElementFactory(typeof(ColumnDefinition));
            checkCol.SetValue(ColumnDefinition.WidthProperty, new GridLength(18));
            var headerCol = new FrameworkElementFactory(typeof(ColumnDefinition));
            headerCol.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            var arrowCol = new FrameworkElementFactory(typeof(ColumnDefinition));
            arrowCol.SetValue(ColumnDefinition.WidthProperty, new GridLength(16));
            miGrid.AppendChild(checkCol);
            miGrid.AppendChild(headerCol);
            miGrid.AppendChild(arrowCol);

            var checkGlyph = new FrameworkElementFactory(typeof(TextBlock));
            checkGlyph.Name = "CheckGlyph";
            checkGlyph.SetValue(TextBlock.TextProperty, "✓");
            checkGlyph.SetValue(Grid.ColumnProperty, 0);
            checkGlyph.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            checkGlyph.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            checkGlyph.SetValue(TextBlock.ForegroundProperty, p.AccentBrush);
            checkGlyph.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
            miGrid.AppendChild(checkGlyph);

            var headerPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
            headerPresenter.SetValue(Grid.ColumnProperty, 1);
            headerPresenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
            headerPresenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            miGrid.AppendChild(headerPresenter);

            var subArrow = new FrameworkElementFactory(typeof(TextBlock));
            subArrow.Name = "SubmenuArrow";
            subArrow.SetValue(TextBlock.TextProperty, "▸");
            subArrow.SetValue(Grid.ColumnProperty, 2);
            subArrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            subArrow.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            subArrow.SetValue(TextBlock.ForegroundProperty, p.TextSecondaryBrush);
            subArrow.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            miGrid.AppendChild(subArrow);

            var subPopup = new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.Popup));
            subPopup.Name = "PART_Popup";
            subPopup.SetValue(System.Windows.Controls.Primitives.Popup.PlacementProperty, System.Windows.Controls.Primitives.PlacementMode.Right);
            subPopup.SetValue(System.Windows.Controls.Primitives.Popup.HorizontalOffsetProperty, -2.0);
            subPopup.SetValue(System.Windows.Controls.Primitives.Popup.AllowsTransparencyProperty, true);
            subPopup.SetValue(FrameworkElement.FocusableProperty, false);
            subPopup.SetBinding(System.Windows.Controls.Primitives.Popup.IsOpenProperty,
                new System.Windows.Data.Binding("IsSubmenuOpen") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            var subBorder = new FrameworkElementFactory(typeof(Border));
            subBorder.SetValue(Border.BackgroundProperty, new SolidColorBrush(menuBg));
            subBorder.SetValue(Border.BorderBrushProperty, new SolidColorBrush(menuBorder));
            subBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            subBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            subBorder.SetValue(Border.PaddingProperty, new Thickness(4));
            var subItemsPresenter = new FrameworkElementFactory(typeof(ItemsPresenter));
            subBorder.SetValue(System.Windows.Input.KeyboardNavigation.DirectionalNavigationProperty, System.Windows.Input.KeyboardNavigationMode.Cycle);
            subBorder.AppendChild(subItemsPresenter);
            subPopup.AppendChild(subBorder);
            miGrid.AppendChild(subPopup);

            miBorder.AppendChild(miGrid);
            miTemplate.VisualTree = miBorder;

            var checkedTrigger = new Trigger { Property = MenuItem.IsCheckedProperty, Value = true };
            checkedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "CheckGlyph"));
            miTemplate.Triggers.Add(checkedTrigger);

            var hasItemsTrigger = new Trigger { Property = MenuItem.HasItemsProperty, Value = true };
            hasItemsTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "SubmenuArrow"));
            miTemplate.Triggers.Add(hasItemsTrigger);

            var hlTrigger = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
            hlTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(hoverBg), "ItemBorder"));
            miTemplate.Triggers.Add(hlTrigger);

            StyleMenuItemsRecursive(menu.Items, miTemplate, p, menuBorder);
        }

        private static void StyleMenuItemsRecursive(ItemCollection items, ControlTemplate miTemplate, FluentPalette p, Color menuBorder)
        {
            if (items == null) return;
            foreach (object item in items)
            {
                if (item is MenuItem mi)
                {
                    mi.Template = miTemplate;
                    mi.Foreground = p.TextPrimaryBrush;
                    mi.FontFamily = FluentFont;
                    mi.FontSize = 13;
                    if (mi.HasItems)
                    {
                        StyleMenuItemsRecursive(mi.Items, miTemplate, p, menuBorder);
                    }
                }
                else if (item is Separator sep)
                {
                    sep.Background = new SolidColorBrush(menuBorder);
                    sep.Margin = new Thickness(6, 3, 6, 3);
                }
            }
        }
    }
}
