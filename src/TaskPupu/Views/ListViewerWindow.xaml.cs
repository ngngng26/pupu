using System;
using System.Linq;
using System.Windows;
using TaskPupu.Core.Models;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class ListViewerWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly TaskList _list;

        public ListViewerWindow(MainViewModel viewModel, TaskList list)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _viewModel = viewModel;
            _list = list;
            DataContext = viewModel;
            Title = list.Name + " · 任务噗噗";
            ListNameText.Text = list.Name;

            var tasks = viewModel.Tasks
                .Where(x => x.ListId == list.Id && !x.IsDeleted)
                .OrderBy(x => x.IsCompleted)
                .ThenBy(x => x.DueDate ?? DateTime.MaxValue)
                .ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            TaskItems.ItemsSource = tasks;
            CountText.Text = tasks.Count(x => !x.IsCompleted) + " 个待办 · " + tasks.Count(x => x.IsCompleted) + " 个已完成";
        }

        private void OpenInMainOnClick(object sender, RoutedEventArgs e)
        {
            _viewModel.NavigateList(_list);
            if (Owner != null)
            {
                Owner.Activate();
            }

            Close();
        }
    }
}
