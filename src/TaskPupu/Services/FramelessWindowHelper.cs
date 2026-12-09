using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace TaskPupu.Services
{
    /// <summary>
    /// Gives secondary windows the same frameless chrome as the main window:
    /// no OS title bar, a 32px draggable top bar, and explicit window buttons.
    /// </summary>
    public static class FramelessWindowHelper
    {
        private const double TitleBarHeight = 32;
        private static readonly ConditionalWeakTable<Window, WindowFrame> Frames =
            new ConditionalWeakTable<Window, WindowFrame>();

        public static void Attach(Window window)
        {
            if (window == null || window is MainWindow || window.AllowsTransparency ||
                window.WindowStyle == WindowStyle.None)
            {
                return;
            }

            WindowFrame existing;
            if (Frames.TryGetValue(window, out existing))
            {
                return;
            }

            var content = window.Content as UIElement;
            if (content == null)
            {
                return;
            }

            HideContentCloseButtons(window, content);
            window.Dispatcher.BeginInvoke(
                new Action(() => HideContentCloseButtons(window, content)),
                DispatcherPriority.Loaded);

            var chrome = new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = window.ResizeMode == ResizeMode.NoResize
                    ? new Thickness(0)
                    : new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            };
            WindowChrome.SetWindowChrome(window, chrome);
            window.WindowStyle = WindowStyle.None;

            var frame = new WindowFrame();
            frame.HeaderRow = new RowDefinition { Height = new GridLength(TitleBarHeight) };
            frame.Root = new Grid();
            frame.Root.RowDefinitions.Add(frame.HeaderRow);
            frame.Root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            frame.TitleBar = CreateTitleBar(window, frame);
            Grid.SetRow(frame.TitleBar, 0);
            frame.Root.Children.Add(frame.TitleBar);

            window.Content = null;
            Grid.SetRow(content, 1);
            frame.Root.Children.Add(content);
            window.Content = frame.Root;
            Frames.Add(window, frame);

            if (window.SizeToContent == SizeToContent.Manual &&
                !double.IsNaN(window.Height) && window.WindowState == WindowState.Normal)
            {
                window.Height += TitleBarHeight;
            }

            window.StateChanged += (s, e) =>
            {
                var max = frame.MaximizeButton;
                if (max == null)
                {
                    return;
                }

                var isMax = window.WindowState == WindowState.Maximized;
                max.Content = isMax ? "\uE923" : "\uE922";
                max.ToolTip = isMax ? "还原" : "最大化";
                AutomationProperties.SetName(max, isMax ? "还原窗口" : "最大化窗口");
            };

            WindowThemeHelper.ApplyTitleBar(window);
        }

        public static void SetTitleBarVisible(Window window, bool visible)
        {
            if (window == null)
            {
                return;
            }

            WindowFrame frame;
            if (!Frames.TryGetValue(window, out frame))
            {
                return;
            }

            var height = visible ? TitleBarHeight : 0;
            frame.HeaderRow.Height = new GridLength(height);
            frame.TitleBar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }

        private static Border CreateTitleBar(Window window, WindowFrame frame)
        {
            var titleBar = new Border
            {
                Height = TitleBarHeight,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(12, 0, 6, 0)
            };
            titleBar.SetResourceReference(Border.BackgroundProperty, "AppBackgroundBrush");
            titleBar.SetResourceReference(Border.BorderBrushProperty, "SoftBorderBrush");

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var title = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(window.Title) ? "任务噗噗" : window.Title,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            title.SetBinding(TextBlock.TextProperty, new Binding(nameof(Window.Title)) { Source = window });
            grid.Children.Add(title);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (window.ShowInTaskbar)
            {
                var minimize = CreateButton(window, "\uE921", "最小化", "最小化窗口",
                    (s, e) => window.WindowState = WindowState.Minimized);
                buttons.Children.Add(minimize);
            }

            if (window.ResizeMode != ResizeMode.NoResize)
            {
                var maximize = CreateButton(window, "\uE922", "最大化", "最大化窗口",
                    (s, e) => ToggleMaximize(window));
                buttons.Children.Add(maximize);
                frame.MaximizeButton = maximize;
            }

            var close = CreateButton(window, "\uE8BB", "关闭", "关闭窗口",
                (s, e) => window.Close(), true);
            buttons.Children.Add(close);

            Grid.SetColumn(buttons, 1);
            grid.Children.Add(buttons);
            titleBar.Child = grid;

            titleBar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ChangedButton != MouseButton.Left || IsInteractive(e.OriginalSource as DependencyObject))
                {
                    return;
                }

                if (e.ClickCount == 2)
                {
                    ToggleMaximize(window);
                    e.Handled = true;
                    return;
                }

                try
                {
                    if (window.WindowState == WindowState.Maximized)
                    {
                        var screen = window.PointToScreen(e.GetPosition(window));
                        window.WindowState = WindowState.Normal;
                        window.Left = screen.X - window.Width / 2;
                        window.Top = screen.Y - 16;
                    }

                    window.DragMove();
                }
                catch
                {
                    // The mouse may be released before DragMove starts.
                }
            };

            return titleBar;
        }

        private static Button CreateButton(Window window, string glyph, string tooltip,
            string automationName, RoutedEventHandler click, bool close = false)
        {
            var button = new Button
            {
                Content = glyph,
                ToolTip = tooltip,
                Style = window.TryFindResource(close ? "FramelessCloseButton" : "FramelessCaptionButton") as Style
            };
            AutomationProperties.SetName(button, automationName);
            button.Click += click;
            return button;
        }

        private static void ToggleMaximize(Window window)
        {
            if (window.ResizeMode == ResizeMode.NoResize)
            {
                return;
            }

            window.WindowState = window.WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private static void HideContentCloseButtons(Window window, DependencyObject root)
        {
            if (!(window is TaskPupu.Views.SettingsWindow) &&
                !(window is TaskPupu.Views.ImagePreviewWindow))
            {
                return;
            }

            if (root is Button button)
            {
                var name = AutomationProperties.GetName(button) ?? string.Empty;
                var tooltip = button.ToolTip as string ?? string.Empty;
                var text = button.Content as string ?? string.Empty;
                if (name.IndexOf("关闭", StringComparison.Ordinal) >= 0 ||
                    tooltip.IndexOf("关闭", StringComparison.Ordinal) >= 0 ||
                    text.IndexOf("关闭", StringComparison.Ordinal) >= 0)
                {
                    button.Visibility = Visibility.Collapsed;
                }
            }

            if (root is Visual)
            {
                var count = VisualTreeHelper.GetChildrenCount(root);
                for (var i = 0; i < count; i++)
                {
                    HideContentCloseButtons(window, VisualTreeHelper.GetChild(root, i));
                }
            }

            foreach (var child in LogicalTreeHelper.GetChildren(root))
            {
                if (child is DependencyObject dependencyObject)
                {
                    HideContentCloseButtons(window, dependencyObject);
                }
            }
        }

        private static bool IsInteractive(DependencyObject source)
        {
            while (source != null)
            {
                if (source is ButtonBase || source is TextBoxBase || source is ComboBox)
                {
                    return true;
                }

                source = VisualTreeHelper.GetParent(source);
            }

            return false;
        }

        private sealed class WindowFrame
        {
            public Grid Root;
            public RowDefinition HeaderRow;
            public Border TitleBar;
            public Button MaximizeButton;
        }
    }
}
