using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices; // Added for DeleteObject
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.VisualStyles;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging; // Added for ImageSource
using IWshRuntimeLibrary;

namespace Desktop_Fences
{
    public static class Utility
    {

        public static Effect CreateIconEffect(IconVisibilityEffect effectType, string fenceColor = null)
        {
            switch (effectType)
            {
                case IconVisibilityEffect.Glow:
                    return new DropShadowEffect
                    {
                        Color = Colors.White,
                        Direction = 0,
                        ShadowDepth = 0,
                        BlurRadius = 8,
                        Opacity = 0.6
                    };

                case IconVisibilityEffect.Shadow:
                    return new DropShadowEffect
                    {
                        Color = Colors.Black,
                        Direction = 315,
                        ShadowDepth = 3,
                        BlurRadius = 5,
                        Opacity = 0.7
                    };

                case IconVisibilityEffect.Outline:
                    return new DropShadowEffect
                    {
                        Color = Colors.White,
                        Direction = 0,
                        ShadowDepth = 0,
                        BlurRadius = 2,
                        Opacity = 0.8
                    };

                case IconVisibilityEffect.StrongShadow:
                    return new DropShadowEffect
                    {
                        Color = Colors.Black,
                        Direction = 315,
                        ShadowDepth = 5,
                        BlurRadius = 10,
                        Opacity = 0.9
                    };

                case IconVisibilityEffect.ColoredGlow:
                    var glowColor = string.IsNullOrEmpty(fenceColor)
                        ? Colors.White
                        : GetColorFromName(fenceColor);
                    return new DropShadowEffect
                    {
                        Color = glowColor,
                        Direction = 0,
                        ShadowDepth = 0,
                        BlurRadius = 6,
                        Opacity = 0.5
                    };

                //case IconVisibilityEffect.AngelGlow:
                //    // This would require a different approach with Border/Ellipse
                //    //  return null; // Handle separately if needed
                //    // Brighten effect - makes icons appear brighter/more visible
                //    return new System.Windows.Media.Effects.DropShadowEffect
                //    {
                //        Color = System.Windows.Media.Colors.Blue,
                //        Direction = 0,
                //        ShadowDepth = 0,
                //        BlurRadius = 36,
                //        Opacity = 1.0
                //    };
                case Desktop_Fences.IconVisibilityEffect.AngelGlow:
                    return new System.Windows.Media.Effects.DropShadowEffect
                    {
                        Color = System.Windows.Media.Colors.Snow,
                        Direction = 0,
                        ShadowDepth = 0,
                        BlurRadius = 5,
                        Opacity = 1.0
                    };



                case IconVisibilityEffect.None:
                default:
                    return null;
            }
        }

