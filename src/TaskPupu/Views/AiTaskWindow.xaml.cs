using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using TaskPupu.Core.Models;
using TaskPupu.Core.Services;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class AiTaskWindow : Window, INotifyPropertyChanged
    {
        private readonly MainViewModel _viewModel;
        private string _prompt = string.Empty;
        private string _status = "先描述目标，再生成任务。";
        private bool _isBusy;
        private ListChoice _selectedList;
        private CancellationTokenSource _cancellation;

        public AiTaskWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            DataContext = this;
            SelectedList = ListChoices.FirstOrDefault();
            UpdateButtons();
            Loaded += (s, e) => PromptBox.Focus();
            Closed += (s, e) => _cancellation?.Cancel();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<AiTaskItem> Results { get; } =
            new ObservableCollection<AiTaskItem>();

        public ObservableCollection<ListChoice> ListChoices => _viewModel.ListChoices;

        public string Prompt
        {
            get => _prompt;
            set
            {
                if (_prompt == value)
                {
                    return;
                }

                _prompt = value ?? string.Empty;
                OnPropertyChanged(nameof(Prompt));
            }
        }

        public ListChoice SelectedList
        {
            get => _selectedList;
            set
            {
                if (ReferenceEquals(_selectedList, value))
                {
                    return;
                }

                _selectedList = value;
                OnPropertyChanged(nameof(SelectedList));
            }
        }

        public string Status
        {
            get => _status;
            set
            {
                if (_status == value)
                {
                    return;
                }

                _status = value ?? string.Empty;
                OnPropertyChanged(nameof(Status));
            }
        }

        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                if (_isBusy == value)
                {
                    return;
                }

                _isBusy = value;
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(CanAdd));
                UpdateButtons();
            }
        }

        public string ResultCountText => Results.Count == 0
            ? string.Empty
            : Results.Count + " 个任务，已选 " + Results.Count(x => x.IsSelected) + " 个";

        public bool HasNoResults => Results.Count == 0;
        public bool CanAdd => !IsBusy && Results.Any(x => x.IsSelected);

        public static void Show(MainViewModel viewModel, Window owner)
        {
            var window = new AiTaskWindow(viewModel) { Owner = owner };
            window.ShowDialog();
        }

        private async void GenerateOnClick(object sender, RoutedEventArgs e)
        {
            if (IsBusy)
            {
                return;
            }

            var prompt = Prompt.Trim();
            if (prompt.Length == 0)
            {
                Status = "请先描述要生成的任务目标。";
                PromptBox.Focus();
                return;
            }

            var settings = _viewModel.Settings;
            if (!settings.AiTaskEnabled)
            {
                Status = "AI 生成任务已在设置中关闭。";
                return;
            }

            if (string.IsNullOrWhiteSpace(settings.AiEndpoint))
            {
                Status = "请先在 AI 设置中填写接口地址。";
                return;
            }

            if (string.IsNullOrWhiteSpace(settings.AiApiKey) &&
                !IsLocalEndpoint(settings.AiEndpoint))
            {
                Status = "请先在 AI 设置中填写 API Key。";
                return;
            }

            _cancellation?.Cancel();
            _cancellation = new CancellationTokenSource();
            IsBusy = true;
            Status = "AI 正在拆解任务…";
            try
            {
                var result = await AiTaskService.GenerateTasksAsync(
                    prompt, settings, SelectedList?.Name, _cancellation.Token);
                if (result.Success)
                {
                    Results.Clear();
                    foreach (var draft in result.Tasks)
                    {
                        Results.Add(new AiTaskItem(draft));
                    }

                    foreach (var item in Results)
                    {
                        item.PropertyChanged += ResultItemOnPropertyChanged;
                    }

                    Status = "生成了 " + Results.Count + " 个任务，勾选后添加到任务。";
                    OnPropertyChanged(nameof(ResultCountText));
                    OnPropertyChanged(nameof(HasNoResults));
                    OnPropertyChanged(nameof(CanAdd));
                }
                else
                {
                    Status = result.Error;
                }
            }
            catch (Exception ex)
            {
                Status = "生成失败：" + ex.Message;
            }
            finally
            {
                IsBusy = false;
                OnPropertyChanged(nameof(ResultCountText));
                OnPropertyChanged(nameof(HasNoResults));
                OnPropertyChanged(nameof(CanAdd));
            }
        }

        private void AddOnClick(object sender, RoutedEventArgs e)
        {
            var selected = Results.Where(x => x.IsSelected).Select(x => x.Draft).ToList();
            if (selected.Count == 0)
            {
                Status = "请至少勾选一个任务。";
                return;
            }

            var listId = SelectedList == null || SelectedList.Id == Guid.Empty
                ? (Guid?)null
                : SelectedList.Id;
            var count = _viewModel.AddAiGeneratedTasks(selected, listId);
            if (count > 0)
            {
                DialogResult = true;
                Close();
            }
        }

        private void SettingsOnClick(object sender, RoutedEventArgs e)
        {
            var window = new SettingsWindow(_viewModel, "SectionAi") { Owner = this };
            window.ShowDialog();
        }

        private void CloseOnClick(object sender, RoutedEventArgs e)
        {
            _cancellation?.Cancel();
            Close();
        }

        private void ResultItemOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AiTaskItem.IsSelected))
            {
                OnPropertyChanged(nameof(ResultCountText));
                OnPropertyChanged(nameof(CanAdd));
                UpdateButtons();
            }
        }

        private void UpdateButtons()
        {
            if (GenerateButton != null)
            {
                GenerateButton.IsEnabled = !IsBusy;
                GenerateButton.Content = IsBusy ? "生成中…" : "生成任务";
            }

            if (AddButton != null)
            {
                AddButton.IsEnabled = CanAdd;
            }
        }

        private static bool IsLocalEndpoint(string endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                return false;
            }

            var value = endpoint.Trim();
            return value.IndexOf("localhost", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   value.IndexOf("127.0.0.1", StringComparison.Ordinal) >= 0 ||
                   value.IndexOf("://[::1]", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class AiTaskItem : INotifyPropertyChanged
    {
        private bool _isSelected = true;

        public AiTaskItem(AiTaskDraft draft)
        {
            Draft = draft ?? new AiTaskDraft();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public AiTaskDraft Draft { get; }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value)
                {
                    return;
                }

                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }

        public string Title => Draft.Title;
        public string Notes => Draft.Notes;
        public bool HasNotes => !string.IsNullOrWhiteSpace(Draft.Notes);
        public string PriorityLabel => Draft.Priority switch
        {
            TaskPriority.High => "高优先级",
            TaskPriority.Normal => "普通",
            TaskPriority.Low => "低优先级",
            _ => string.Empty
        };

        public string Meta
        {
            get
            {
                var parts = new System.Collections.Generic.List<string>();
                parts.Add(Draft.DueDate.HasValue
                    ? Draft.DueDate.Value.ToString("M月d日") +
                      (string.IsNullOrWhiteSpace(Draft.DueTime) ? string.Empty : " " + Draft.DueTime)
                    : "无日期");
                if (Draft.Tags.Count > 0)
                {
                    parts.Add(string.Join(" ", Draft.Tags.Select(x => "#" + x)));
                }

                if (Draft.Subtasks.Count > 0)
                {
                    parts.Add(Draft.Subtasks.Count + " 个子任务");
                }

                return string.Join(" · ", parts);
            }
        }
    }
}
