using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TaskPupu.Core.Models;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class FocusWindow : Window, INotifyPropertyChanged
    {
        private static FocusWindow _instance;
        private readonly MainViewModel _viewModel;
        private readonly DispatcherTimer _timer;
        private bool _isStopwatch;
        private bool _isBreak;
        private bool _running;
        private bool _paused;
        private bool _initializing = true;
        private int _remainingSeconds;
        private int _elapsedSeconds;
        private int _sessionTargetSeconds;
        private int _breakSeconds;
        private int _completedPomodoros;
        private TaskItem _focusTask;
        private string _statusText = "选择一项任务，开始这一轮专注。";
        private MiniFocusWindow _miniWindow;
        private bool _isManaging;
        private bool _isImmersive;
        private bool _statsWasVisible = true;

        public FocusWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            DataContext = this;
            DurationOptions = new ObservableCollection<FocusDurationOption>
            {
                new FocusDurationOption { Value = 15, Label = "15" },
                new FocusDurationOption { Value = 20, Label = "20" },
                new FocusDurationOption { Value = 25, Label = "25" },
                new FocusDurationOption { Value = 30, Label = "30" },
                new FocusDurationOption { Value = 45, Label = "45" },
                new FocusDurationOption { Value = 60, Label = "60" }
            };
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += TimerOnTick;
            _sessionTargetSeconds = _viewModel.Settings.FocusMinutes * 60;
            _remainingSeconds = _sessionTargetSeconds;
            _viewModel.FocusSessions.CollectionChanged += FocusSessionsOnCollectionChanged;
            _viewModel.Settings.PropertyChanged += SettingsOnPropertyChanged;
            Loaded += (s, e) =>
            {
                _initializing = false;
                RefreshStats();
                UpdateTimerText();
            };
            Closed += (s, e) =>
            {
                _timer.Stop();
                _viewModel.FocusSessions.CollectionChanged -= FocusSessionsOnCollectionChanged;
                _viewModel.Settings.PropertyChanged -= SettingsOnPropertyChanged;
            };
        }

        private void SettingsOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AppSettings.FocusMinutes) &&
                !_running && !_paused && !_isBreak)
            {
                ResetClock();
            }
        }

        private bool _selectingAll;

        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<FocusDurationOption> DurationOptions { get; }
        public AppSettings Settings => _viewModel.Settings;
        public ObservableCollection<FocusHistoryGroup> Groups { get; } =
            new ObservableCollection<FocusHistoryGroup>();

        public string TimerText => FormatSeconds(_isBreak ? Math.Max(0, _remainingSeconds) : (_isStopwatch ? _elapsedSeconds : Math.Max(0, _remainingSeconds)));
        public string StartButtonText => _isBreak
            ? (_running ? "暂停" : _paused ? "继续休息" : "开始休息")
            : (_running ? "暂停" : _paused ? "继续" : "开始");
        public string StateText => _isBreak
            ? (_running ? "休息中" : _paused ? "休息暂停" : "准备休息")
            : (_running ? "专注中" : _paused ? "已暂停" : "准备开始");
        public string MiniPauseGlyph => _running ? "\uE769" : "\uE768";
        public string FocusTargetLabel => _focusTask == null ? "专注  ›" : _focusTask.Title + "  ›";
        public string FocusTaskText => _focusTask == null ? "自由专注" : "关联：" + _focusTask.Title;
        public string TodayPomodoroText => CountSessions(DateTime.Today, true).ToString();
        public string TodayDurationText => FocusSession.DurationLabelOf(SumSessions(DateTime.Today));
        public string TotalPomodoroText => _viewModel.FocusSessions.Count(x => x.Mode == FocusMode.Pomodoro).ToString();
        public string TotalDurationText => FocusSession.DurationLabelOf(_viewModel.FocusSessions.Sum(x => x.DurationSeconds));
        public bool HasNoSessions => _viewModel.FocusSessions.Count == 0;

        public string StatusText
        {
            get => _statusText;
            set
            {
                if (string.Equals(_statusText, value, StringComparison.Ordinal)) return;
                _statusText = value;
                OnPropertyChanged(nameof(StatusText));
            }
        }

        public bool IsManaging
        {
            get => _isManaging;
            set
            {
                if (_isManaging == value) return;
                _isManaging = value;
                if (!value)
                {
                    foreach (var session in _viewModel.FocusSessions)
                    {
                        session.IsSelected = false;
                    }
                }
                OnPropertyChanged(nameof(IsManaging));
            }
        }

        public static void Show(MainViewModel viewModel, Window owner)
        {
            if (_instance != null)
            {
                if (_instance.WindowState == WindowState.Minimized) _instance.WindowState = WindowState.Normal;
                _instance.Activate();
                return;
            }

            _instance = new FocusWindow(viewModel) { Owner = owner };
            _instance.Closed += (s, e) => _instance = null;
            _instance.Show();
        }

        public static void ShowForTask(MainViewModel viewModel, Window owner, TaskItem task)
        {
            var window = _instance;
            if (window == null)
            {
                window = new FocusWindow(viewModel) { Owner = owner };
                _instance = window;
                window.Closed += (s, e) => _instance = null;
                window.Show();
            }
            else
            {
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Activate();
            }

            window.SetFocusTask(task);
            window.StartFocusNow();
        }

        public static void ToggleMiniFor(MainViewModel viewModel, Window owner)
        {
            if (_instance == null)
            {
                _instance = new FocusWindow(viewModel) { Owner = owner };
                _instance.Closed += (s, e) => _instance = null;
                _instance.Show();
                _instance.ShowMini();
                return;
            }

            _instance.ToggleMiniWindow();
        }

        public void SetFocusTask(TaskItem task)
        {
            _focusTask = task;
            OnPropertyChanged(nameof(FocusTargetLabel));
            OnPropertyChanged(nameof(FocusTaskText));
        }

        public void StartFocusNow()
        {
            if (_running) return;
            if (!_isBreak && !_paused)
            {
                _sessionTargetSeconds = Math.Max(1, _viewModel.Settings.FocusMinutes * 60);
                _remainingSeconds = _isStopwatch ? 0 : _sessionTargetSeconds;
                _elapsedSeconds = 0;
            }

            _running = true;
            _paused = false;
            _timer.Start();
            StatusText = _isStopwatch ? "正计时开始。" : "番茄计时开始。";
            if (Settings.FocusMiniAutoOpen)
            {
                ShowMini();
            }
            NotifyTimerState();
        }

        public void ToggleMiniWindow()
        {
            if (_miniWindow != null)
            {
                _miniWindow.Close();
                return;
            }

            ShowMini();
        }

        public void ShowMini()
        {
            if (_miniWindow != null)
            {
                _miniWindow.Activate();
                return;
            }

            _miniWindow = new MiniFocusWindow(this);
            _miniWindow.Closed += (s, e) => _miniWindow = null;
            _miniWindow.Show();
        }

        public void ToggleMiniPause()
        {
            if (_running)
            {
                Pause();
            }
            else
            {
                StartPauseOnClick(this, new RoutedEventArgs());
            }
        }

        public void ShowMainWindow()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        private void StartPauseOnClick(object sender, RoutedEventArgs e)
        {
            if (_running)
            {
                Pause();
                return;
            }

            if (!_paused && !_isBreak)
            {
                _sessionTargetSeconds = Math.Max(1, _viewModel.Settings.FocusMinutes * 60);
                _remainingSeconds = _isStopwatch ? 0 : _sessionTargetSeconds;
                _elapsedSeconds = 0;
            }

            _running = true;
            _paused = false;
            _timer.Start();
            StatusText = _isBreak
                ? "休息开始，放松一下。"
                : _isStopwatch ? "正计时开始。" : "番茄计时开始。";
            if (Settings.FocusMiniAutoOpen)
            {
                ShowMini();
            }
            NotifyTimerState();
        }

        private void Pause()
        {
            _running = false;
            _paused = true;
            _timer.Stop();
            StatusText = "已暂停，继续时不会重置时间。";
            NotifyTimerState();
        }

        private void StopOnClick(object sender, RoutedEventArgs e)
        {
            if (_isBreak)
            {
                _timer.Stop();
                _running = false;
                _paused = false;
                _isBreak = false;
                ResetClock();
                StatusText = "休息已结束。";
                return;
            }

            if (_running || _paused)
            {
                RecordSession();
                ResetClock();
                StatusText = "本次专注已记录。";
            }
            else
            {
                ResetClock();
            }
        }

        private void ResetOnClick(object sender, RoutedEventArgs e)
        {
            if (_running || _paused)
            {
                _timer.Stop();
                _running = false;
                _paused = false;
                StatusText = "已重置，本次专注未记录。";
            }

            ResetClock();
        }

        private void PomodoroTab_OnChecked(object sender, RoutedEventArgs e)
        {
            if (_initializing || !_isStopwatch) return;
            SwitchMode(false);
        }

        private void StopwatchTab_OnChecked(object sender, RoutedEventArgs e)
        {
            if (_initializing || _isStopwatch) return;
            SwitchMode(true);
        }

        private void SwitchMode(bool stopwatch)
        {
            if (!_isBreak && (_running || _paused)) RecordSession();
            _isBreak = false;
            _isStopwatch = stopwatch;
            ResetClock();
            StatusText = stopwatch ? "正计时模式：记录实际专注时长。" : "番茄计时模式：到点自动完成。";
        }

        private void TimerOnTick(object sender, EventArgs e)
        {
            if (_isBreak)
            {
                _remainingSeconds = Math.Max(0, _remainingSeconds - 1);
                UpdateTimerText();
                if (_remainingSeconds <= 0)
                {
                    _timer.Stop();
                    _running = false;
                    PlayReminder(Settings.FocusBreakReminderProfileId);
                    if (Settings.FocusAutoStartNext)
                    {
                        _isBreak = false;
                        ResetClock();
                        _running = true;
                        _paused = false;
                        _timer.Start();
                        StatusText = "休息结束，已自动开始下一个番茄。";
                    }
                    else
                    {
                        _isBreak = false;
                        ResetClock();
                        StatusText = "休息结束，可以开始下一个番茄。";
                    }
                }

                NotifyTimerState();
                return;
            }

            if (_isStopwatch)
            {
                _elapsedSeconds++;
                UpdateTimerText();
            }
            else
            {
                _remainingSeconds = Math.Max(0, _remainingSeconds - 1);
                _elapsedSeconds = Math.Max(0, _sessionTargetSeconds - _remainingSeconds);
                UpdateTimerText();
                if (_remainingSeconds <= 0)
                {
                    _timer.Stop();
                    _running = false;
                    _completedPomodoros++;
                    RecordSession();
                    PlayReminder(Settings.FocusEndReminderProfileId);
                    var breakMinutes = _completedPomodoros % Math.Max(1, Settings.FocusLongBreakInterval) == 0
                        ? Settings.FocusLongBreakMinutes
                        : Settings.FocusShortBreakMinutes;
                    PrepareBreak(breakMinutes);
                    return;
                }
            }

            NotifyTimerState();
        }

        private void PrepareBreak(int minutes)
        {
            _isBreak = true;
            _paused = false;
            _breakSeconds = Math.Max(1, minutes) * 60;
            _remainingSeconds = _breakSeconds;
            _elapsedSeconds = 0;
            _running = false;
            _timer.Stop();
            StatusText = "番茄完成，准备休息 " + minutes + " 分钟。";
            if (Settings.FocusAutoStartBreak)
            {
                _running = true;
                _timer.Start();
                StatusText = "番茄完成，休息开始。";
            }

            NotifyTimerState();
        }

        private void PlayReminder(Guid? profileId)
        {
            if (!Settings.FocusSoundEnabled) return;
            try
            {
                var profile = profileId.HasValue
                    ? _viewModel.Settings.ReminderProfiles.FirstOrDefault(x => x.Id == profileId.Value)
                    : _viewModel.Settings.ReminderProfiles.FirstOrDefault();
                if (profile != null && !string.IsNullOrWhiteSpace(profile.SoundPath) &&
                    File.Exists(profile.SoundPath))
                {
                    using (var player = new SoundPlayer(profile.SoundPath))
                    {
                        player.Play();
                    }

                    return;
                }

                SystemSounds.Asterisk.Play();
            }
            catch
            {
                // Sound is optional; never break the timer because a file is unavailable.
            }
        }

        private void RecordSession()
        {
            var seconds = _isStopwatch ? _elapsedSeconds : _elapsedSeconds;
            if (seconds <= 0) return;
            var ended = DateTime.Now;
            var session = new FocusSession
            {
                StartedAt = ended.AddSeconds(-seconds),
                EndedAt = ended,
                DurationSeconds = seconds,
                Mode = _isStopwatch ? FocusMode.Stopwatch : FocusMode.Pomodoro,
                TaskId = _focusTask?.Id,
                TaskTitle = _focusTask?.Title ?? string.Empty
            };
            _viewModel.FocusSessions.Add(session);
            _viewModel.SaveFocusSessions();
            RefreshStats();
        }

        private void ResetClock()
        {
            _paused = false;
            _running = false;
            _isBreak = false;
            _timer.Stop();
            _elapsedSeconds = 0;
            _sessionTargetSeconds = Math.Max(1, _viewModel.Settings.FocusMinutes * 60);
            _remainingSeconds = _sessionTargetSeconds;
            UpdateTimerText();
            NotifyTimerState();
        }

        private void UpdateTimerText()
        {
            OnPropertyChanged(nameof(TimerText));
        }

        private void NotifyTimerState()
        {
            OnPropertyChanged(nameof(StartButtonText));
            OnPropertyChanged(nameof(StateText));
            OnPropertyChanged(nameof(TimerText));
            OnPropertyChanged(nameof(MiniPauseGlyph));
        }

        private void PickTaskOnClick(object sender, RoutedEventArgs e)
        {
            var picker = new TaskPickerDialog(_viewModel.Tasks, _focusTask) { Owner = this };
            if (picker.ShowDialog() != true || picker.SelectedTask == null) return;
            _focusTask = picker.SelectedTask;
            OnPropertyChanged(nameof(FocusTargetLabel));
            OnPropertyChanged(nameof(FocusTaskText));
        }

        private void ToggleMiniOnClick(object sender, RoutedEventArgs e)
        {
            ToggleMiniWindow();
        }

        private void MoreOnClick(object sender, RoutedEventArgs e)
        {
            if (MoreButton?.ContextMenu == null) return;
            MoreButton.ContextMenu.PlacementTarget = MoreButton;
            MoreButton.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            MoreButton.ContextMenu.IsOpen = true;
        }

        private void OpenFocusSettingsPanelOnClick(object sender, RoutedEventArgs e)
        {
            StatsPanel.Visibility = Visibility.Collapsed;
            FocusSettingsPanel.Visibility = Visibility.Visible;
            RightColumn.Width = new GridLength(380);
            ImmersiveExitButton.Visibility = Visibility.Collapsed;
        }

        private void CloseFocusSettingsPanelOnClick(object sender, RoutedEventArgs e)
        {
            FocusSettingsPanel.Visibility = Visibility.Collapsed;
            StatsPanel.Visibility = Visibility.Visible;
            RightColumn.Width = new GridLength(380);
            if (!_running && !_paused && !_isBreak)
            {
                ResetClock();
            }
        }

        private void ToggleStatsOnClick(object sender, RoutedEventArgs e)
        {
            FocusSettingsPanel.Visibility = Visibility.Collapsed;
            var show = StatsPanel.Visibility != Visibility.Visible;
            StatsPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            RightColumn.Width = new GridLength(show ? 380 : 0);
        }

        private void ImmersiveOnClick(object sender, RoutedEventArgs e)
        {
            if (_isImmersive)
            {
                ExitImmersive();
                return;
            }

            _statsWasVisible = StatsPanel.Visibility == Visibility.Visible;
            _isImmersive = true;
            HeaderGrid.Visibility = Visibility.Collapsed;
            StatsPanel.Visibility = Visibility.Collapsed;
            FocusSettingsPanel.Visibility = Visibility.Collapsed;
            RightColumn.Width = new GridLength(0);
            ImmersiveExitButton.Visibility = Visibility.Visible;
        }

        private void ExitImmersiveOnClick(object sender, RoutedEventArgs e)
        {
            ExitImmersive();
        }

        private void ExitImmersive()
        {
            _isImmersive = false;
            HeaderGrid.Visibility = Visibility.Visible;
            RightColumn.Width = new GridLength(_statsWasVisible ? 380 : 0);
            StatsPanel.Visibility = _statsWasVisible ? Visibility.Visible : Visibility.Collapsed;
            ImmersiveExitButton.Visibility = Visibility.Collapsed;
        }

        private void ManageOnClick(object sender, RoutedEventArgs e)
        {
            IsManaging = !IsManaging;
            if (IsManaging)
            {
                StatsPanel.Visibility = Visibility.Visible;
                FocusSettingsPanel.Visibility = Visibility.Collapsed;
                RightColumn.Width = new GridLength(380);
            }
        }

        private async void SelectAllOnClick(object sender, RoutedEventArgs e)
        {
            if (_selectingAll)
            {
                return;
            }

            var sessions = _viewModel.FocusSessions.ToList();
            var allSelected = sessions.Count > 0 && sessions.All(x => x.IsSelected);
            var target = !allSelected;
            _selectingAll = true;
            try
            {
                for (var i = 0; i < sessions.Count; i++)
                {
                    sessions[i].IsSelected = target;
                    if (SystemParameters.ClientAreaAnimation && i < 11 && i < sessions.Count - 1)
                    {
                        await Task.Delay(20);
                    }
                }
            }
            finally
            {
                _selectingAll = false;
            }
        }

        private void DeleteSelectedOnClick(object sender, RoutedEventArgs e)
        {
            var selected = _viewModel.FocusSessions.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                StatusText = "请先选择要删除的专注记录。";
                return;
            }

            if (MessageBox.Show(this, "确定删除选中的 " + selected.Count + " 条专注记录吗？",
                    "批量管理专注记录", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK)
            {
                return;
            }

            foreach (var session in selected)
            {
                _viewModel.FocusSessions.Remove(session);
            }
            _viewModel.SaveFocusSessions();
            RefreshStats();
            StatusText = "已删除 " + selected.Count + " 条专注记录。";
        }

        private void OpenFocusSettingsOnClick(object sender, RoutedEventArgs e)
        {
            var window = new SettingsWindow(_viewModel, "SectionFocus") { Owner = this };
            window.ShowDialog();
            if (!_running && !_paused && !_isBreak)
            {
                ResetClock();
            }
            OnPropertyChanged(nameof(TimerText));
            OnPropertyChanged(nameof(StartButtonText));
            OnPropertyChanged(nameof(StateText));
        }

        private void FocusSessionsOnCollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            RefreshStats();
        }

        private void RefreshStats()
        {
            OnPropertyChanged(nameof(TodayPomodoroText));
            OnPropertyChanged(nameof(TodayDurationText));
            OnPropertyChanged(nameof(TotalPomodoroText));
            OnPropertyChanged(nameof(TotalDurationText));
            OnPropertyChanged(nameof(HasNoSessions));

            Groups.Clear();
            foreach (var group in _viewModel.FocusSessions
                         .Where(x => x != null)
                         .GroupBy(x => x.EndedAt.Date)
                         .OrderByDescending(x => x.Key))
            {
                var item = new FocusHistoryGroup
                {
                    DateLabel = group.Key.ToString("M月d日")
                };
                foreach (var session in group.OrderByDescending(x => x.EndedAt))
                {
                    item.Sessions.Add(session);
                }
                Groups.Add(item);
            }
            OnPropertyChanged(nameof(Groups));
        }

        private int CountSessions(DateTime date, bool pomodoroOnly)
        {
            return _viewModel.FocusSessions.Count(x => x != null &&
                x.EndedAt.Date == date.Date &&
                (!pomodoroOnly || x.Mode == FocusMode.Pomodoro));
        }

        private int SumSessions(DateTime date)
        {
            return _viewModel.FocusSessions.Where(x => x != null && x.EndedAt.Date == date.Date)
                .Sum(x => x.DurationSeconds);
        }

        private static string FormatSeconds(int seconds)
        {
            seconds = Math.Max(0, seconds);
            if (seconds >= 3600)
            {
                return (seconds / 3600) + ":" + ((seconds % 3600) / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            }

            return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        }

        private void Window_OnClosing(object sender, CancelEventArgs e)
        {
            if (!_isBreak && (_running || _paused))
            {
                RecordSession();
            }

            _timer.Stop();
            _miniWindow?.Close();
        }

        private void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class FocusHistoryGroup
    {
        public string DateLabel { get; set; }
        public ObservableCollection<FocusSession> Sessions { get; } = new ObservableCollection<FocusSession>();
    }

    public sealed class FocusDurationOption
    {
        public int Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }
}