        // TABS FEATURE: Generate tab color scheme based on fence color
        public static (Color activeTab, Color inactiveTab, Color hoverTab, Color borderColor) GenerateTabColorScheme(string fenceColorName)
        {
            var baseColor = GetColorFromName(fenceColorName);

            // Convert to HSV for better color manipulation
            var hsv = RgbToHsv(baseColor);

            Color activeTab, inactiveTab, hoverTab, borderColor;

            // Handle special cases for very light or very dark colors
            if (hsv.Value < 0.3) // Very dark colors
            {
                // For dark colors, brighten significantly for active tab
                activeTab = HsvToRgb(hsv.Hue, hsv.Saturation * 0.8, Math.Min(hsv.Value + 0.4, 1.0));
                inactiveTab = HsvToRgb(hsv.Hue, hsv.Saturation * 0.3, Math.Min(hsv.Value + 0.6, 0.9));
                hoverTab = HsvToRgb(hsv.Hue, hsv.Saturation * 0.5, Math.Min(hsv.Value + 0.5, 0.95));
                borderColor = HsvToRgb(hsv.Hue, hsv.Saturation * 0.6, Math.Min(hsv.Value + 0.3, 0.8));
            }
            else if (hsv.Value > 0.8 && hsv.Saturation < 0.3) // Very light colors (like White, Beige)
            {
                // For light colors, use deeper variations
                activeTab = HsvToRgb(hsv.Hue, Math.Min(hsv.Saturation + 0.3, 0.6), hsv.Value * 0.7);
                inactiveTab = HsvToRgb(hsv.Hue, Math.Min(hsv.Saturation + 0.1, 0.2), hsv.Value * 0.95);
                hoverTab = HsvToRgb(hsv.Hue, Math.Min(hsv.Saturation + 0.2, 0.4), hsv.Value * 0.8);
                borderColor = HsvToRgb(hsv.Hue, Math.Min(hsv.Saturation + 0.4, 0.7), hsv.Value * 0.6);
            }
            else // Normal colors
            {
                // Active tab: slightly brighter and more saturated
                activeTab = HsvToRgb(hsv.Hue, Math.Min(hsv.Saturation + 0.1, 1.0), Math.Min(hsv.Value + 0.2, 1.0));

                // Inactive tab: much lighter and less saturated
                inactiveTab = HsvToRgb(hsv.Hue, hsv.Saturation * 0.3, Math.Min(hsv.Value + 0.4, 0.95));

                // Hover tab: between active and inactive
                hoverTab = HsvToRgb(hsv.Hue, hsv.Saturation * 0.7, Math.Min(hsv.Value + 0.3, 0.9));

                // Border: slightly darker than active
                borderColor = HsvToRgb(hsv.Hue, Math.Min(hsv.Saturation + 0.2, 1.0), hsv.Value * 0.8);
            }

            return (activeTab, inactiveTab, hoverTab, borderColor);
        }

        // Helper method to convert RGB to HSV
        private static (double Hue, double Saturation, double Value) RgbToHsv(Color color)
        {
            double r = color.R / 255.0;
            double g = color.G / 255.0;
            double b = color.B / 255.0;

            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;

            double hue = 0;
            if (delta != 0)
            {
                if (max == r) hue = ((g - b) / delta) % 6;
                else if (max == g) hue = (b - r) / delta + 2;
                else hue = (r - g) / delta + 4;
                hue *= 60;
                if (hue < 0) hue += 360;
            }

            double saturation = max == 0 ? 0 : delta / max;
            double value = max;

            return (hue, saturation, value);
        }

        // Helper method to convert HSV to RGB
        private static Color HsvToRgb(double hue, double saturation, double value)
        {
            double c = value * saturation;
            double x = c * (1 - Math.Abs((hue / 60) % 2 - 1));
            double m = value - c;

            double r, g, b;

            if (hue >= 0 && hue < 60) { r = c; g = x; b = 0; }
            else if (hue >= 60 && hue < 120) { r = x; g = c; b = 0; }
            else if (hue >= 120 && hue < 180) { r = 0; g = c; b = x; }
            else if (hue >= 180 && hue < 240) { r = 0; g = x; b = c; }
            else if (hue >= 240 && hue < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }

            return Color.FromRgb(
                (byte)Math.Round((r + m) * 255),
                (byte)Math.Round((g + m) * 255),
                (byte)Math.Round((b + m) * 255)
            );
        }

