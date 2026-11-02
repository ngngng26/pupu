using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TaskPupu.Views
{
    public partial class TagEditorControl : UserControl
    {
        public static readonly DependencyProperty TagsTextProperty = DependencyProperty.Register(
            nameof(TagsText), typeof(string), typeof(TagEditorControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                OnTagsTextChanged));

        public static readonly DependencyProperty KnownTagsProperty = DependencyProperty.Register(
            nameof(KnownTags), typeof(IEnumerable<string>), typeof(TagEditorControl),
            new PropertyMetadata(null, OnKnownTagsChanged));

        private readonly ObservableCollection<string> _tags = new ObservableCollection<string>();
        private bool _syncing;

        public TagEditorControl()
        {
            InitializeComponent();
        }

        public ObservableCollection<string> Tags => _tags;

        public string TagsText
        {
            get => (string)GetValue(TagsTextProperty);
            set => SetValue(TagsTextProperty, value ?? string.Empty);
        }

        public IEnumerable<string> KnownTags
        {
            get => (IEnumerable<string>)GetValue(KnownTagsProperty);
            set => SetValue(KnownTagsProperty, value);
        }

        private static void OnTagsTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is TagEditorControl control && !control._syncing)
            {
                control.LoadTags(e.NewValue as string);
            }
        }

        private static void OnKnownTagsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is TagEditorControl control && control.TagPopup?.IsOpen == true)
            {
                control.RefreshSuggestions();
            }
        }

        private void LoadTags(string value)
        {
            var incoming = (value ?? string.Empty)
                .Split(new[] { ' ', ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => x.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (_tags.SequenceEqual(incoming, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            _tags.Clear();
            foreach (var tag in incoming)
            {
                _tags.Add(tag);
            }
        }

        private void SyncTagsText()
        {
            _syncing = true;
            try
            {
                SetCurrentValue(TagsTextProperty, string.Join(" ", _tags));
                GetBindingExpression(TagsTextProperty)?.UpdateSource();
            }
            finally
            {
                _syncing = false;
            }
        }

        private void ToggleTagInputOnClick(object sender, RoutedEventArgs e)
        {
            TagInputHost.Visibility = Visibility.Visible;
            TagInput.Text = string.Empty;
            RefreshSuggestions();
            TagInput.Focus();
            e.Handled = true;
        }

        private void TagInput_OnTextChanged(object sender, TextChangedEventArgs e)
        {
            RefreshSuggestions();
        }

        private void TagInput_OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                HideTagInput();
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Enter)
            {
                var first = (SuggestionList.ItemsSource as IEnumerable<TagEditorSuggestion>)?.FirstOrDefault();
                if (first != null)
                {
                    AddTag(first.TagName);
                }
                else
                {
                    AddTag(TagInput.Text);
                }

                e.Handled = true;
            }
        }

        private void SuggestionOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is TagEditorSuggestion suggestion)
            {
                AddTag(suggestion.TagName);
            }
        }

        private void RemoveTagOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is string tag)
            {
                _tags.Remove(tag);
                SyncTagsText();
            }
        }

        private void AddTag(string name)
        {
            var tag = (name ?? string.Empty).Trim();
            if (tag.Length == 0)
            {
                return;
            }

            if (tag.Length > 24)
            {
                tag = tag.Substring(0, 24);
            }

            if (!_tags.Any(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase)))
            {
                _tags.Add(tag);
                SyncTagsText();
            }

            HideTagInput();
        }

        private void RefreshSuggestions()
        {
            var query = (TagInput.Text ?? string.Empty).Trim();
            var current = new HashSet<string>(_tags, StringComparer.OrdinalIgnoreCase);
            var known = (KnownTags ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase);
            var results = new List<TagEditorSuggestion>();
            var exact = known.Any(x => string.Equals(x, query, StringComparison.OrdinalIgnoreCase));
            if (query.Length > 0 && !exact && !current.Contains(query))
            {
                results.Add(new TagEditorSuggestion
                {
                    Label = "创建标签 “" + query + "”",
                    TagName = query
                });
            }

            foreach (var tag in known.Where(x => !current.Contains(x))
                         .Where(x => query.Length == 0 ||
                                     x.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0))
            {
                results.Add(new TagEditorSuggestion { Label = tag, TagName = tag });
            }

            SuggestionList.ItemsSource = results;
            TagPopup.IsOpen = results.Count > 0;
        }

        private void TagPopup_OnClosed(object sender, EventArgs e)
        {
            if (TagInput != null && !TagInput.IsKeyboardFocusWithin)
            {
                HideTagInput();
            }
        }

        private void HideTagInput()
        {
            TagPopup.IsOpen = false;
            TagInputHost.Visibility = Visibility.Collapsed;
            TagInput.Text = string.Empty;
        }
    }

    public sealed class TagEditorSuggestion
    {
        public string Label { get; set; }
        public string TagName { get; set; }
    }
}
