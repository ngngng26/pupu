using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TaskPupu.Core.Models;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class NoteEditorPanel : UserControl
    {
        public static readonly DependencyProperty NoteProperty = DependencyProperty.Register(
            nameof(Note), typeof(NoteItem), typeof(NoteEditorPanel),
            new PropertyMetadata(null, OnNoteChanged));

        public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
            nameof(ViewModel), typeof(MainViewModel), typeof(NoteEditorPanel),
            new PropertyMetadata(null, OnViewModelChanged));

        private NoteEditorContext _context;
        private bool _loading;
        private bool _suppressTagSuggestions;
        private bool _updatingNoteContent;
        private bool _syncingKind;
        private bool _historySuspended;
        private string _lastLoggedTitle = string.Empty;
        private string _lastLoggedContent = string.Empty;
        private readonly DispatcherTimer _historyTimer;
        private readonly DispatcherTimer _contentBaselineTimer;
        private bool _contentHistoryReady;
        private bool _focusMode;
        private NoteItem _subscribedNote;

        public NoteEditorPanel()
        {
            InitializeComponent();
            _historyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            _historyTimer.Tick += (s, e) =>
            {
                _historyTimer.Stop();
                FlushHistory();
            };
            _contentBaselineTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            _contentBaselineTimer.Tick += (s, e) =>
            {
                _contentBaselineTimer.Stop();
                _contentHistoryReady = true;
                _lastLoggedContent = Note?.ContentText ?? string.Empty;
            };
            Loaded += (s, e) => LoadEditor();
            Unloaded += (s, e) => FlushHistory();
        }

        public NoteItem Note
        {
            get => (NoteItem)GetValue(NoteProperty);
            set => SetValue(NoteProperty, value);
        }

        public MainViewModel ViewModel
        {
            get => (MainViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        public void FocusTitle()
        {
            TitleBox.Focus();
            TitleBox.SelectAll();
        }

        private static void OnNoteChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is NoteEditorPanel panel)
            {
                panel._historySuspended = true;
                try
                {
                    if (e.OldValue is NoteItem oldNote)
                    {
                        panel.FlushHistoryFor(oldNote);
                    }

                    panel.DetachNote(e.OldValue as NoteItem);
                    panel.AttachNote(e.NewValue as NoteItem);
                    panel.RefreshContext();
                    panel.LoadEditor();
                    panel._lastLoggedTitle = panel.Note?.Title ?? string.Empty;
                    panel._lastLoggedContent = panel.Note?.ContentText ?? string.Empty;
                    panel._contentHistoryReady = false;
                    panel._contentBaselineTimer.Stop();
                    panel._contentBaselineTimer.Start();
                }
                finally
                {
                    panel._historySuspended = false;
                }
            }
        }

        private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is NoteEditorPanel panel)
            {
                panel.RefreshContext();
            }
        }

        private void AttachNote(NoteItem note)
        {
            if (note == null || ReferenceEquals(_subscribedNote, note))
            {
                return;
            }

            _subscribedNote = note;
            note.PropertyChanged += NoteOnPropertyChanged;
        }

        private void DetachNote(NoteItem note)
        {
            if (note != null)
            {
                note.PropertyChanged -= NoteOnPropertyChanged;
            }

            if (ReferenceEquals(_subscribedNote, note))
            {
                _subscribedNote = null;
            }
        }

        private void NoteOnPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_loading || _updatingNoteContent)
            {
                return;
            }

            if (e.PropertyName == nameof(NoteItem.ContentHtml))
            {
                LoadEditor();
            }
        }

        private void RefreshContext()
        {
            _context = new NoteEditorContext
            {
                Note = Note,
                ViewModel = ViewModel,
                ListChoices = ViewModel?.ListChoices,
                TaskTypeOptions = ViewModel?.TaskTypeOptions,
                PriorityOptions = ViewModel?.PriorityOptions
            };
            Root.DataContext = _context;
        }

        private void LoadEditor()
        {
            if (Editor == null || Note == null)
            {
                return;
            }

            _loading = true;
            try
            {
                Editor.LoadContent(Note.ContentHtml, Note.ContentText);
            }
            finally
            {
                _loading = false;
            }
        }

        private void Editor_OnContentChanged(object sender, RichTextChangedEventArgs e)
        {
            if (_loading || Note == null)
            {
                return;
            }

            _updatingNoteContent = true;
            try
            {
                Note.ContentHtml = e.Html ?? string.Empty;
                Note.ContentText = e.Text ?? string.Empty;
                Note.Touch();
            }
            finally
            {
                _updatingNoteContent = false;
            }

            ViewModel?.NotifyNotesChanged();
            ScheduleHistoryFlush();
        }

        private void TitleBox_OnTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading || _historySuspended || Note == null)
            {
                return;
            }

            ScheduleHistoryFlush();
        }

        private void ScheduleHistoryFlush()
        {
            if (_historySuspended)
            {
                return;
            }

            _historyTimer.Stop();
            _historyTimer.Start();
        }

        public void FlushHistory()
        {
            _historyTimer?.Stop();
            if (Note == null || ViewModel == null || _historySuspended)
            {
                return;
            }

            FlushHistoryFor(Note);
        }

        private void FlushHistoryFor(NoteItem note)
        {
            if (note == null || ViewModel == null)
            {
                return;
            }

            var title = note.Title ?? string.Empty;
            if (!string.Equals(title, _lastLoggedTitle, StringComparison.Ordinal))
            {
                _lastLoggedTitle = title;
                var detail = title.Trim().Length == 0 ? "标题已清空" : "新标题：" + Shorten(title, 60);
                ViewModel.RecordNoteActivity(note, "修改标题", detail);
            }

            var content = note.ContentText ?? string.Empty;
            if (_contentHistoryReady &&
                !string.Equals(content, _lastLoggedContent, StringComparison.Ordinal))
            {
                _lastLoggedContent = content;
                ViewModel.RecordNoteActivity(note, "修改内容", "正文已更新（" + content.Length + " 字）");
            }
        }

        private static string Shorten(string value, int max)
        {
            var text = (value ?? string.Empty).Trim();
            return text.Length <= max ? text : text.Substring(0, max) + "…";
        }

        private void ToggleTagInputOnClick(object sender, RoutedEventArgs e)
        {
            if (Note == null)
            {
                return;
            }

            TagInputHost.Visibility = Visibility.Visible;
            TagInput.Text = string.Empty;
            RefreshTagSuggestions();
            TagInput.Focus();
            e.Handled = true;
        }

        private void TagInput_OnTextChanged(object sender, TextChangedEventArgs e)
        {
            RefreshTagSuggestions();
        }

        private void TagInput_OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Escape)
            {
                HideTagInput();
                e.Handled = true;
                return;
            }

            if (e.Key == System.Windows.Input.Key.Enter)
            {
                var suggestion = (TagSuggestionList.ItemsSource as IEnumerable<TagSuggestion>)?.FirstOrDefault();
                if (suggestion != null)
                {
                    AddTagFromSuggestion(suggestion);
                }

                e.Handled = true;
            }
        }

        private void TagSuggestionOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is TagSuggestion suggestion)
            {
                AddTagFromSuggestion(suggestion);
            }
        }

        private void TagPopup_OnClosed(object sender, EventArgs e)
        {
            if (TagInput != null && !TagInput.IsKeyboardFocusWithin)
            {
                HideTagInput();
            }
        }

        private void RefreshTagSuggestions()
        {
            if (_suppressTagSuggestions || Note == null || TagSuggestionList == null)
            {
                return;
            }

            var query = (TagInput.Text ?? string.Empty).Trim();
            var names = ViewModel?.GetKnownTags() ?? new List<string>();
            var results = new List<TagSuggestion>();
            var exact = names.Any(x => string.Equals(x, query, StringComparison.OrdinalIgnoreCase));
            if (query.Length > 0 && !exact)
            {
                results.Add(new TagSuggestion
                {
                    Label = "创建标签 “" + query + "”",
                    TagName = query,
                    IsFirst = true
                });
            }

            foreach (var name in names
                         .Where(x => !Note.Tags.Any(t => string.Equals(t, x, StringComparison.OrdinalIgnoreCase)))
                         .Where(x => query.Length == 0 ||
                                     x.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                         .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
            {
                results.Add(new TagSuggestion
                {
                    Label = name,
                    TagName = name,
                    IsFirst = results.Count == 0
                });
            }

            TagSuggestionList.ItemsSource = results;
            TagPopup.IsOpen = results.Count > 0;
        }

        private void AddTagFromSuggestion(TagSuggestion suggestion)
        {
            if (Note == null || suggestion == null || string.IsNullOrWhiteSpace(suggestion.TagName))
            {
                return;
            }

            if (!Note.Tags.Any(x => string.Equals(x, suggestion.TagName, StringComparison.OrdinalIgnoreCase)))
            {
                Note.Tags.Add(suggestion.TagName.Trim());
                Note.Touch();
                ViewModel?.NotifyNotesChanged();
                ViewModel?.RecordNoteActivity(Note, "添加标签", suggestion.TagName.Trim());
            }

            HideTagInput();
        }

        private void HideTagInput()
        {
            _suppressTagSuggestions = true;
            try
            {
                TagPopup.IsOpen = false;
                TagInputHost.Visibility = Visibility.Collapsed;
                TagInput.Text = string.Empty;
            }
            finally
            {
                _suppressTagSuggestions = false;
            }
        }

        private void RemoveTagOnClick(object sender, RoutedEventArgs e)
        {
            if (Note != null && (sender as FrameworkElement)?.DataContext is string tag)
            {
                Note.Tags.Remove(tag);
                Note.Touch();
                ViewModel?.NotifyNotesChanged();
                ViewModel?.RecordNoteActivity(Note, "移除标签", tag);
            }
        }

        private void ToggleFocusModeOnClick(object sender, RoutedEventArgs e)
        {
            _focusMode = !_focusMode;
            var visibility = _focusMode ? Visibility.Collapsed : Visibility.Visible;
            HeaderPanel.Visibility = visibility;
            TitleBox.Visibility = visibility;
            TagsHeaderPanel.Visibility = visibility;
            TagsPanel.Visibility = visibility;
            FocusModeButton.Content = _focusMode ? "退出专注" : "专注";
            FocusModeButton.ToolTip = _focusMode ? "显示标题和标签" : "隐藏标题和标签，让编辑区占满界面";
            if (_focusMode && MorePopup != null)
            {
                MorePopup.IsOpen = false;
            }
        }

        private void ToggleContentFullscreenOnClick(object sender, RoutedEventArgs e)
        {
            Editor.ToggleFullscreen();
        }

        private void OpenFullscreenOnClick(object sender, RoutedEventArgs e)
        {
            if (Note != null && ViewModel != null)
            {
                FlushHistory();
                EditorWindows.ShowNoteFullscreen(ViewModel, Note);
            }

            e.Handled = true;
        }

        private void OpenIndependentOnClick(object sender, RoutedEventArgs e)
        {
            if (Note != null && ViewModel != null)
            {
                FlushHistory();
                EditorWindows.ShowNote(ViewModel, Note);
            }

            e.Handled = true;
        }

        private void OpenHistoryOnClick(object sender, RoutedEventArgs e)
        {
            if (Note == null)
            {
                return;
            }

            FlushHistory();
            var window = new NoteActivityWindow(ViewModel, Note)
            {
                Owner = Window.GetWindow(this)
            };
            window.ShowDialog();
            e.Handled = true;
        }

        private void ToggleMoreOnClick(object sender, RoutedEventArgs e)
        {
            if (MorePopup != null)
            {
                MorePopup.IsOpen = !MorePopup.IsOpen;
            }

            e.Handled = true;
        }

        private void TogglePinOnClick(object sender, RoutedEventArgs e)
        {
            if (Note == null)
            {
                return;
            }

            Note.IsPinned = !Note.IsPinned;
            Note.Touch();
            ViewModel?.NotifyNotesChanged();
            e.Handled = true;
        }

        private void CopyLinkOnClick(object sender, RoutedEventArgs e)
        {
            if (Note == null)
            {
                return;
            }

            try
            {
                ClipboardLinkService.CopyNote(Note);
                ViewModel?.ShowToast("笔记链接已复制，粘贴到任务或笔记内容中点击即可打开。");
            }
            catch
            {
                ViewModel?.ShowToast("复制失败，剪贴板可能正被其他程序占用。");
            }

            e.Handled = true;
        }

        private void SaveAsTemplateOnClick(object sender, RoutedEventArgs e)
        {
            if (Note == null || ViewModel == null)
            {
                return;
            }

            var template = ViewModel.AddNoteTemplateFromNote(Note);
            MorePopup.IsOpen = false;
            ViewModel.ShowToast(template == null
                ? "保存模板失败"
                : "已保存为笔记模板「" + template.Name + "」");
        }

        private void NoteTypeSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingKind || Note == null || ViewModel == null)
            {
                return;
            }

            var value = NoteTypeBox.SelectedValue as string;
            if (!string.Equals(value, ItemType.Task, StringComparison.Ordinal))
            {
                return;
            }

            if (!ConvertCurrentNoteToTask())
            {
                _syncingKind = true;
                try
                {
                    Note.TaskType = ItemType.Note;
                    NoteTypeBox.SelectedValue = ItemType.Note;
                }
                finally
                {
                    _syncingKind = false;
                }
            }
        }

        private void ConvertToTaskOnClick(object sender, RoutedEventArgs e)
        {
            ConvertCurrentNoteToTask();
        }

        private bool ConvertCurrentNoteToTask()
        {
            if (Note == null || ViewModel == null)
            {
                return false;
            }

            if (MessageBox.Show(Window.GetWindow(this),
                    "将这条笔记转为任务？转换后笔记会从笔记列表移到任务列表。",
                    "转为任务", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return false;
            }

            var host = Window.GetWindow(this);
            var task = ViewModel.ConvertNoteToTask(Note, true);
            if (task == null)
            {
                return false;
            }

            MorePopup.IsOpen = false;
            if (host is NoteEditorWindow)
            {
                host.Close();
                EditorWindows.ShowTask(ViewModel, task);
            }
            else if (host is MainWindow)
            {
                ViewModel.OpenTask(task);
            }
            else
            {
                EditorWindows.ShowTask(ViewModel, task);
            }

            return true;
        }

        private void DeleteNoteOnClick(object sender, RoutedEventArgs e)
        {
            if (Note == null || ViewModel == null)
            {
                return;
            }

            if (MessageBox.Show(Window.GetWindow(this),
                    "删除这条笔记？", "删除笔记", MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            var host = Window.GetWindow(this);
            ViewModel.DeleteNote(Note);
            MorePopup.IsOpen = false;
            if (host is NoteEditorWindow)
            {
                host.Close();
            }
        }

        private void Editor_OnInternalLinkClicked(object sender, InternalLinkEventArgs e)
        {
            if (ViewModel == null || e == null)
            {
                return;
            }

            if (e.Kind == InternalLinkKind.Note)
            {
                var note = ViewModel.FindNote(e.ItemId);
                if (note == null)
                {
                    ViewModel.ShowToast("链接对应的笔记已不存在。");
                    return;
                }

                EditorWindows.ShowNote(ViewModel, note);
                return;
            }

            var task = ViewModel.FindTask(e.ItemId);
            if (task == null)
            {
                ViewModel.ShowToast("链接对应的任务已不存在。");
                return;
            }

            EditorWindows.ShowTask(ViewModel, task);
        }
    }

    public sealed class NoteEditorContext
    {
        public NoteItem Note { get; set; }
        public MainViewModel ViewModel { get; set; }
        public System.Collections.IEnumerable ListChoices { get; set; }
        public System.Collections.IEnumerable TaskTypeOptions { get; set; }
        public System.Collections.IEnumerable PriorityOptions { get; set; }
    }
}
