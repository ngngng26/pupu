using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using TaskPupu.Core.Services;

namespace TaskPupu.Views
{
    public partial class DatePickerPopup : UserControl, INotifyPropertyChanged
    {
        private DateTime _selectedDate = DateTime.Today;
        private DateTime? _endDate;
        private DateTime _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        private string _monthLabel = string.Empty;
        private string _timeText = string.Empty;
        private string _endTimeText = string.Empty;
        private bool _allDay;
        private string _errorText = string.Empty;
        private bool _syncingWheels;
        private bool _showWeekNumbers;
        private string _timeZoneId = string.Empty;

        public DatePickerPopup()
        {
            InitializeComponent();
            DataContext = this;
            DateTimePreferences.Changed += DateTimePreferencesOnChanged;
            ApplyPreferences();
            BuildCalendar();
        }

        public event EventHandler<DatePickerConfirmedEventArgs> Confirmed;
        public event EventHandler Cleared;
        public event EventHandler CloseRequested;

        public ObservableCollection<CalendarDay> Days { get; } = new ObservableCollection<CalendarDay>();
        public ObservableCollection<QuickRangeItem> QuickRanges { get; } = new ObservableCollection<QuickRangeItem>();
        public ObservableCollection<string> WeekdayHeaders { get; } = new ObservableCollection<string>();
        public ObservableCollection<CalendarWeekNumber> WeekNumbers { get; } = new ObservableCollection<CalendarWeekNumber>();

        public bool ShowWeekNumbers
        {
            get => _showWeekNumbers;
            private set => SetField(ref _showWeekNumbers, value);
        }

        public bool ShowTimeZone => DateTimePreferences.TimeZoneEnabled;

        public string TimeZoneId
        {
            get => _timeZoneId;
            set => SetField(ref _timeZoneId, value ?? string.Empty);
        }

        public ObservableCollection<TimeZoneOption> TimeZoneOptions => TimeZoneHelper.Options;

        private void DateTimePreferencesOnChanged(object sender, EventArgs e)
        {
            ApplyPreferences();
            BuildCalendar();
        }

        private void ApplyPreferences()
        {
            ShowWeekNumbers = DateTimePreferences.ShowWeekNumbers;
            OnPropertyChanged(nameof(ShowTimeZone));
            WeekdayHeaders.Clear();
            foreach (var header in DateTimePreferences.WeekdayHeaders())
            {
                WeekdayHeaders.Add(header);
            }

            SingleWheel?.RefreshFormat();
            StartWheel?.RefreshFormat();
            EndWheel?.RefreshFormat();
        }

        public string MonthLabel
        {
            get => _monthLabel;
            private set => SetField(ref _monthLabel, value);
        }

        public string TimeText
        {
            get => _timeText;
            set
            {
                if (SetField(ref _timeText, value))
                {
                    ErrorText = string.Empty;
                    SyncStartWheel(value);
                }
            }
        }

        public string EndTimeText
        {
            get => _endTimeText;
            set
            {
                if (SetField(ref _endTimeText, value ?? string.Empty))
                {
                    SyncEndWheel(value);
                }
            }
        }

        public void SetQuickRanges(IEnumerable<string> ranges)
        {
            QuickRanges.Clear();
            foreach (var range in ranges ?? Enumerable.Empty<string>())
            {
                var text = (range ?? string.Empty).Trim()
                    .Replace('–', '-')
                    .Replace('—', '-')
                    .Replace('~', '-');
                var parts = text.Split(new[] { '-' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2)
                {
                    continue;
                }

                var start = DueDateFormatter.NormalizeTime(parts[0]);
                var end = DueDateFormatter.NormalizeTime(parts[1]);
                if (string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end))
                {
                    continue;
                }

                QuickRanges.Add(new QuickRangeItem
                {
                    Display = DateTimePreferences.FormatTime(start) + "–" +
                              DateTimePreferences.FormatTime(end),
                    Value = start + "|" + end
                });
            }
        }

        private void SyncStartWheel(string value)
        {
            if (_syncingWheels || StartWheel == null)
            {
                return;
            }

            _syncingWheels = true;
            StartWheel.SetTime(value);
            if (SingleWheel != null)
            {
                SingleWheel.SetTime(value);
            }
            _syncingWheels = false;
        }

