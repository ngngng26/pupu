using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class FilterEditDialog : Window
    {
        private readonly Func<string, string> _validateName;
        private readonly List<TagChoiceItem> _options;

        public FilterEditDialog(
            string title,
            string name,
            IEnumerable<string> knownTags,
            IEnumerable<string> selectedTags,
            bool matchAll,
            Func<string, string> validateName,
            bool allowDelete,
            string keyword = null)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _validateName = validateName;

            Title = title;
            HeadingText.Text = title;
            NameBox.Text = name ?? string.Empty;
            KeywordBox.Text = keyword ?? string.Empty;
            AllRadio.IsChecked = matchAll;
            AnyRadio.IsChecked = !matchAll;
            DeleteButton.Visibility = allowDelete ? Visibility.Visible : Visibility.Collapsed;

            var selected = (selectedTags ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .ToList();
            _options = (knownTags ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new TagChoiceItem
                {
                    Name = x,
                    IsSelected = selected.Any(tag =>
                        string.Equals(tag, x, StringComparison.OrdinalIgnoreCase))
                })
                .ToList();

            TagsList.ItemsSource = _options;
            NoTagsText.Visibility = _options.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            NameBox.Focus();
            NameBox.SelectAll();
        }

        public string FilterName { get; private set; }
        public string FilterSearchText { get; private set; } = string.Empty;
        public List<string> SelectedTags { get; private set; } = new List<string>();
        public bool MatchAll { get; private set; }
        public bool DeleteRequested { get; private set; }

        private void SaveOnClick(object sender, RoutedEventArgs e)
        {
            var nameError = _validateName?.Invoke(NameBox.Text);
            if (!string.IsNullOrWhiteSpace(nameError))
            {
                ErrorText.Text = nameError;
                NameBox.Focus();
                return;
            }

            var selected = _options.Where(x => x.IsSelected).Select(x => x.Name).ToList();
            var keyword = (KeywordBox.Text ?? string.Empty).Trim();
            if (selected.Count == 0 && keyword.Length == 0)
            {
                ErrorText.Text = "请至少选择一个标签，或填写一个关键词。";
                return;
            }

            FilterName = NameBox.Text.Trim();
            FilterSearchText = keyword;
            SelectedTags = selected;
            MatchAll = AllRadio.IsChecked == true;
            DialogResult = true;
        }

        private void DeleteOnClick(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                    this,
                    "删除过滤器不会删除任务或标签，只移除这个视图。",
                    "删除过滤器",
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Question) != MessageBoxResult.OK)
            {
                return;
            }

            DeleteRequested = true;
            DialogResult = true;
        }

        private void CancelOnClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