        public static void ApplyTintAndColorToFence(Window fence, string colorName = null)
        {
            var fenceControl = fence.Content as Border; // Matches your structure
            if (fenceControl == null) return;

            string effectiveColor = colorName ?? SettingsManager.SelectedColor; // Fallback to global

            LogManager.Log(LogManager.LogLevel.Debug, LogManager.LogCategory.Settings,
                $"ApplyTintAndColorToFence: TintValue={SettingsManager.TintValue}, Color={effectiveColor}, Opacity={SettingsManager.TintValue / 100.0}");

            // Use Win11 Glass or classic TintValue from SettingsManager
            Color baseColor = GetColorFromName(effectiveColor);
            if (fence is NonActivatingWindow nonActivatingFence)
            {
                bool hasCustomBorder = string.Equals(fenceControl.Tag?.ToString(), "CustomBorder", StringComparison.Ordinal);
                Win11ThemeManager.ApplyFenceGlass(nonActivatingFence, baseColor, hasCustomBorder);
            }
            else
            {
                fenceControl.Background = SettingsManager.TintValue > 0
                    ? new SolidColorBrush(baseColor) { Opacity = SettingsManager.TintValue / 100.0 }
                    : Brushes.Transparent;
            }

            // TABS FEATURE: Refresh tab colors when fence color changes
            if (fence is NonActivatingWindow fenceWindow)
            {
                FenceManager.RefreshTabColors(fenceWindow, effectiveColor);
            }
        }


        public static Color GetColorFromName(string colorName)
        {
            // --- CHAMELEON MODE HOOK ---
            // If Chameleon is enabled and this fence is using the global default color
            if (SettingsManager.EnableChameleonMode && (string.IsNullOrEmpty(colorName) || colorName == SettingsManager.SelectedColor || colorName == "Default"))
            {
                return WallpaperColorManager.CurrentWallpaperColor;
            }

            return colorName switch
            {

                "Red" => (Color)ColorConverter.ConvertFromString("#9E052E"),
                "Green" => (Color)ColorConverter.ConvertFromString("#06491A"),
                "Teal" => (Color)ColorConverter.ConvertFromString("#008080"),
                "Blue" => (Color)ColorConverter.ConvertFromString("#012162"),
                "Bismark" => (Color)ColorConverter.ConvertFromString("#49697E"),
                "White" => (Color)ColorConverter.ConvertFromString("#F1F1F6"),
                "Beige" => (Color)ColorConverter.ConvertFromString("#C8AD7E"),
                "Gray" => (Color)ColorConverter.ConvertFromString("#6E6E6E"),
                "Black" => (Color)ColorConverter.ConvertFromString("#0b0b0c"),
                "Purple" => (Color)ColorConverter.ConvertFromString("#3a0b50"),
                "Fuchsia" => (Color)ColorConverter.ConvertFromString("#5F093d"),
                "Yellow" => (Color)ColorConverter.ConvertFromString("#C1C708"),
                "Orange" => (Color)ColorConverter.ConvertFromString("#B75433"),
                _ => Colors.Transparent,
                // "Red" => (Color)ColorConverter.ConvertFromString("#c10338"),
                // "Green" => (Color)ColorConverter.ConvertFromString("#005618"),
                // "Blue" => (Color)ColorConverter.ConvertFromString("#012162"),
                //  "White" => (Color)ColorConverter.ConvertFromString("#fdfdff"),
                //  "Gray" => (Color)ColorConverter.ConvertFromString("#3d3d3f"),
                //  "Black" => (Color)ColorConverter.ConvertFromString("#0b0b0c"),
                // "Purple" => (Color)ColorConverter.ConvertFromString("#3a0b50"),
                //  "Yellow" => (Color)ColorConverter.ConvertFromString("#d8da1f"),
                //  _ => Colors.Transparent, 
            };
        }


        public static string GetMenuSymbol()
        {
            string[] menuSymbols = { "♥", "☰", "≣", "𓃑" };
            int menuIdx = SettingsManager.MenuIcon;
            if (menuIdx < 0 || menuIdx >= menuSymbols.Length) menuIdx = 0;
            return menuSymbols[menuIdx];
        }

        public static string GetLockSymbol(bool isLocked)
        {
            string[] lockSymbols = { "🛡️", "🔑", "🔐", "🔒" };
            int lockIdx = SettingsManager.LockIcon;
            if (lockIdx < 0 || lockIdx >= lockSymbols.Length) lockIdx = 0;
            return isLocked ? lockSymbols[lockIdx] : (lockIdx == 3 ? "🔓" : lockSymbols[lockIdx]);
        }