        private void SingleWheel_OnTimeChanged(object sender, EventArgs e)
        {
            if (_syncingWheels)
            {
                return;
            }

            _syncingWheels = true;
            TimeText = SingleWheel.TimeText;
            _syncingWheels = false;
        }

        private void SyncEndWheel(string value)
        {
            if (_syncingWheels || EndWheel == null)
            {
                return;
            }

            _syncingWheels = true;
            EndWheel.SetTime(value);
            _syncingWheels = false;
        }

        private void StartWheel_OnTimeChanged(object sender, EventArgs e)
        {
            if (_syncingWheels)
            {
                return;
            }

            _syncingWheels = true;
            TimeText = StartWheel.TimeText;
            _syncingWheels = false;
        }

        private void EndWheel_OnTimeChanged(object sender, EventArgs e)
        {
            if (_syncingWheels)
            {
                return;
            }

            _syncingWheels = true;
            EndTimeText = EndWheel.TimeText;
            _syncingWheels = false;
        }

        public string StartDateText
        {
            get => _selectedDate.ToString("yyyy-MM-dd");
            set
            {
                if (DateTime.TryParse(value, out var parsed))
                {
                    _selectedDate = parsed.Date;
                    _displayMonth = new DateTime(_selectedDate.Year, _selectedDate.Month, 1);
                    OnPropertyChanged(nameof(StartDateText));
                    OnPropertyChanged(nameof(EndDateText));
                    BuildCalendar();
                }
            }
        }

        public string EndDateText
        {
            get => (_endDate ?? _selectedDate).ToString("yyyy-MM-dd");
            set
            {
                if (DateTime.TryParse(value, out var parsed))
                {
                    _endDate = parsed.Date < _selectedDate ? _selectedDate : parsed.Date;
                    OnPropertyChanged(nameof(EndDateText));
                }
            }
        }

        public bool AllDay
        {
            get => _allDay;
            set => SetField(ref _allDay, value);
        }

        public string ErrorText
        {
            get => _errorText;
            private set => SetField(ref _errorText, value);
        }

        public void Open(DateTime? date, string time)
        {
            Open(date, time, null, string.Empty, false);
        }

        public void Open(DateTime? date, string time, DateTime? endDate, string endTime, bool allDay,
            string timeZoneId = null)
        {
            _selectedDate = (date ?? DateTime.Today).Date;
            _endDate = endDate.HasValue ? endDate.Value.Date : (DateTime?)null;
            TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId)
                ? DateTimePreferences.TimeZoneId
                : timeZoneId;
            if (_endDate.HasValue && _endDate.Value < _selectedDate)
            {
                _endDate = _selectedDate;
            }

            _displayMonth = new DateTime(_selectedDate.Year, _selectedDate.Month, 1);
            TimeText = DueDateFormatter.NormalizeTime(time);
            EndTimeText = DueDateFormatter.NormalizeTime(endTime);
            AllDay = allDay;
            ErrorText = string.Empty;
            OnPropertyChanged(nameof(StartDateText));
            OnPropertyChanged(nameof(EndDateText));
            if (_endDate.HasValue)
            {
                TimeTab.IsChecked = true;
                ShowTimePanel();
            }
            else
            {
                DateTab.IsChecked = true;
                ShowDatePanel();
            }

            UpdateAllDayState();
            BuildCalendar();
        }

        private void BuildCalendar()
        {
            MonthLabel = _displayMonth.ToString("yyyy年M月");
            Days.Clear();

            var first = new DateTime(_displayMonth.Year, _displayMonth.Month, 1);
            var offset = ((int)first.DayOfWeek - DateTimePreferences.WeekStartDay + 7) % 7;
            var start = first.AddDays(-offset);
            var today = DateTime.Today;

            WeekNumbers.Clear();
            for (var week = 0; week < 6; week++)
            {
                var weekStart = start.AddDays(week * 7);
                WeekNumbers.Add(new CalendarWeekNumber
                {
                    Label = DateTimePreferences.GetWeekNumber(weekStart).ToString("00")
                });
            }

            for (var i = 0; i < 42; i++)
            {
                var date = start.AddDays(i);
                var holidayMarker = DateTimePreferences.ShowHolidayAdjustments
                    ? HolidayHelper.GetMarker(date)
                    : string.Empty;
                var lunar = DateTimePreferences.ShowLunarCalendar
                    ? LunarDateHelper.GetLabel(date)
                    : string.Empty;
                Days.Add(new CalendarDay
                {
                    Date = date,
                    DayNumber = date.Day.ToString(),
                    LunarLabel = lunar,
                    HolidayLabel = holidayMarker,
                    IsCurrentMonth = date.Month == _displayMonth.Month && date.Year == _displayMonth.Year,
                    IsToday = date == today,
                    IsSelected = date == _selectedDate,
                    AutomationName = date.ToString("yyyy年M月d日") +
                                     (string.IsNullOrEmpty(lunar) ? string.Empty : "，" + lunar) +
                                     (string.IsNullOrEmpty(holidayMarker) ? string.Empty : "，" + holidayMarker)
                });
            }
        }

