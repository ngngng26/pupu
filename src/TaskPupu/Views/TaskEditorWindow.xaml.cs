using System.Windows;
using TaskPupu.Core.Models;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class TaskEditorWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly TaskItem _task;

        public TaskEditorWindow(MainViewModel viewModel, TaskItem task)
        {
            InitializeComponent();
            TaskPupu.Services.FramelessWindowHelper.Attach(this);
            _viewModel = viewModel;
            _task = task;
            Panel.Task = task;
            Panel.ViewModel = viewModel;
            Title = string.IsNullOrWhiteSpace(task?.Title) ? "编辑任务" : "编辑任务 · " + task.Title;
        }

        private void CloseOnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            try
            {
                _task?.Touch();
                _viewModel?.NotifyExternalTaskChanged(_task);
                _viewModel?.SaveNowCommand?.Execute(null);
            }
            catch
            {
            }
        }
    }
}
