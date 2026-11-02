using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using TaskPupu.Core.Models;
using TaskPupu.Services;

namespace TaskPupu.Views
{
    public partial class TaskPickerDialog : Window
    {
        public TaskPickerDialog(IEnumerable<TaskItem> tasks, TaskItem selected = null)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            var items = (tasks ?? Enumerable.Empty<TaskItem>())
                .Where(x => x != null && !x.IsDeleted)
                .OrderBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            TaskListBox.ItemsSource = items;
            if (selected != null)
            {
                TaskListBox.SelectedItem = items.FirstOrDefault(x => x.Id == selected.Id);
            }

            if (TaskListBox.SelectedItem == null && items.Count > 0)
            {
                TaskListBox.SelectedIndex = 0;
            }

            HintText.Text = items.Count == 0 ? "还没有可关联的任务" : "选中后会把链接标记插入详情内容。";
        }

        public TaskItem SelectedTask { get; private set; }

        private void OkOnClick(object sender, RoutedEventArgs e)
        {
            if (TaskListBox.SelectedItem is TaskItem task)
            {
                SelectedTask = task;
                DialogResult = true;
            }
        }

        private void CancelOnClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
