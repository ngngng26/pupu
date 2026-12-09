using System.Windows;

namespace TaskPupu.Views
{
    public partial class TextInputWindow : Window
    {
        public TextInputWindow(string title, string prompt, string initialValue = "")
        {
            InitializeComponent();
            TaskPupu.Services.FramelessWindowHelper.Attach(this);
            Title = title;
            PromptText.Text = prompt;
            ValueBox.Text = initialValue ?? string.Empty;
            Loaded += (s, e) =>
            {
                ValueBox.Focus();
                ValueBox.SelectAll();
            };
        }

        public string Value => (ValueBox.Text ?? string.Empty).Trim();

        private void OkOnClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(Value))
            {
                return;
            }

            DialogResult = true;
        }

        private void CancelOnClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
