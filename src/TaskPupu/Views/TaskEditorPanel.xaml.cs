using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TaskPupu.Core.Models;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    /// <summary>
    /// The single reusable task-editing module. It is hosted by the main
    /// detail pane and by every independent task-editor window.
    /// </summary>
    public partial class TaskEditorPanel : UserControl
    {
        public static readonly DependencyProperty TaskProperty = DependencyProperty.Register(
            nameof(Task),
            typeof(TaskItem),
            typeof(TaskEditorPanel),
            new PropertyMetadata(null, OnTaskChanged));

        public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
            nameof(ViewModel),
            typeof(MainViewModel),
            typeof(TaskEditorPanel),
            new PropertyMetadata(null, OnViewModelChanged));

        private TaskItem _subscribedTask;
        private TaskPupu.Core.Models.AppSettings _subscribedSettings;
        private ObservableCollection<FocusSession> _subscribedFocusSessions;
        private TaskEditorContext _context;
        private bool _editorLoaded;
        private bool _updatingTaskNotes;
        private bool _suppressTagSuggestions;
        private bool _syncingKind;

        public TaskEditorPanel()
        {
            InitializeComponent();
            Loaded += (s, e) => LoadEditorOnce();
        }

        public TaskItem Task
        {
            get => (TaskItem)GetValue(TaskProperty);
            set => SetValue(TaskProperty, value);
        }

        public MainViewModel ViewModel
        {
            get => (MainViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        private static void OnTaskChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is TaskEditorPanel panel)
            {
                panel.AttachTask(e.NewValue as TaskItem);
            }
        }

        private static void OnViewModelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is TaskEditorPanel panel)
            {
                var settings = (e.NewValue as MainViewModel)?.Settings;
                if (!ReferenceEquals(panel._subscribedSettings, settings))
                {
                    if (panel._subscribedSettings != null)
                    {
                        panel._subscribedSettings.PropertyChanged -= panel.SettingsOnPropertyChanged;
                    }

                    panel._subscribedSettings = settings;
                    if (settings != null)
                    {
                        settings.PropertyChanged += panel.SettingsOnPropertyChanged;
                    }
                }

                panel.RefreshContext();
                panel.AttachFocusSessions((e.NewValue as MainViewModel)?.FocusSessions);
            }
        }

        private void AttachFocusSessions(ObservableCollection<FocusSession> sessions)
        {
            if (ReferenceEquals(_subscribedFocusSessions, sessions))
            {
                RefreshTaskFocusSummary();
                return;
            }

            if (_subscribedFocusSessions != null)
            {
                _subscribedFocusSessions.CollectionChanged -= FocusSessionsOnChanged;
            }

            _subscribedFocusSessions = sessions;
            if (_subscribedFocusSessions != null)
            {
                _subscribedFocusSessions.CollectionChanged += FocusSessionsOnChanged;
            }

            RefreshTaskFocusSummary();
        }

        private void FocusSessionsOnChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            RefreshTaskFocusSummary();
        }

        private void SettingsOnPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(TaskPupu.Core.Models.AppSettings.ShowDetailNotes) ||
                e.PropertyName == nameof(TaskPupu.Core.Models.AppSettings.ShowDetailSubtasks) ||
                e.PropertyName == nameof(TaskPupu.Core.Models.AppSettings.ShowDetailAttachments))
            {
                RefreshContext();
            }
        }

        private void AttachTask(TaskItem task)
        {
            if (_subscribedTask != null)
            {
                _subscribedTask.PropertyChanged -= TaskOnPropertyChanged;
            }

            _subscribedTask = task;
            if (_subscribedTask != null)
            {
                _subscribedTask.PropertyChanged += TaskOnPropertyChanged;
            }

            _editorLoaded = false;
            RefreshContext();
            if (EditorTabs != null)
            {
                EditorTabs.SelectedIndex = 0;
            }

            LoadEditorOnce();
            RefreshTaskFocusSummary();
        }

        private void RefreshTaskFocusSummary()
        {
            if (TaskFocusCountText == null || TaskFocusDurationText == null ||
                TaskFocusList == null || TaskFocusEmptyText == null)
            {
                return;
            }

            var task = Task;
            var sessions = _subscribedFocusSessions ?? ViewModel?.FocusSessions;
            var matches = task == null || sessions == null
                ? new List<FocusSession>()
                : sessions
                    .Where(x => x != null && x.Mode == FocusMode.Pomodoro &&
                                (x.TaskId == task.Id ||
                                 (!x.TaskId.HasValue && !string.IsNullOrWhiteSpace(x.TaskTitle) &&
                                  string.Equals(x.TaskTitle, task.Title, StringComparison.Ordinal))))
                    .OrderByDescending(x => x.EndedAt)
                    .ToList();

            TaskFocusCountText.Text = matches.Count.ToString();
            TaskFocusDurationText.Text = FocusSession.DurationLabelOf(matches.Sum(x => x.DurationSeconds));
            TaskFocusList.ItemsSource = matches.Take(12).ToList();
            TaskFocusList.Visibility = matches.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            TaskFocusEmptyText.Visibility = matches.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RefreshContext()
        {
            _context = new TaskEditorContext
            {
                Task = Task,
                ListChoices = ViewModel?.ListChoices,
                PriorityOptions = ViewModel?.PriorityOptions,
                TaskTypeOptions = ViewModel?.TaskTypeOptions,
                ReminderProfiles = ViewModel?.Settings?.ReminderProfiles,
                ShowNotes = ViewModel?.Settings?.ShowDetailNotes ?? true,
                ShowSubtasks = ViewModel?.Settings?.ShowDetailSubtasks ?? true,
                ShowAttachments = ViewModel?.Settings?.ShowDetailAttachments ?? true,
                TagChoices = new ObservableCollection<TagChoiceItem>()
            };
            Root.DataContext = _context;
            RefreshTagChoices();
        }

        private void RefreshTagChoices()
        {
            var choices = _context?.TagChoices;
            if (choices == null)
            {
                return;
            }

            choices.Clear();
            var names = ViewModel?.GetKnownTags() ?? new List<string>();
            foreach (var name in names)
            {
                choices.Add(new TagChoiceItem
                {
                    Name = name,
                    IsSelected = Task != null && Task.Tags.Any(x =>
                        string.Equals(x, name, StringComparison.OrdinalIgnoreCase))
                });
            }
        }

        private void AddPresetTagOnClick(object sender, RoutedEventArgs e)
        {
            var seed = Task?.Tags.FirstOrDefault() ?? string.Empty;
            var dialog = new TextInputWindow("设为常用标签", "标签名称", seed)
            {
                Owner = Window.GetWindow(this)
            };
            if (dialog.ShowDialog() == true && ViewModel != null)
            {
                ViewModel.AddTagPreset(dialog.Value);
                RefreshTagChoices();
            }
        }

        private void ToggleTagInputOnClick(object sender, RoutedEventArgs e)
        {
            if (Task == null)
            {
                return;
            }

            TagInputHost.Visibility = Visibility.Visible;
            TagInput.Text = string.Empty;
            RefreshTagSuggestions();
            TagInput.Focus();
            e.Handled = true;
        }

        private void TagInput_OnTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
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
            if (_suppressTagSuggestions || Task == null || TagSuggestionList == null)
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
                         .Where(x => !Task.Tags.Any(t => string.Equals(t, x, StringComparison.OrdinalIgnoreCase)))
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
            if (Task == null || suggestion == null || string.IsNullOrWhiteSpace(suggestion.TagName))
            {
                return;
            }

            if (!Task.Tags.Any(x => string.Equals(x, suggestion.TagName, StringComparison.OrdinalIgnoreCase)))
            {
                Task.Tags.Add(suggestion.TagName.Trim());
                Task.Touch();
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

        private void OpenTagPickerOnClick(object sender, RoutedEventArgs e)
        {
            if (Task == null || !(sender is Button button))
            {
                return;
            }

            var menu = new ContextMenu
            {
                PlacementTarget = button,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
                MinWidth = 170
            };
            var names = ViewModel?.GetKnownTags() ?? new List<string>();
            foreach (var name in names)
            {
                var item = new MenuItem
                {
                    Header = name,
                    IsCheckable = false
                };
                var captured = name;
                item.Click += (s, args) => ToggleTag(captured);
                menu.Items.Add(item);
            }

            if (menu.Items.Count == 0)
            {
                menu.Items.Add(new MenuItem { Header = "暂无已有标签", IsEnabled = false });
            }

            button.ContextMenu = menu;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private void RemoveTagOnClick(object sender, RoutedEventArgs e)
        {
            if (Task != null && (sender as FrameworkElement)?.DataContext is string tag)
            {
                Task.Tags.Remove(tag);
                Task.Touch();
            }
        }

        private void ToggleTag(string name)
        {
            if (Task == null || string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            var existing = Task.Tags.FirstOrDefault(x =>
                string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                Task.Tags.Add(name.Trim());
            }
            else
            {
                Task.Tags.Remove(existing);
            }

            Task.Touch();
            RefreshTagChoices();
        }

        private void QuickTagOnClick(object sender, RoutedEventArgs e)
        {
            if (Task == null ||
                !((sender as FrameworkElement)?.DataContext is TagChoiceItem choice) ||
                string.IsNullOrWhiteSpace(choice.Name))
            {
                return;
            }

            var existing = Task.Tags.FirstOrDefault(x =>
                string.Equals(x, choice.Name, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                Task.Tags.Add(choice.Name.Trim());
            }
            else
            {
                Task.Tags.Remove(existing);
            }

            Task.Touch();
            RefreshTagChoices();
        }

        public void FocusTitle()
        {
            EditorTabs.SelectedIndex = 0;
            TitleBox.Focus();
            TitleBox.SelectAll();
        }

        private void LoadEditorOnce()
        {
            if (_editorLoaded || Task == null || Editor == null)
            {
                return;
            }

            _editorLoaded = true;
            Editor.LoadContent(Task.NotesHtml, Task.Notes);
        }

        private void EditorTabs_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (EditorTabs.SelectedIndex == 0)
            {
                LoadEditorOnce();
            }
        }

        private void Editor_OnContentChanged(object sender, RichTextChangedEventArgs e)
        {
            if (Task == null)
            {
                return;
            }

            _updatingTaskNotes = true;
            try
            {
                Task.NotesHtml = e.Html ?? string.Empty;
                Task.Notes = e.Text ?? string.Empty;
                Task.Touch();
            }
            finally
            {
                _updatingTaskNotes = false;
            }
        }

        private void TaskOnPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(TaskItem.HasTags))
            {
                RefreshTagChoices();
            }

            if (e.PropertyName == nameof(TaskItem.Title))
            {
                RefreshTaskFocusSummary();
            }

            if (_updatingTaskNotes ||
                e.PropertyName != nameof(TaskItem.NotesHtml) ||
                !_editorLoaded ||
                Editor == null ||
                Editor.IsKeyboardFocusWithin)
            {
                return;
            }

            Editor.LoadContent(Task.NotesHtml, Task.Notes);
        }

        private void OpenDuePickerOnClick(object sender, RoutedEventArgs e)
        {
            if (Task == null)
            {
                return;
            }

            var picker = new DateTimePickerWindow(
                ViewModel?.Settings?.QuickTimeRanges,
                Task.DueDate,
                Task.DueTime,
                Task.DueEndDate,
                Task.DueEndTime,
                Task.DueAllDay,
                Task.TimeZoneId)
            {
                Owner = Window.GetWindow(this)
            };
            if (picker.ShowDialog() != true)
            {
                return;
            }

            if (picker.Cleared)
            {
                Task.DueDate = null;
                Task.DueTime = string.Empty;
                Task.DueEndDate = null;
                Task.DueEndTime = string.Empty;
                Task.DueAllDay = false;
                Task.TimeZoneId = string.Empty;
            }
            else if (picker.Selection != null)
            {
                Task.DueDate = picker.Selection.Date;
                Task.DueTime = picker.Selection.Time;
                Task.DueEndDate = picker.Selection.EndDate;
                Task.DueEndTime = picker.Selection.EndTime;
                Task.DueAllDay = picker.Selection.AllDay;
                if (ViewModel?.Settings?.TimeZoneEnabled == true)
                {
                    Task.TimeZoneId = picker.Selection.TimeZoneId;
                }
            }

            Task.Touch();
        }

        private void OpenReminderPickerOnClick(object sender, RoutedEventArgs e)
        {
            if (Task == null)
            {
                return;
            }

            var picker = new DateTimePickerWindow(
                ViewModel?.Settings?.QuickTimeRanges,
                Task.ReminderAt?.Date,
                Task.ReminderAt?.ToString("HH:mm") ?? string.Empty)
            {
                Owner = Window.GetWindow(this)
            };
            if (picker.ShowDialog() != true)
            {
                return;
            }

            if (picker.Cleared)
            {
                Task.ReminderAt = null;
            }
            else if (picker.Selection != null)
            {
                Task.ReminderAt = CombineDateTime(
                    picker.Selection.Date,
                    picker.Selection.AllDay ? "09:00" : picker.Selection.Time);
            }

            Task.Touch();
        }

        private void ReminderSameAsDueOnClick(object sender, RoutedEventArgs e)
        {
            if (Task == null || !Task.DueDate.HasValue)
            {
                return;
            }

            Task.ReminderAt = CombineDateTime(
                Task.DueDate.Value,
                string.IsNullOrWhiteSpace(Task.DueTime) ? "09:00" : Task.DueTime);
            Task.Touch();
        }

        private void OpenSubtaskPickerOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not Subtask subtask)
            {
                return;
            }

            var picker = new DateTimePickerWindow(
                ViewModel?.Settings?.QuickTimeRanges,
                subtask.DueDate,
                subtask.DueTime,
                subtask.DueEndDate,
                subtask.DueEndTime,
                subtask.DueAllDay,
                subtask.TimeZoneId)
            {
                Owner = Window.GetWindow(this)
            };
            if (picker.ShowDialog() != true)
            {
                return;
            }

            if (picker.Cleared)
            {
                subtask.DueDate = null;
                subtask.DueTime = string.Empty;
                subtask.DueEndDate = null;
                subtask.DueEndTime = string.Empty;
                subtask.DueAllDay = false;
            }
            else if (picker.Selection != null)
            {
                subtask.DueDate = picker.Selection.Date;
                subtask.DueTime = picker.Selection.Time;
                subtask.DueEndDate = picker.Selection.EndDate;
                subtask.DueEndTime = picker.Selection.EndTime;
                subtask.DueAllDay = picker.Selection.AllDay;
                if (ViewModel?.Settings?.TimeZoneEnabled == true)
                {
                    subtask.TimeZoneId = picker.Selection.TimeZoneId;
                }
            }

            Task?.Touch();
        }

        private static DateTime CombineDateTime(DateTime date, string time)
        {
            return TimeSpan.TryParse(time ?? string.Empty, out var parsed)
                ? date.Date.Add(parsed)
                : date.Date;
        }

        private void TaskTypeSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingKind || Task == null || ViewModel == null)
            {
                return;
            }

            var value = TaskTypeBox.SelectedValue as string;
            if (!string.Equals(value, ItemType.Note, StringComparison.Ordinal))
            {
                return;
            }

            if (!ConvertCurrentTaskToNote())
            {
                _syncingKind = true;
                try
                {
                    Task.TaskType = ItemType.Task;
                    TaskTypeBox.SelectedValue = ItemType.Task;
                }
                finally
                {
                    _syncingKind = false;
                }
            }
        }

        private void StartFocusOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null && Task != null)
            {
                FocusWindow.ShowForTask(ViewModel, Window.GetWindow(this), Task);
            }
        }

        private void ToggleContentFullscreenOnClick(object sender, RoutedEventArgs e)
        {
            Editor.ToggleFullscreen();
        }

        private void CopyTaskLinkOnClick(object sender, RoutedEventArgs e)
        {
            if (Task == null || ViewModel == null)
            {
                return;
            }

            try
            {
                ClipboardLinkService.CopyTask(Task);
                ViewModel.ShowToast("任务链接已复制，粘贴到任务或笔记内容中点击即可打开。");
            }
            catch
            {
                ViewModel.ShowToast("复制失败，剪贴板可能正被其他程序占用。");
            }
        }

        private void ConvertTaskToNoteOnClick(object sender, RoutedEventArgs e)
        {
            ConvertCurrentTaskToNote();
        }

        private bool ConvertCurrentTaskToNote()
        {
            if (Task == null || ViewModel == null)
            {
                return false;
            }

            if (MessageBox.Show(Window.GetWindow(this),
                    "将任务转为笔记？转换后任务会从任务列表移入笔记模块。",
                    "转为笔记", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return false;
            }

            var host = Window.GetWindow(this);
            var note = ViewModel.ConvertTaskToNote(Task, true);
            if (note == null)
            {
                return false;
            }

            if (host is TaskEditorWindow)
            {
                host.Close();
                EditorWindows.ShowNote(ViewModel, note);
            }
            else if (host is MainWindow)
            {
                ViewModel.OpenNote(note);
            }
            else
            {
                EditorWindows.ShowNote(ViewModel, note);
            }

            return true;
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

        private void ClearReminderOnClick(object sender, RoutedEventArgs e)
        {
            if (Task != null)
            {
                Task.ReminderAt = null;
                Task.Touch();
            }
        }

        private void OpenTaskFolderOnClick(object sender, RoutedEventArgs e)
        {
            ViewModel?.OpenTaskFolderForTask(Task);
        }

        private async void AddAttachmentOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null && Task != null)
            {
                await ViewModel.AttachFilesToTaskAsync(Task, AttachmentMode.Copied);
            }
        }

        private async void LinkAttachmentOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null && Task != null)
            {
                await ViewModel.AttachFilesToTaskAsync(Task, AttachmentMode.Linked);
            }
        }

        private void AddAttachmentToBoxOnClick(object sender, RoutedEventArgs e)
        {
            if (ViewModel == null || Task == null ||
                !((sender as FrameworkElement)?.DataContext is Attachment attachment))
            {
                return;
            }

            var menu = new ContextMenu
            {
                PlacementTarget = sender as FrameworkElement,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom
            };
            if (ViewModel.FileBoxes.Count == 0)
            {
                menu.Items.Add(new MenuItem
                {
                    Header = "还没有收纳盒，请先打开文件收纳盒新建",
                    IsEnabled = false
                });
            }
            else
            {
                foreach (var box in ViewModel.FileBoxes)
                {
                    var item = new MenuItem { Header = box.Name };
                    var targetBox = box;
                    item.Click += (s, args) =>
                    {
                        var path = ViewModel.GetAttachmentFullPath(Task, attachment);
                        if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
                        {
                            ViewModel.ShowToast("附件文件不存在，无法加入收纳盒。");
                            return;
                        }

                        var result = ViewModel.FileBoxService.AddFiles(targetBox, new[] { path }, false);
                        ViewModel.ShowToast(result.Added.Count > 0
                            ? "已加入收纳盒：" + targetBox.Name
                            : result.Errors.Count > 0 ? result.Errors[0] : "该文件已在收纳盒中。");
                    };
                    menu.Items.Add(item);
                }
            }

            menu.IsOpen = true;
        }

        private void RemoveAttachmentOnClick(object sender, RoutedEventArgs e)
        {
            if (Task != null && (sender as FrameworkElement)?.DataContext is Attachment attachment)
            {
                ViewModel?.RemoveAttachmentFromTask(Task, attachment);
            }
        }

        private void OpenAttachmentOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is Attachment attachment)
            {
                ViewModel?.OpenAttachmentForTask(Task, attachment);
            }
        }

        private void RevealAttachmentOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is Attachment attachment)
            {
                ViewModel?.RevealAttachmentForTask(Task, attachment);
            }
        }

        private static Subtask SubtaskFromMenu(object sender)
        {
            if (!(sender is MenuItem item) || !(item.Parent is ContextMenu menu))
            {
                return null;
            }

            return (menu.PlacementTarget as FrameworkElement)?.DataContext as Subtask;
        }

        private void AddChildSubtaskOnClick(object sender, RoutedEventArgs e)
        {
            var parent = SubtaskFromMenu(sender);
            if (parent == null)
            {
                return;
            }

            var dialog = new TextInputWindow("添加下一级子任务", "子任务标题")
            {
                Owner = Window.GetWindow(this)
            };
            if (dialog.ShowDialog() == true)
            {
                parent.Children.Add(new Subtask { Title = dialog.Value });
                Task?.Touch();
            }
        }

        private void LinkSubtaskOnClick(object sender, RoutedEventArgs e)
        {
            var subtask = SubtaskFromMenu(sender);
            if (subtask == null || ViewModel == null)
            {
                return;
            }

            var dialog = new TaskPickerWindow(ViewModel.Tasks, Task?.Id)
            {
                Owner = Window.GetWindow(this)
            };
            if (dialog.ShowDialog() == true && dialog.SelectedTask != null)
            {
                subtask.LinkedTaskId = dialog.SelectedTask.Id;
                subtask.LinkedTaskTitle = dialog.SelectedTask.Title;
                Task?.Touch();
            }
        }

        private void SubtaskItemsControl_OnLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is ItemsControl control)
            {
                GongSolutions.Wpf.DragDrop.DragDrop.SetDropHandler(
                    control,
                    TaskPupu.Services.SubtaskDropHandler.Instance);
            }
        }

        private void SubtaskInput_OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                AddSubtaskOnClick(sender, new RoutedEventArgs());
                e.Handled = true;
            }
        }

        private void OpenSubtaskLinkedTaskOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not Subtask subtask ||
                subtask.LinkedTaskId == null || ViewModel == null)
            {
                return;
            }

            var task = ViewModel.Tasks.FirstOrDefault(x => x.Id == subtask.LinkedTaskId.Value);
            if (task != null)
            {
                ViewModel.OpenTask(task);
            }

            e.Handled = true;
        }

        private void UnlinkSubtaskOnClick(object sender, RoutedEventArgs e)
        {
            var subtask = SubtaskFromMenu(sender);
            if (subtask == null)
            {
                return;
            }

            subtask.LinkedTaskId = null;
            subtask.LinkedTaskTitle = string.Empty;
            Task?.Touch();
        }

        private void AddSubtaskOnClick(object sender, RoutedEventArgs e)
        {
            var title = (SubtaskInput.Text ?? string.Empty).Trim();
            if (Task == null || title.Length == 0)
            {
                return;
            }

            Task.Subtasks.Add(new Subtask { Title = title });
            Task.Touch();
            SubtaskInput.Text = string.Empty;
        }

        private void EditSubtaskOnClick(object sender, RoutedEventArgs e)
        {
            var subtask = sender is MenuItem ? SubtaskFromMenu(sender)
                : (sender as FrameworkElement)?.DataContext as Subtask;
            if (subtask == null)
            {
                return;
            }

            var dialog = new SubtaskEditorWindow(subtask) { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() == true)
            {
                Task?.Touch();
            }
        }

        private void DeleteSubtaskOnClick(object sender, RoutedEventArgs e)
        {
            var subtask = sender is MenuItem ? SubtaskFromMenu(sender)
                : (sender as FrameworkElement)?.DataContext as Subtask;
            if (Task == null || subtask == null)
            {
                return;
            }

            if (RemoveSubtask(Task.Subtasks, subtask))
            {
                Task.Touch();
            }
        }

        private static bool RemoveSubtask(IList<Subtask> collection, Subtask target)
        {
            foreach (var item in collection.ToList())
            {
                if (ReferenceEquals(item, target))
                {
                    collection.Remove(item);
                    return true;
                }

                if (RemoveSubtask(item.Children, target))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public sealed class TaskEditorContext
    {
        public TaskItem Task { get; set; }
        public IEnumerable<ListChoice> ListChoices { get; set; }
        public IEnumerable<PriorityOption> PriorityOptions { get; set; }
        public IEnumerable<TaskTypeOption> TaskTypeOptions { get; set; }
        public IEnumerable<TaskReminderProfile> ReminderProfiles { get; set; }
        public bool HasReminderProfiles => ReminderProfiles != null && ReminderProfiles.Any();
        public bool ShowNotes { get; set; }
        public bool ShowSubtasks { get; set; }
        public bool ShowAttachments { get; set; }
        public ObservableCollection<TagChoiceItem> TagChoices { get; set; }
    }

    public sealed class TagSuggestion
    {
        public string Label { get; set; }
        public string TagName { get; set; }
        public bool IsFirst { get; set; }
    }
}
