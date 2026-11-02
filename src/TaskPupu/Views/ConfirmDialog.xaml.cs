using System.Windows;
using TaskPupu.Services;

namespace TaskPupu.Views
{
    public partial class ConfirmDialog : Window
    {
        public ConfirmDialog(string title, string message, string confirmText, bool danger, bool showCancel)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            Title = title ?? "任务噗噗";
            TitleText.Text = title ?? string.Empty;
            MessageText.Text = message ?? string.Empty;
            ConfirmButton.Content = string.IsNullOrWhiteSpace(confirmText) ? "确定" : confirmText;
            CancelButton.Visibility = showCancel ? Visibility.Visible : Visibility.Collapsed;
            if (danger)
            {
                ConfirmButton.Style = (Style)FindResource("DangerButton");
            }

            Loaded += (sender, args) => ConfirmButton.Focus();
        }

        public bool Confirmed { get; private set; }

        private void ConfirmOnClick(object sender, RoutedEventArgs e)
        {
            Confirmed = true;
            DialogResult = true;
            Close();
        }

        private void CancelOnClick(object sender, RoutedEventArgs e)
        {
            Confirmed = false;
            DialogResult = false;
            Close();
        }
    }
}
