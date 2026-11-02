using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TaskPupu.Views
{
    /// <summary>
    /// A borderless full-screen window that hosts the existing rich text editor
    /// control while it is in content-fullscreen mode. The editor is moved back
    /// to its original layout host when the window closes.
    /// </summary>
    public sealed class RichTextFullscreenWindow : Window
    {
        public ContentControl Host { get; }

        public RichTextFullscreenWindow()
        {
            Title = "内容全屏";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            Topmost = true;
            ShowInTaskbar = false;
            Background = Brushes.Black;

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var header = new Border
            {
                Padding = new Thickness(18, 7, 12, 7),
                Background = (Brush)Application.Current.FindResource("PanelBrush")
            };
            var headerGrid = new Grid();
            var title = new TextBlock
            {
                Text = "内容全屏",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            var close = new Button
            {
                Content = "✕",
                Width = 30,
                Height = 30,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 13,
                ToolTip = "退出全屏（Esc）"
            };
            close.SetResourceReference(Button.ForegroundProperty, "TextPrimaryBrush");
            close.Click += (s, e) => Close();
            headerGrid.Children.Add(title);
            headerGrid.Children.Add(close);
            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            Host = new ContentControl
            {
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch
            };
            Host.SetResourceReference(ContentControl.BackgroundProperty, "MainBackgroundBrush");
            Grid.SetRow(Host, 1);
            grid.Children.Add(Host);

            Content = grid;
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    Close();
                    e.Handled = true;
                }
            };
        }
    }
}
