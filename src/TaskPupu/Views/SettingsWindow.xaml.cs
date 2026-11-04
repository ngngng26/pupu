using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class SettingsWindow : Window
    {
        private readonly string _initialSection;
        private bool _loadingAiKey;

        public SettingsWindow(MainViewModel viewModel, string initialSection = null)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            DataContext = viewModel;
            _initialSection = initialSection;

            var workArea = SystemParameters.WorkArea;
            MaxHeight = Math.Max(560, workArea.Height - 30);
            Height = Math.Min(Height, MaxHeight);

            Loaded += (s, e) =>
            {
                LoadTaskTemplateEditor();
                LoadAiKey();
                if (!string.IsNullOrWhiteSpace(_initialSection))
                {
                    SelectSection(_initialSection);
                }
                else if (SettingsNav.SelectedIndex < 0)
                {
                    SettingsNav.SelectedIndex = 0;
                }
            };

            Closed += (s, e) => (DataContext as MainViewModel)?.SaveNow();
        }

        public void SelectSection(string sectionTag)
        {
            if (string.IsNullOrWhiteSpace(sectionTag))
            {
                return;
            }

            var item = SettingsNav.Items.OfType<ListBoxItem>().FirstOrDefault(x =>
                string.Equals(x.Tag as string, sectionTag, StringComparison.OrdinalIgnoreCase));
            if (item != null)
            {
                SettingsNav.SelectedItem = item;
                item.BringIntoView();
            }
        }

        private void LoadTaskTemplateEditor()
        {
            var viewModel = DataContext as MainViewModel;
            var template = viewModel?.SelectedTaskTemplate;
            if (template != null)
            {
                TemplateRichTextEditor.LoadContent(template.NotesHtml, template.Notes);
            }
        }

        private void TaskTemplateSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded)
            {
                LoadTaskTemplateEditor();
            }
        }

        private void SettingsNav_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SettingsScroll == null || !(SettingsNav.SelectedItem is ListBoxItem item))
            {
                return;
            }

            var key = item.Tag as string;
            var pages = new Dictionary<string, string[]>
            {
                ["SectionAppearance"] = new[] { "SectionAppearance", "CardBackground", "CardAvatar", "CardUser" },
                ["SectionTask"] = new[] { "SectionTask", "CardTaskTypes" },
                ["SectionAi"] = new[] { "SectionAi" },
                ["SectionDateTime"] = new[] { "SectionDateTime" },
                ["SectionTemplate"] = new[] { "SectionTemplate" },
                ["SectionNoteTemplates"] = new[] { "SectionNoteTemplates" },
                ["SectionReminder"] = new[] { "SectionReminder" },
                ["SectionFocus"] = new[] { "SectionFocus" },
                ["SectionInterface"] = new[] { "SectionInterface", "CardRail", "CardShortcuts", "CardTags" },
                ["SectionFiles"] = new[] { "SectionFiles", "CardData", "CardBackup" },
                ["SectionHelp"] = new[] { "SectionHelp" },
                ["SectionAbout"] = new[] { "SectionAbout" }
            };
            if (string.IsNullOrWhiteSpace(key) || !pages.TryGetValue(key, out var selected))
            {
                return;
            }

            foreach (var names in pages.Values)
            {
                foreach (var name in names)
                {
                    if (FindName(name) is FrameworkElement hidden)
                    {
                        hidden.Visibility = Visibility.Collapsed;
                    }
                }
            }

            foreach (var name in selected)
            {
                if (FindName(name) is FrameworkElement shown)
                {
                    shown.Visibility = Visibility.Visible;
                }
            }

            SettingsScroll.ScrollToTop();
        }

        private void TutorialOnClick(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainViewModel viewModel)
            {
                UserGuideWindow.Show(viewModel, this);
            }
        }

        private void LoadAiKey()
        {
            if (!(DataContext is MainViewModel viewModel) || AiKeyBox == null)
            {
                return;
            }

            _loadingAiKey = true;
            try
            {
                AiKeyBox.Password = viewModel.Settings.AiApiKey ?? string.Empty;
            }
            finally
            {
                _loadingAiKey = false;
            }
        }

        private void AiKeyBox_OnPasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_loadingAiKey || !(DataContext is MainViewModel viewModel))
            {
                return;
            }

            viewModel.Settings.AiApiKey = AiKeyBox.Password;
        }

        private void AiPresetOnClick(object sender, RoutedEventArgs e)
        {
            if (!(DataContext is MainViewModel viewModel) ||
                !((sender as FrameworkElement)?.Tag is string preset))
            {
                return;
            }

            switch (preset)
            {
                case "openai":
                    viewModel.Settings.AiEndpoint = "https://api.openai.com/v1/chat/completions";
                    viewModel.Settings.AiModel = "gpt-4o-mini";
                    AiSettingsStatus.Text = "已填入 OpenAI 默认配置。";
                    break;
                case "ollama":
                    viewModel.Settings.AiEndpoint = "http://localhost:11434/v1/chat/completions";
                    viewModel.Settings.AiModel = "qwen2.5:7b";
                    AiSettingsStatus.Text = "已填入本地 Ollama 配置，API Key 可留空。";
                    break;
                default:
                    viewModel.Settings.AiEndpoint = "https://api.deepseek.com/v1/chat/completions";
                    viewModel.Settings.AiModel = "deepseek-chat";
                    AiSettingsStatus.Text = "已填入 DeepSeek 默认配置。";
                    break;
            }
        }

        private void OpenAiWindowOnClick(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainViewModel viewModel)
            {
                AiTaskWindow.Show(viewModel, this);
            }
        }

        private void RailItemVisibleOnClick(object sender, RoutedEventArgs e)        {
            if (!(DataContext is MainViewModel viewModel) ||
                !((sender as FrameworkElement)?.DataContext is RailItemViewModel item) ||
                !(sender is CheckBox checkBox))
            {
                return;
            }

            viewModel.SetRailItemVisible(item, checkBox.IsChecked == true);
        }

        private void NoteTemplateSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded)
            {
                LoadNoteTemplateEditor();
            }
        }

        private void NoteTemplateRichTextEditor_OnLoaded(object sender, RoutedEventArgs e)
        {
            LoadNoteTemplateEditor();
        }

        private void LoadNoteTemplateEditor()
        {
            var template = (DataContext as MainViewModel)?.SelectedNoteTemplate;
            if (template != null && NoteTemplateRichTextEditor != null)
            {
                NoteTemplateRichTextEditor.LoadContent(template.ContentHtml, template.Content);
            }
        }

        private void NoteTemplateRichTextEditor_OnContentChanged(object sender, RichTextChangedEventArgs e)
        {
            var template = (DataContext as MainViewModel)?.SelectedNoteTemplate;
            if (template == null)
            {
                return;
            }

            template.ContentHtml = e.Html ?? string.Empty;
            template.Content = e.Text ?? string.Empty;
        }

        private void TemplateRichTextEditor_OnContentChanged(object sender, RichTextChangedEventArgs e)
        {
            var template = (DataContext as MainViewModel)?.SelectedTaskTemplate;
            if (template == null)
            {
                return;
            }

            template.NotesHtml = e.Html ?? string.Empty;
            template.Notes = e.Text ?? string.Empty;
        }

        private void CloseOnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_OnClosing(object sender, CancelEventArgs e)
        {
            (DataContext as MainViewModel)?.SaveNow();
        }
    }
}
