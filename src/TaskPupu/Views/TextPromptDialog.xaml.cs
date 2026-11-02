using System.Windows;
using TaskPupu.Services;

namespace TaskPupu.Views
{
    public partial class TextPromptDialog : Window
    {
        public TextPromptDialog(string title, string hint, string initialValue)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            Title = title ?? "输入";
            HeaderText.Text = title ?? "输入";
            HintText.Text = hint ?? string.Empty;
            HintText.Visibility = string.IsNullOrWhiteSpace(hint) ? Visibility.Collapsed : Visibility.Visible;
            ValueBox.Text = initialValue ?? string.Empty;
            Loaded += (s, e) =>
            {
                ValueBox.Focus();
                ValueBox.SelectAll();
            };
        }

        public string Value { get; private set; } = string.Empty;

        private void SaveOnClick(object sender, RoutedEventArgs e)
        {
            var value = (ValueBox.Text ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                ErrorText.Text = "名称不能为空。";
                ErrorText.Visibility = Visibility.Visible;
                ValueBox.Focus();
                return;
            }

            Value = value;
            DialogResult = true;
            Close();
        }
    }
}
