using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using TaskPupu.Core.Models;
using TaskPupu.Services;

namespace TaskPupu.Views
{
    public partial class MiniFocusWindow : Window
    {
        private readonly FocusWindow _host;

        public MiniFocusWindow(FocusWindow host)
        {
            InitializeComponent();
            _host = host ?? throw new ArgumentNullException(nameof(host));
            DataContext = host;
            host.Settings.PropertyChanged += SettingsOnPropertyChanged;
            Loaded += (s, e) =>
            {
                ApplyStyle();
                Left = SystemParameters.WorkArea.Right - Width - 18;
                Top = SystemParameters.WorkArea.Top + 22;
            };
            Closed += (s, e) => host.Settings.PropertyChanged -= SettingsOnPropertyChanged;
        }

        public void ApplyStyle()
        {
            var settings = _host.Settings;
            var style = settings.FocusMiniStyle;
            CardStyle.Visibility = style == 0 ? Visibility.Visible : Visibility.Collapsed;
            RingStyle.Visibility = style == 1 ? Visibility.Visible : Visibility.Collapsed;
            MinimalStyle.Visibility = style == 2 ? Visibility.Visible : Visibility.Collapsed;
            Width = style == 0 ? 228 : style == 1 ? 138 : 164;
            Height = style == 0 ? 84 : style == 1 ? 130 : 62;
            Opacity = settings.FocusMiniOpacity;

            var dark = settings.FocusMiniTheme == 1 ||
                       (settings.FocusMiniTheme == 2 && ThemeManager.IsDark);
            RootCard.Background = dark
                ? new SolidColorBrush(Color.FromRgb(0x1D, 0x27, 0x36))
                : new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFD));
            RootCard.BorderBrush = dark
                ? new SolidColorBrush(Color.FromRgb(0x3B, 0x4A, 0x5E))
                : new SolidColorBrush(Color.FromRgb(0xDF, 0xE7, 0xF1));
            RootCard.BorderThickness = new Thickness(1);
            MinimalStyle.Background = dark
                ? new SolidColorBrush(Color.FromRgb(0x24, 0x31, 0x44))
                : new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xFA));
            var foreground = dark
                ? new SolidColorBrush(Color.FromRgb(0xEF, 0xF4, 0xFB))
                : new SolidColorBrush(Color.FromRgb(0x1F, 0x2B, 0x3A));
            RootCard.SetValue(TextElement.ForegroundProperty, foreground);
        }

        private void SettingsOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AppSettings.FocusMiniStyle) ||
                e.PropertyName == nameof(AppSettings.FocusMiniTheme) ||
                e.PropertyName == nameof(AppSettings.FocusMiniOpacity))
            {
                Dispatcher.BeginInvoke(new Action(ApplyStyle));
            }
        }

        private void PauseOnClick(object sender, RoutedEventArgs e)
        {
            _host.ToggleMiniPause();
        }

        private void Window_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount >= 2)
            {
                OpenMain();
                e.Handled = true;
                return;
            }

            if (e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        private void OpenMainOnClick(object sender, RoutedEventArgs e)
        {
            OpenMain();
        }

        private void OpenMain()
        {
            _host.Activate();
            _host.ShowMainWindow();
        }

        private void HideOnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