        private void DayOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is CalendarDay day)
            {
                _selectedDate = day.Date;
                if (!_endDate.HasValue || _endDate.Value < _selectedDate)
                {
                    _endDate = _selectedDate;
                }

                if (day.Date.Month != _displayMonth.Month || day.Date.Year != _displayMonth.Year)
                {
                    _displayMonth = new DateTime(day.Date.Year, day.Date.Month, 1);
                }

                OnPropertyChanged(nameof(StartDateText));
                OnPropertyChanged(nameof(EndDateText));
                BuildCalendar();
            }
        }

        private void TodayOnClick(object sender, RoutedEventArgs e)
        {
            SelectDate(DateTime.Today);
        }

        private void TomorrowOnClick(object sender, RoutedEventArgs e)
        {
            SelectDate(DateTime.Today.AddDays(1));
        }

        private void NextWeekOnClick(object sender, RoutedEventArgs e)
        {
            SelectDate(DateTime.Today.AddDays(7));
        }

        private void NextMondayOnClick(object sender, RoutedEventArgs e)
        {
            var today = DateTime.Today;
            var delta = ((int)DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7;
            if (delta == 0)
            {
                delta = 7;
            }

            SelectDate(today.AddDays(delta));
        }

        private void SelectDate(DateTime date)
        {
            _selectedDate = date.Date;
            if (!_endDate.HasValue || _endDate.Value < _selectedDate)
            {
                _endDate = _selectedDate;
            }

            _displayMonth = new DateTime(date.Year, date.Month, 1);
            OnPropertyChanged(nameof(StartDateText));
            OnPropertyChanged(nameof(EndDateText));
            BuildCalendar();
        }

        private void PreviousMonthOnClick(object sender, RoutedEventArgs e)
        {
            _displayMonth = _displayMonth.AddMonths(-1);
            BuildCalendar();
        }

        private void NextMonthOnClick(object sender, RoutedEventArgs e)
        {
            _displayMonth = _displayMonth.AddMonths(1);
            BuildCalendar();
        }

        private void DateTab_OnChecked(object sender, RoutedEventArgs e)
        {
            if (DatePanel != null && TimePanel != null)
            {
                ShowDatePanel();
            }
        }

        private void TimeTab_OnChecked(object sender, RoutedEventArgs e)
        {
            ShowTimePanel();
        }

        private void ShowDatePanel()
        {
            if (DatePanel == null || TimePanel == null)
            {
                return;
            }

            DatePanel.Visibility = Visibility.Visible;
            TimePanel.Visibility = Visibility.Collapsed;
        }

        private void ShowTimePanel()
        {
            if (DatePanel == null || TimePanel == null)
            {
                return;
            }

            if (!_endDate.HasValue)
            {
                _endDate = _selectedDate;
                OnPropertyChanged(nameof(EndDateText));
            }

            if (!AllDay && string.IsNullOrWhiteSpace(TimeText) && string.IsNullOrWhiteSpace(EndTimeText))
            {
                TimeText = "09:00";
                EndTimeText = "10:00";
            }

            DatePanel.Visibility = Visibility.Collapsed;
            TimePanel.Visibility = Visibility.Visible;
            UpdateAllDayState();
        }

        private void AllDay_OnChanged(object sender, RoutedEventArgs e)
        {
            UpdateAllDayState();
        }

        private void UpdateAllDayState()
        {
            if (StartWheel == null || EndWheel == null)
            {
                return;
            }

            StartWheel.IsEnabled = !AllDay;
            EndWheel.IsEnabled = !AllDay;
            if (AllDay)
            {
                TimeText = string.Empty;
                EndTimeText = string.Empty;
            }
        }

        private void QuickRangeOnClick(object sender, RoutedEventArgs e)
        {
            var tag = (sender as FrameworkElement)?.Tag?.ToString() ?? string.Empty;
            var parts = tag.Split('|');
            if (parts.Length == 2)
            {
                AllDay = false;
                UpdateAllDayState();
                TimeText = parts[0];
                EndTimeText = parts[1];
                if (!_endDate.HasValue)
                {
                    _endDate = _selectedDate;
                    OnPropertyChanged(nameof(EndDateText));
                }
            }
        }

        private void ConfirmOnClick(object sender, RoutedEventArgs e)
        {
            if (TimeTab.IsChecked == true)
            {
                if (!DateTime.TryParse(StartDateText, out var startDate) ||
                    !DateTime.TryParse(EndDateText, out var endDate))
                {
                    ErrorText = "请填写有效的开始和结束日期。";
                    return;
                }

                if (endDate.Date < startDate.Date)
                {
                    ErrorText = "结束日期不能早于开始日期。";
                    return;
                }

                if (!AllDay)
                {
                    var startTime = DueDateFormatter.NormalizeTime(TimeText);
                    var endTime = DueDateFormatter.NormalizeTime(EndTimeText);
                    if (string.IsNullOrWhiteSpace(startTime) || string.IsNullOrWhiteSpace(endTime))
                    {
                        ErrorText = AllDay ? string.Empty : "时间段需要填写开始和结束时间。";
                        return;
                    }

                    if (startDate.Date == endDate.Date &&
                        string.CompareOrdinal(startTime, endTime) >= 0)
                    {
                        ErrorText = "结束时间需要晚于开始时间。";
                        return;
                    }

                    _selectedDate = startDate.Date;
                    _endDate = endDate.Date;
                    Confirmed?.Invoke(this,
                        new DatePickerConfirmedEventArgs(startDate.Date, startTime, endDate.Date, endTime, false,
                            TimeZoneId));
                    return;
                }

                _selectedDate = startDate.Date;
                _endDate = endDate.Date;
                Confirmed?.Invoke(this,
                    new DatePickerConfirmedEventArgs(startDate.Date, string.Empty, endDate.Date, string.Empty, true,
                        TimeZoneId));
                return;
            }

            if (!DateTime.TryParse(StartDateText, out var singleDate))
            {
                ErrorText = "请选择有效的日期。";
                return;
            }

            var normalized = DueDateFormatter.NormalizeTime(TimeText);
            if (!string.IsNullOrWhiteSpace(TimeText) && string.IsNullOrWhiteSpace(normalized))
            {
                ErrorText = "时间格式不正确，请使用 09:30 这样的格式。";
                return;
            }

            _selectedDate = singleDate.Date;
            _endDate = null;
            Confirmed?.Invoke(this, new DatePickerConfirmedEventArgs(singleDate.Date, normalized, null, string.Empty, false,
                TimeZoneId));
        }

        private void ClearOnClick(object sender, RoutedEventArgs e)
        {
            Cleared?.Invoke(this, EventArgs.Empty);
        }

        private void CloseOnClick(object sender, RoutedEventArgs e)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private bool SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            return true;
        }
    }

    public sealed class QuickRangeItem
    {
        public string Display { get; set; }
        public string Value { get; set; }
    }

    public sealed class CalendarDay
    {
        public DateTime Date { get; set; }
        public string DayNumber { get; set; }
        public string LunarLabel { get; set; }
        public string HolidayLabel { get; set; }
        public bool IsCurrentMonth { get; set; }
        public bool IsToday { get; set; }
        public bool IsSelected { get; set; }
        public string AutomationName { get; set; }
    }

    public sealed class CalendarWeekNumber
    {
        public string Label { get; set; }
    }

    public sealed class DatePickerConfirmedEventArgs : EventArgs
    {
        public DatePickerConfirmedEventArgs(
            DateTime date,
            string time,
            DateTime? endDate,
            string endTime,
            bool allDay,
            string timeZoneId = null)
        {
            Date = date;
            Time = time;
            EndDate = endDate;
            EndTime = endTime;
            AllDay = allDay;
            TimeZoneId = timeZoneId ?? string.Empty;
        }

        public DateTime Date { get; }
        public string Time { get; }
        public DateTime? EndDate { get; }
        public string EndTime { get; }
        public bool AllDay { get; }
        public string TimeZoneId { get; }
    }
}