        public static DockPanel FindFenceDockPanel(Window win)
        {
            var border = win?.Content as Border;
            if (border == null) return null;
            if (border.Child is DockPanel dp) return dp;
            if (border.Child is Grid grid) return grid.Children.OfType<DockPanel>().FirstOrDefault();
            return null;
        }

        public static System.Windows.Controls.Image FindIconImage(StackPanel sp)
        {
            if (sp == null) return null;
            var directImg = sp.Children.OfType<System.Windows.Controls.Image>().FirstOrDefault();
            if (directImg != null) return directImg;
            foreach (var grid in sp.Children.OfType<Grid>())
            {
                var nested = grid.Children.OfType<System.Windows.Controls.Image>().FirstOrDefault();
                if (nested != null) return nested;
            }
            return null;
        }

        public static BitmapSource ConvertToGrayscalePreservingAlpha(BitmapSource source)
        {
            if (source == null) return null;
            var bgra = source.Format == PixelFormats.Bgra32
                ? source
                : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);

            int width = bgra.PixelWidth;
            int height = bgra.PixelHeight;
            int stride = width * 4;
            byte[] pixels = new byte[height * stride];
            bgra.CopyPixels(pixels, stride, 0);

            for (int i = 0; i < pixels.Length; i += 4)
            {
                byte gray = (byte)(0.114 * pixels[i] + 0.587 * pixels[i + 1] + 0.299 * pixels[i + 2]);
                pixels[i] = gray;
                pixels[i + 1] = gray;
                pixels[i + 2] = gray;
                // Keep pixels[i + 3] alpha channel intact!
            }

            var wb = BitmapSource.Create(width, height, bgra.DpiX, bgra.DpiY, PixelFormats.Bgra32, null, pixels, stride);
            if (wb.CanFreeze && !wb.IsFrozen) wb.Freeze();
            return wb;
        }

