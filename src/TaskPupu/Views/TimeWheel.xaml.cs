using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TaskPupu.Core.Services;

namespace TaskPupu.Views
{
    public partial class TimeWheel : UserControl
    {
        private readonly List<string> _hours24 = Enumerable.Range(0, 24).Select(x => x.ToString("00")).ToList();
        private readonly List<string> _hours12 = Enumerable.Range(1, 12).Select(x => x.ToString("00")).ToList();
        private readonly List<string> _periods = new List<string> { "上午", "下午" };
        private readonly List<string> _minutes = Enumerable.Range(0, 60).Select(x => x.ToString("00")).ToList();
        private bool _suppress;
        private bool _use12Hour;
        private int _hour24;
        private int _minute;

        public TimeWheel()
        {
            InitializeComponent();
            PeriodList.ItemsSource = _periods;
            MinuteList.ItemsSource = _minutes;
            SetTime("00:00");
            Use12Hour = DateTimePreferences.Use12HourTime;
        }

        public event EventHandler TimeChanged;

        public bool Use12Hour
        {
            get => _use12Hour;
            set
            {
                if (_use12Hour == value)
                {
                    return;
                }

                _use12Hour = value;
                ApplyDisplay();
            }
        }

        public string TimeText => _hour24.ToString("00") + ":" + _minute.ToString("00");

        public void RefreshFormat()
        {
            Use12Hour = DateTimePreferences.Use12HourTime;
        }

        public void SetTime(string value)
        {
            var normalized = DateTimePreferences.NormalizeTime(value);
            if (normalized.Length == 0 ||
                !TimeSpan.TryParseExact(normalized, @"hh\:mm", CultureInfo.InvariantCulture, out var time))
            {
                time = TimeSpan.Zero;
            }

            _hour24 = time.Hours;
            _minute = time.Minutes;
            ApplyDisplay();
        }

        private void ApplyDisplay()
        {
            _suppress = true;
            var was12 = PeriodList.Visibility == Visibility.Visible;
            if (_use12Hour)
            {
                HourList.ItemsSource = _hours12;
                PeriodList.Visibility = Visibility.Visible;
                var period = _hour24 >= 12 ? 1 : 0;
                var displayHour = _hour24 % 12;
                if (displayHour == 0)
                {
                    displayHour = 12;
                }

                HourList.SelectedIndex = displayHour - 1;
                PeriodList.SelectedIndex = period;
                if (!was12)
                {
                    HourList.ScrollIntoView(HourList.SelectedItem);
                }
            }
            else
            {
                HourList.ItemsSource = _hours24;
                PeriodList.Visibility = Visibility.Collapsed;
                HourList.SelectedIndex = _hour24;
            }

            MinuteList.SelectedIndex = _minute;
            _suppress = false;
            ScrollToSelected();
        }

        private void Wheel_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppress)
            {
                return;
            }

            ReadSelection();
            ScrollToSelected();
            TimeChanged?.Invoke(this, EventArgs.Empty);
        }

        private void PeriodList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppress)
            {
                return;
            }

            ReadSelection();
            TimeChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ReadSelection()
        {
            var minuteIndex = MinuteList.SelectedIndex;
            _minute = minuteIndex >= 0 && minuteIndex < _minutes.Count ? minuteIndex : 0;
            if (HourList.SelectedIndex < 0)
            {
                return;
            }

            if (_use12Hour)
            {
                var displayHour = HourList.SelectedIndex + 1;
                var isPm = PeriodList.SelectedIndex == 1;
                _hour24 = displayHour % 12 + (isPm ? 12 : 0);
            }
            else
            {
                _hour24 = Math.Max(0, Math.Min(23, HourList.SelectedIndex));
            }
        }

        private void HourList_OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var next = HourList.SelectedIndex + (e.Delta > 0 ? -1 : 1);
            HourList.SelectedIndex = Math.Max(0, Math.Min(HourList.Items.Count - 1, next));
            HourList.ScrollIntoView(HourList.SelectedItem);
            e.Handled = true;
        }

        private void MinuteList_OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var next = MinuteList.SelectedIndex + (e.Delta > 0 ? -1 : 1);
            MinuteList.SelectedIndex = Math.Max(0, Math.Min(_minutes.Count - 1, next));
            MinuteList.ScrollIntoView(MinuteList.SelectedItem);
            e.Handled = true;
        }

        private void ScrollToSelected()
        {
            if (HourList.SelectedItem != null)
            {
                HourList.ScrollIntoView(HourList.SelectedItem);
            }

            if (MinuteList.SelectedItem != null)
            {
                MinuteList.ScrollIntoView(MinuteList.SelectedItem);
            }
        }
    }
}
