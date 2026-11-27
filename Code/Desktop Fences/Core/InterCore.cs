using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Desktop_Fences
{
    // InterCore system for Desktop Fences - handles special interactive features and animations.
    public static class InterCore
    {
        #region Private Fields

        private static bool _isDanceActive = false;
        private static bool _isGravityActive = false;
        private static readonly Dictionary<StackPanel, Point> _originalIconPositions = new Dictionary<StackPanel, Point>();
        private static Window _sparkleOverlay;

        // Legendary Mode Fields
        private static readonly Dictionary<string, Storyboard> _legendaryEffects = new Dictionary<string, Storyboard>();
        private static readonly Dictionary<string, Brush> _originalBorders = new Dictionary<string, Brush>();
        private static readonly Dictionary<string, Thickness> _originalBorderThicknesses = new Dictionary<string, Thickness>();
        private static readonly Dictionary<string, Effect> _originalEffects = new Dictionary<string, Effect>();

        // --- NEW: Registry Listener Fields ---
        private static bool _isLighthouseSweepActive = false;
        private static DispatcherTimer _registryMonitor;
        private static string _lastTriggerValue;
        // ------------------------------------

        #endregion

        #region Public Methods

        // Initializes the InterCore system - call this during application startup
        public static void Initialize()
        {
            try
            {
                // --- NEW: Start Registry Listener ---
                _registryMonitor = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
                _registryMonitor.Tick += CheckRegistryTrigger;
                _registryMonitor.Start();

                LogManager.Log(LogManager.LogLevel.Info, LogManager.LogCategory.UI, "InterCore system initialized");
            }
            catch (Exception ex)
            {
                LogManager.Log(LogManager.LogLevel.Error, LogManager.LogCategory.UI, $"InterCore: Error during initialization: {ex.Message}");
            }
        }

        // Cleans up any active effects - call this during application shutdown
        public static void Cleanup()
        {
            try
            {
                _registryMonitor?.Stop(); // Stop listener
                _originalIconPositions.Clear();

                LogManager.Log(LogManager.LogLevel.Info, LogManager.LogCategory.UI, "InterCore system cleaned up");
            }
            catch (Exception ex)
            {
                LogManager.Log(LogManager.LogLevel.Error, LogManager.LogCategory.UI, $"InterCore: Error during cleanup: {ex.Message}");
            }
        }

        private static void CheckRegistryTrigger(object sender, EventArgs e)
        {
            string currentValue = RegistryHelper.CheckForTrigger();

            // 1. If registry is empty, reset memory so we can accept new commands
            if (string.IsNullOrEmpty(currentValue))
            {
                _lastTriggerValue = null;
                return;
            }

            // 2. Debounce: If exactly the same string as last time, ignore it
            if (currentValue == _lastTriggerValue)
                return;

            _lastTriggerValue = currentValue; // Mark as processed

            // --- THE FIX IS HERE ---
            // You are sending "CMD_DRAW|{GUID}", so strict "==" will FAIL.
            // You MUST use .StartsWith to detect the command portion.
            if (currentValue.StartsWith("CMD_DRAW"))
            {
                // Correct Command -> Trigger Draw Mode
                Application.Current.Dispatcher.Invoke(() => FenceManager.StartDrawMode());
                LogManager.Log(LogManager.LogLevel.Info, LogManager.LogCategory.General, $"Remote Command Received: Draw Mode ({currentValue})");
            }
            else
            {
                // Timestamp or Unknown -> Trigger Wake Up (Blockage)
                Application.Current.Dispatcher.InvokeAsync(async () =>
                {
                    if (FenceManager._areFencesAutoHidden)
                    {
                        FenceManager.WakeUpFences();

                        // --- BUG FIX: The Animation Race Condition ---
                        // We must wait for the WakeUp fade-in to finish completely before 
                        // the sweep samples the window opacity. Otherwise, it captures Opacity=0 
                        // and permanently hides them after the sweep completes.
                        await System.Threading.Tasks.Task.Delay(600);
                    }

                    ActivateLighthouseSweep();
                });

                LogManager.Log(LogManager.LogLevel.Info, LogManager.LogCategory.General, $"Remote Trigger Received: Wake Up ({currentValue})");
            }

            // 3. Cleanup registry immediately
            RegistryHelper.DeleteTrigger();
        }

        // Processes fence title changes for special triggers (e.g. "limbo666")
        public static string ProcessTitleChange(dynamic fence, string newTitle, string originalTitle)
        {
            return newTitle;
        }

        #region Legendary Mode (Nikos)

        public static void ActivateLighthouseSweep()
        {
            if (_isLighthouseSweepActive)
            {
                LogManager.Log(LogManager.LogLevel.Debug, LogManager.LogCategory.UI,
                    "InterCore: Lighthouse sweep already active, skipping");
                return;
            }

            _isLighthouseSweepActive = true;

            try
            {
                LogManager.Log(LogManager.LogLevel.Info, LogManager.LogCategory.UI,
                    "InterCore: Lighthouse Sweep effect activated - another instance detected!");

                // Get all visible fence windows
                var allFences = Application.Current.Windows.OfType<NonActivatingWindow>()
                    .Where(w => w.Visibility == Visibility.Visible)
                    .OrderBy(w => w.Left)
                    .ToList();

                if (allFences.Count == 0)
                {
                    LogManager.Log(LogManager.LogLevel.Warn, LogManager.LogCategory.UI,
                        "InterCore: No visible fences found for Lighthouse Sweep");
                    _isLighthouseSweepActive = false;
                    return;
                }

                // Store original opacities
                var originalOpacities = new Dictionary<NonActivatingWindow, double>();
                foreach (var fence in allFences)
                {
                    originalOpacities[fence] = fence.Opacity;

                    // If fence has high tint (low opacity), fade it to 0.4
                    if (fence.Opacity > 0.4)
                    {
                        var fadeOut = new DoubleAnimation
                        {
                            To = 0.4,
                            Duration = TimeSpan.FromMilliseconds(400),
                            FillBehavior = FillBehavior.HoldEnd
                        };
                        fence.BeginAnimation(UIElement.OpacityProperty, fadeOut);
                    }
                }
                PlaySweepSound();

                // Create wave effect across fences
                for (int i = 0; i < allFences.Count; i++)
                {
                    var fence = allFences[i];
                    int delay = i * 150;

                    var delayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delay) };
                    delayTimer.Tick += (s, e) =>
                    {
                        ApplyLighthouseGlowToFence(fence);
                        ((DispatcherTimer)s).Stop();
                    };
                    delayTimer.Start();
                }

                // Restore original opacities with fade-in
                var restoreTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                restoreTimer.Tick += (s, e) =>
                {
                    try
                    {
                        foreach (var fence in allFences)
                        {
                            if (originalOpacities.ContainsKey(fence))
                            {
                                var fadeIn = new DoubleAnimation
                                {
                                    To = originalOpacities[fence],
                                    Duration = TimeSpan.FromMilliseconds(400),
                                    FillBehavior = FillBehavior.HoldEnd
                                };
                                fence.BeginAnimation(UIElement.OpacityProperty, fadeIn);
                            }
                        }

                        _isLighthouseSweepActive = false;
                        restoreTimer.Stop();
                    }
                    catch (Exception ex)
                    {
                        LogManager.Log(LogManager.LogLevel.Error, LogManager.LogCategory.UI,
                            $"InterCore: Error restoring opacities: {ex.Message}");
                        _isLighthouseSweepActive = false;
                    }
                };
                restoreTimer.Start();
            }
            catch (Exception ex)
            {
                LogManager.Log(LogManager.LogLevel.Error, LogManager.LogCategory.UI,
                    $"InterCore: Error in Lighthouse Sweep activation: {ex.Message}");
                _isLighthouseSweepActive = false;
            }
        }

        private static void ApplyLighthouseGlowToFence(NonActivatingWindow fence)
        {
            try
            {
                var lighthouseGlow = new DropShadowEffect
                {
                    Color = Color.FromRgb(255, 215, 0), // Gold color
                    BlurRadius = 25,
                    ShadowDepth = 0,
                    Opacity = 0
                };

                var originalEffect = fence.Effect;
                fence.Effect = lighthouseGlow;

                var pulseAnimation = new DoubleAnimation
                {
                    From = 0,
                    To = 0.9,
                    Duration = TimeSpan.FromMilliseconds(200),
                    AutoReverse = true,
                    RepeatBehavior = new RepeatBehavior(3)
                };

                pulseAnimation.Completed += (s, e) =>
                {
                    try
                    {
                        fence.Effect = originalEffect;
                    }
                    catch { }
                };

                lighthouseGlow.BeginAnimation(DropShadowEffect.OpacityProperty, pulseAnimation);
            }
            catch (Exception ex)
            {
                LogManager.Log(LogManager.LogLevel.Error, LogManager.LogCategory.UI,
                    $"InterCore: Error applying lighthouse glow to fence '{fence?.Title}': {ex.Message}");
            }
        }

        #endregion

        #region Private Methods - Epic Fireworks (limbo666)


        private static void PlaySweepSound()
        {
            if (SettingsManager.EnableSounds == false) return;
            try
            {
                using (Stream soundStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Desktop_Fences.Resources.sweep-sound-effect-240243.wav"))
                {
                    if (soundStream != null)
                    {
                        using (SoundPlayer player = new SoundPlayer(soundStream)) { player.Play(); }
                    }
                }
            }
            catch (Exception ex)
            {
                LogManager.Log(LogManager.LogLevel.Error, LogManager.LogCategory.UI, $"Error playing sound: {ex.Message}");
            }
        }
        #endregion
        #endregion
    }
}