        public static double TryParseDoubleInvariant(object value, double fallback = 0)
        {
            if (value == null) return fallback;
            if (value is double d) return d;
            if (value is int i) return i;
            if (value is long l) return l;
            if (double.TryParse(value.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double parsed))
                return parsed;
            if (double.TryParse(value.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.CurrentCulture, out double currentParsed))
                return currentParsed;
            return fallback;
        }

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT_API pt, uint dwFlags);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT_API { public int X; public int Y; }

        public static double GetMonitorDpiScale(System.Drawing.Point physicalPt)
        {
            try
            {
                IntPtr hMon = MonitorFromPoint(new POINT_API { X = physicalPt.X, Y = physicalPt.Y }, 2);
                if (hMon != IntPtr.Zero && GetDpiForMonitor(hMon, 0, out uint dpiX, out _) == 0 && dpiX > 0)
                {
                    return dpiX / 96.0;
                }
            }
            catch { }
            try
            {
                using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                    return g.DpiX / 96.0;
            }
            catch { return 1.0; }
        }

        public static Point PhysicalToDip(System.Drawing.Point physicalPt)
        {
            double scale = GetMonitorDpiScale(physicalPt);
            return new Point(physicalPt.X / scale, physicalPt.Y / scale);
        }

        public static void UpdateFenceVisuals()
        {
            if (System.Windows.Application.Current == null) return;

            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                string menuSymbol = GetMenuSymbol();

                // Get Data List Once
                var allFences = FenceManager.GetFenceData();

                // 2. Iterate All Open Fences
                foreach (var win in System.Windows.Application.Current.Windows.OfType<NonActivatingWindow>())
                {
                    string fenceId = win.Tag?.ToString();
                    if (string.IsNullOrEmpty(fenceId)) continue;

                    // --- FIX START: Robust Data Lookup ---
                    // Explicitly find the fence data without relying on risky dynamic LINQ
                    dynamic fenceData = null;
                    foreach (var f in allFences)
                    {
                        string id = null;
                        // Handle JObject (Loaded from JSON)
                        if (f is Newtonsoft.Json.Linq.JObject j)
                            id = j["Id"]?.ToString();
                        // Handle Anonymous/Expando (Newly Created)
                        else
                        {
                            try { id = f.GetType().GetProperty("Id")?.GetValue(f)?.ToString(); } catch { }
                            if (id == null) try { id = f.Id?.ToString(); } catch { }
                        }

                        if (string.Equals(id, fenceId, StringComparison.OrdinalIgnoreCase))
                        {
                            fenceData = f;
                            break;
                        }
                    }

                    // Determine Color
                    string colorToApply = SettingsManager.SelectedColor; // Default to Global

                    if (fenceData != null)
                    {
                        string customColor = null;
                        // Robust CustomColor Extraction
                        if (fenceData is Newtonsoft.Json.Linq.JObject jObj)
                            customColor = jObj["CustomColor"]?.ToString();
                        else
                        {
                            try { customColor = fenceData.CustomColor?.ToString(); } catch { }
                            if (customColor == null) try { customColor = fenceData.GetType().GetProperty("CustomColor")?.GetValue(fenceData)?.ToString(); } catch { }
                        }

                        // If valid custom color, override global
                        if (!string.IsNullOrEmpty(customColor) && customColor != "Default")
                        {
                            colorToApply = customColor;
                        }
                    }
                    // --- FIX END ---

                    // 3. Apply Visuals
                    ApplyTintAndColorToFence(win, colorToApply);

                    // 4. Update Icons (Using Named FindChild for safety)
                    var menuIcon = FindChild<TextBlock>(win, "FenceMenuIcon");
                    if (menuIcon != null)
                    {
                        menuIcon.Text = menuSymbol;
                    }

                    var lockIcon = FindChild<TextBlock>(win, "FenceLockIcon");
                    if (lockIcon != null)
                    {
                        bool isLocked = false;
                        if (fenceData != null)
                        {
                            string lockedStr = null;
                            if (fenceData is Newtonsoft.Json.Linq.JObject j) lockedStr = j["IsLocked"]?.ToString();
                            else try { lockedStr = fenceData.IsLocked?.ToString(); } catch { }
                            isLocked = lockedStr?.ToLower() == "true";
                        }
                        lockIcon.Text = GetLockSymbol(isLocked);
                        lockIcon.Foreground = isLocked ? System.Windows.Media.Brushes.Red : System.Windows.Media.Brushes.White;
                    }

                    // 5. Update Note Text Contrast (if applicable)
                    try
                    {
                        string type = null;
                        if (fenceData is Newtonsoft.Json.Linq.JObject j) type = j["ItemsType"]?.ToString();
                        else try { type = fenceData.ItemsType?.ToString(); } catch { }

                        if (type == "Note" && fenceData != null)
                        {
                            var dockPanel = FindFenceDockPanel(win);
                            var noteTextBox = dockPanel?.Children.OfType<TextBox>().FirstOrDefault();

                            if (noteTextBox != null)
                            {
                                NoteFenceManager.RefreshNoteVisuals(fenceData, noteTextBox);
                            }
                        }
                    }
                    catch { }
                }
            });
        }




        // Helper to find named elements easily
        private static T FindChild<T>(DependencyObject parent, string childName) where T : DependencyObject
        {
            if (parent == null) return null;

            int childrenCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childrenCount; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild && (child as FrameworkElement)?.Name == childName)
                {
                    return typedChild;
                }

                var result = FindChild<T>(child, childName);
                if (result != null) return result;
            }
            return null;
        }



        public static bool IsExecutableFile(string filePath)
        {
            string[] executableExtensions = { ".exe", ".bat", ".cmd", ".vbs", ".ps1", ".hta", ".msi" };
            if (Path.GetExtension(filePath).ToLower() == ".lnk")
            {
                try
                {
                    WshShell shell = new WshShell();
                    IWshShortcut shortcut = (IWshShortcut)shell.CreateShortcut(filePath);
                    filePath = shortcut.TargetPath;
                }
                catch
                {
                    return false;
                }
            }
            string extension = Path.GetExtension(filePath).ToLower();
            return executableExtensions.Contains(extension);
        }

        public static string GetShortcutTarget(string filePath)
        {
            if (Path.GetExtension(filePath).ToLower() == ".lnk")
            {
                try
                {
                    WshShell shell = new WshShell();
                    IWshShortcut shortcut = (IWshShortcut)shell.CreateShortcut(filePath);
                    return shortcut.TargetPath;
                }
                catch
                {
                    return null;
                }
            }
            return filePath;
        }
        public static string GetShortcutArguments(string filePath)
        {
            if (System.IO.Path.GetExtension(filePath).ToLower() == ".lnk")
            {
                try
                {
                    WshShell shell = new WshShell();
                    IWshShortcut shortcut = (IWshShortcut)shell.CreateShortcut(filePath);
                    return shortcut.Arguments;
                }
                catch
                {
                    return null;
                }
            }
            return null;
        }

        public static System.Drawing.Image LoadImageFromResources(string resourcePath)
        {
            var assembly = System.Reflection.Assembly.GetExecutingAssembly();
            using (var stream = assembly.GetManifestResourceStream(resourcePath))
            {
                if (stream == null)
                {
                    throw new FileNotFoundException($"Resource '{resourcePath}' not found.");
                }
                return System.Drawing.Image.FromStream(stream);
            }
        }
        /// <summary>
        /// Converts a System.Drawing.Icon to a WPF ImageSource.
        /// </summary>
        /// <param name="icon">The icon to convert.</param>
        /// <returns>An ImageSource usable in WPF.</returns>
        public static System.Windows.Media.ImageSource ToImageSource(this System.Drawing.Icon icon)
        {
            using (var bitmap = icon.ToBitmap())
            {
                var hBitmap = bitmap.GetHbitmap();
                try
                {
                    return System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        IntPtr.Zero,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                }
                finally
                {
                    DeleteObject(hBitmap); // Clean up the HBITMAP handle
                }
            }
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        /// <summary>
        /// Writes text to a file atomically via a temporary sibling file and overwrite move.
        /// </summary>
        public static void WriteAllTextAtomic(string filePath, string content)
        {
            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = filePath + ".tmp";
            try
            {
                System.IO.File.WriteAllText(tempPath, content);
                System.IO.File.Move(tempPath, filePath, overwrite: true);
            }
            catch
            {
                try
                {
                    if (System.IO.File.Exists(tempPath)) System.IO.File.Delete(tempPath);
                }
                catch { }
                throw;
            }
        }

        // --- NEW: Native Shell API for robust icon extraction ---
        // --- UPDATED: Strict Unicode Shell API ---
    
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        private const uint SHGFI_ICON = 0x100;
        private const uint SHGFI_LARGEICON = 0x0;    // 32x32
        private const uint SHGFI_SMALLICON = 0x1;    // 16x16
        private const uint SHGFI_USEFILEATTRIBUTES = 0x10;
        private const uint SHGFI_LINKOVERLAY = 0x000008000; // Show shortcut overlay? Optional.

        public static ImageSource GetShellIcon(string path, bool isFolder)
        {
            try
            {
                // 1. PATH CORRECTION (resolve against active profile directory first)
                if (!System.IO.Path.IsPathRooted(path))
                {
                    string profilePath = ProfileManager.GetProfileFilePath(path);
                    if (System.IO.File.Exists(profilePath) || System.IO.Directory.Exists(profilePath))
                    {
                        path = profilePath;
                    }
                    else
                    {
                        string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                        string checkPath = System.IO.Path.Combine(exeDir, path);
                        if (System.IO.File.Exists(checkPath) || System.IO.Directory.Exists(checkPath))
                            path = checkPath;
                    }
                }

                SHFILEINFO shinfo = new SHFILEINFO();

                // 2. FLAG SELECTION
                // Critical: Do NOT use SHGFI_USEFILEATTRIBUTES for .lnk files. 
                // We want the Shell to read the file contents (the shortcut target), not just the file extension.
                uint flags = SHGFI_ICON | SHGFI_LARGEICON;

                // 3. SPECIAL HANDLING FOR UWP SHORTCUTS
                // If it is a shortcut, we force the shell to resolve it.
                if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    // Passing 0 as attributes forces shell to access the file
                    SHGetFileInfo(path, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);
                }
                else if (isFolder)
                {
                    // FIX: Remove SHGFI_USEFILEATTRIBUTES to force Shell to read desktop.ini for custom icons.
                    // We pass 0 for attributes so the Shell accesses the disk.
                    SHGetFileInfo(path, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);
                }
                //else if (isFolder)
                //{
                //    // Optimization: For real folders, use attributes to avoid disk spin-up
                //    flags |= SHGFI_USEFILEATTRIBUTES;
                //    SHGetFileInfo(path, 0x00000010, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);
                //}
                else
                {
                    // Standard files
                    SHGetFileInfo(path, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);
                }

                if (shinfo.hIcon == IntPtr.Zero) return null;

                try
                {
                    var img = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                        shinfo.hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    img.Freeze();
                    return img;
                }
                finally
                {
                    DestroyIcon(shinfo.hIcon);
                }
            }
            catch (Exception ex)
            {
                LogManager.Log(LogManager.LogLevel.Error, LogManager.LogCategory.IconHandling, $"GetShellIcon failed for {path}: {ex.Message}");
                return null;
            }
        }


        /// <summary>
        /// Checks if a shortcut points to the virtual "Applications" folder (Store App).
        /// Inspects binary data for FOLDERID_AppsFolder GUID or shell:AppsFolder target.
        /// </summary>
        public static bool IsStoreAppShortcut(string lnkPath)
        {
            try
            {
                if (!System.IO.File.Exists(lnkPath)) return false;

                // Read up to 4096 bytes of the .lnk binary header/link info
                byte[] buffer = new byte[4096];
                int bytesRead;
                using (var fs = new System.IO.FileStream(lnkPath, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite))
                {
                    bytesRead = fs.Read(buffer, 0, buffer.Length);
                }

                if (bytesRead == 0) return false;

                ReadOnlySpan<byte> data = buffer.AsSpan(0, bytesRead);

                // FOLDERID_AppsFolder {1E87508D-89C2-42F0-8A7E-645A0F50CA58} in little-endian byte order
                ReadOnlySpan<byte> appsFolderGuid = new byte[]
                {
                    0x8D, 0x50, 0x87, 0x1E, 0xC2, 0x89, 0xF0, 0x42,
                    0x8A, 0x7E, 0x64, 0x5A, 0x0F, 0x50, 0xCA, 0x58
                };

                if (data.IndexOf(appsFolderGuid) >= 0) return true;

                string asciiData = System.Text.Encoding.ASCII.GetString(buffer, 0, bytesRead);
                if (asciiData.IndexOf("shell:AppsFolder", StringComparison.OrdinalIgnoreCase) >= 0) return true;

                string utf16Data = System.Text.Encoding.Unicode.GetString(buffer, 0, bytesRead - (bytesRead % 2));
                return utf16Data.IndexOf("shell:AppsFolder", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch (Exception ex)
            {
                LogManager.Log(LogManager.LogLevel.Error, LogManager.LogCategory.IconHandling, $"Binary check failed for {lnkPath}: {ex.Message}");
                return false;
            }
        }


    }

       
    }





