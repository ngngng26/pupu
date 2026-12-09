using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TaskPupu.Core.Models;

namespace TaskPupu.Views
{
    public partial class TaskPickerWindow : Window
    {
        private readonly List<TaskItem> _allTasks;
        private readonly Guid? _excludedTaskId;

        public TaskPickerWindow(IEnumerable<TaskItem> tasks, Guid? excludedTaskId = null)
        {
            InitializeComponent();
            TaskPupu.Services.FramelessWindowHelper.Attach(this);
            _allTasks = (tasks ?? Enumerable.Empty<TaskItem>())
                .Where(x => !x.IsDeleted && !x.IsCompleted)
                .OrderBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            _excludedTaskId = excludedTaskId;
            ApplyFilter();
        }

        public TaskItem SelectedTask => TaskList.SelectedItem as TaskItem;

        private void ApplyFilter()
        {
            var query = (SearchBox.Text ?? string.Empty).Trim();
            var filtered = _allTasks
                .Where(x => !_excludedTaskId.HasValue || x.Id != _excludedTaskId.Value)
                .Where(x => query.Length == 0 ||
                            (x.Title ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                            x.Tags.Any(tag => tag.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0))
                .ToList();
            TaskList.ItemsSource = filtered;
            if (filtered.Count > 0)
            {
                TaskList.SelectedIndex = 0;
            }
        }

        private void SearchBox_OnTextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter();
        }

        private void TaskList_OnMouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (SelectedTask != null)
            {
                DialogResult = true;
            }
        }

        private void OkOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedTask != null)
            {
                DialogResult = true;
            }
        }

        private void CancelOnClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
