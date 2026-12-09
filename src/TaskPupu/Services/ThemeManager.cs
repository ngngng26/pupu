using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using TaskPupu.Core.Models;

namespace TaskPupu.Services
{
    public static class ThemeManager
    {
        private static ThemeMode _mode = ThemeMode.Auto;
        private static bool _systemEventsHooked;

        public static bool IsDark { get; private set; }

        public static event EventHandler ThemeChanged;

        public static void Apply(ThemeMode mode)
        {
            _mode = mode;
            HookSystemEvents();
            var dark = mode == ThemeMode.Dark || (mode == ThemeMode.Auto && IsSystemDark());
            IsDark = dark;
            var app = Application.Current;
            if (app != null)
            {
                var colors = new ResourceDictionary
                {
                    Source = new Uri(dark ? "Themes/Dark.xaml" : "Themes/Light.xaml", UriKind.Relative)
                };
                var shared = new ResourceDictionary
                {
                    Source = new Uri("Themes/Shared.xaml", UriKind.Relative)
                };

                app.Resources.MergedDictionaries.Clear();
                app.Resources.MergedDictionaries.Add(colors);
                app.Resources.MergedDictionaries.Add(shared);
                app.Resources["IsDarkTheme"] = dark;
            }

            ThemeChanged?.Invoke(null, EventArgs.Empty);
        }

        public static bool IsSystemDark()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                           @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var value = key?.GetValue("AppsUseLightTheme");
                    if (value is int intValue)
                    {
                        return intValue == 0;
                    }
                }
            }
            catch
            {
                // Fall back to light.
            }

            return false;
        }

        private static void HookSystemEvents()
        {
            if (_systemEventsHooked)
            {
                return;
            }

            _systemEventsHooked = true;
            try
            {
                SystemEvents.UserPreferenceChanged += (sender, args) =>
                {
                    if (_mode != ThemeMode.Auto)
                    {
                        return;
                    }

                    var app = Application.Current;
                    if (app?.Dispatcher == null)
                    {
                        return;
                    }

                    app.Dispatcher.BeginInvoke(new Action(() => Apply(ThemeMode.Auto)));
                };
            }
            catch
            {
                // Theme changes on the fly are an enhancement, not a requirement.
            }
        }
    }

    public static class WindowThemeHelper
    {
        private const int DwmUseImmersiveDarkMode = 20;
        private const int DwmUseImmersiveDarkModeBefore20H1 = 19;
        private const int DwmWindowCornerPreference = 33;
        private const int DwmWindowCornerRound = 2;
        private const int DwmBorderColor = 34;
        private const int DwmColorNone = unchecked((int)0xFFFFFFFE);

        public static void Attach(Window window)
        {
            if (window == null)
            {
                return;
            }

            EventHandler apply = (sender, args) => ApplyTitleBar(window);
            ThemeManager.ThemeChanged += apply;
            window.SourceInitialized += (sender, args) => ApplyTitleBar(window);
            window.Closed += (sender, args) =>
            {
                ThemeManager.ThemeChanged -= apply;
            };
            FramelessWindowHelper.Attach(window);
        }

        public static void ApplyTitleBar(Window window)
        {
            try
            {
                var handle = new WindowInteropHelper(window).Handle;
                if (handle == IntPtr.Zero)
                {
                    return;
                }

                var value = ThemeManager.IsDark ? 1 : 0;
                if (DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref value, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(handle, DwmUseImmersiveDarkModeBefore20H1, ref value, sizeof(int));
                }

                // Windows 11: keep the rounded window corners but remove the
                // 1px accent outline. Older Windows versions ignore these.
                var round = DwmWindowCornerRound;
                DwmSetWindowAttribute(handle, DwmWindowCornerPreference, ref round, sizeof(int));
                var noBorder = DwmColorNone;
                DwmSetWindowAttribute(handle, DwmBorderColor, ref noBorder, sizeof(int));
            }
            catch
            {
                // Older Windows versions can ignore this.
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
