using System;
using System.Collections.Generic;
using System.Windows;

namespace TaskPupu.Views
{
    public partial class DateTimePickerWindow : Window
    {
        private readonly DateTime? _date;
        private readonly string _time;
        private readonly DateTime? _endDate;
        private readonly string _endTime;
        private readonly bool _allDay;
        private readonly string _timeZoneId;

        public DateTimePickerWindow(
            IEnumerable<string> quickRanges,
            DateTime? date,
            string time,
            DateTime? endDate = null,
            string endTime = null,
            bool allDay = false,
            string timeZoneId = null)
        {
            InitializeComponent();
            TaskPupu.Services.FramelessWindowHelper.Attach(this);
            _date = date;
            _time = time ?? string.Empty;
            _endDate = endDate;
            _endTime = endTime ?? string.Empty;
            _allDay = allDay;
            _timeZoneId = timeZoneId;
            Picker.SetQuickRanges(quickRanges);
            Picker.Confirmed += (s, e) =>
            {
                Selection = e;
                DialogResult = true;
            };
            Picker.Cleared += (s, e) =>
            {
                Cleared = true;
                DialogResult = true;
            };
            Picker.CloseRequested += (s, e) => DialogResult = false;
            Loaded += (s, e) => Picker.Open(_date, _time, _endDate, _endTime, _allDay, _timeZoneId);
        }

        public DatePickerConfirmedEventArgs Selection { get; private set; }
        public bool Cleared { get; private set; }
    }
}
