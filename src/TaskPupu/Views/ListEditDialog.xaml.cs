using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TaskPupu.Services;

namespace TaskPupu.Views
{
    public partial class ListEditDialog : Window
    {
        private readonly Func<string, string> _validator;
        private readonly bool _canDelete;
        private string _customColor = "#E8663C";

        public ListEditDialog(string title, string initialName, string initialColor, Func<string, string> validator, bool canDelete)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            Title = title ?? "清单";
            HeaderText.Text = title ?? "清单";
            NameBox.Text = initialName ?? string.Empty;
            _validator = validator;
            _canDelete = canDelete;
            DeleteButton.Visibility = canDelete ? Visibility.Visible : Visibility.Collapsed;
            Loaded += OnLoaded;

            var matchedPreset = false;
            foreach (var child in ColorPanel.Children)
            {
                if (child is RadioButton radio &&
                    string.Equals(radio.Tag as string, initialColor, StringComparison.OrdinalIgnoreCase))
                {
                    radio.IsChecked = true;
                    matchedPreset = true;
                    break;
                }
            }

            if (!matchedPreset)
            {
                _customColor = NormalizeHex(initialColor);
                CustomColorText.Text = _customColor;
                UpdateSwatch(_customColor);
            }
        }

        public string ListName { get; private set; } = string.Empty;
        public string SelectedColor { get; private set; } = "#E8663C";
        public bool DeleteRequested { get; private set; }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            NameBox.Focus();
            NameBox.SelectAll();
        }

        private void SaveOnClick(object sender, RoutedEventArgs e)
        {
            var name = (NameBox.Text ?? string.Empty).Trim();
            var error = _validator?.Invoke(name);
            if (!string.IsNullOrWhiteSpace(error))
            {
                ErrorText.Text = error;
                ErrorText.Visibility = Visibility.Visible;
                NameBox.Focus();
                return;
            }

            ListName = name;
            var preset = ColorPanel.Children.OfType<RadioButton>().FirstOrDefault(x => x.IsChecked == true);
            SelectedColor = preset != null
                ? preset.Tag as string ?? "#E8663C"
                : NormalizeHex(CustomColorText.Text);

            DialogResult = true;
            Close();
        }

        private void CustomColorOnClick(object sender, RoutedEventArgs e)
        {
            using (var dialog = new System.Windows.Forms.ColorDialog
            {
                AllowFullOpen = true,
                AnyColor = true,
                FullOpen = true,
                Color = ParseColor(_customColor)
            })
            {
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _customColor = "#" + dialog.Color.R.ToString("X2") +
                                   dialog.Color.G.ToString("X2") +
                                   dialog.Color.B.ToString("X2");
                    CustomColorText.Text = _customColor;
                    UpdateSwatch(_customColor);
                    ClearPresetSelection();
                }
            }
        }

        private void CustomColorTextOnChange(object sender, TextChangedEventArgs e)
        {
            var hex = NormalizeHex(CustomColorText.Text);
            _customColor = hex;
            UpdateSwatch(hex);
            ClearPresetSelection();
        }

        private void ClearPresetSelection()
        {
            foreach (var radio in ColorPanel.Children.OfType<RadioButton>())
            {
                radio.IsChecked = false;
            }
        }

        private void UpdateSwatch(string hex)
        {
            try
            {
                CustomSwatch.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            }
            catch
            {
            }
        }

        private static string NormalizeHex(string value)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length > 0 && text[0] != '#')
            {
                text = "#" + text;
            }

            try
            {
                var color = (Color)ColorConverter.ConvertFromString(text);
                return "#" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");
            }
            catch
            {
                return "#E8663C";
            }
        }

        private static System.Drawing.Color ParseColor(string hex)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(NormalizeHex(hex));
                return System.Drawing.Color.FromArgb(color.R, color.G, color.B);
            }
            catch
            {
                return System.Drawing.Color.FromArgb(0xE8, 0x66, 0x3C);
            }
        }

        private void DeleteOnClick(object sender, RoutedEventArgs e)
        {
            DeleteRequested = true;
            DialogResult = false;
            Close();
        }

        private void CancelOnClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
