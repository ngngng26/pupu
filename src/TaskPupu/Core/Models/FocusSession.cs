using System;
using System.Runtime.Serialization;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    public enum FocusMode
    {
        Pomodoro,
        Stopwatch
    }

    [DataContract]
    public sealed class FocusSession : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private DateTime _startedAt = DateTime.Now;
        private DateTime _endedAt = DateTime.Now;
        private int _durationSeconds;
        private FocusMode _mode = FocusMode.Pomodoro;
        private Guid? _taskId;
        private string _taskTitle = string.Empty;
        private bool _isSelected;

        [DataMember(Order = 1)]
        public Guid Id
        {
            get => _id;
            set => SetField(ref _id, value == Guid.Empty ? Guid.NewGuid() : value);
        }

        [DataMember(Order = 2)]
        public DateTime StartedAt
        {
            get => _startedAt;
            set => SetField(ref _startedAt, value);
        }

        [DataMember(Order = 3)]
        public DateTime EndedAt
        {
            get => _endedAt;
            set => SetField(ref _endedAt, value);
        }

        [DataMember(Order = 4)]
        public int DurationSeconds
        {
            get => _durationSeconds;
            set => SetField(ref _durationSeconds, Math.Max(0, value));
        }

        [DataMember(Order = 5)]
        public FocusMode Mode
        {
            get => _mode;
            set => SetField(ref _mode, value);
        }

        [DataMember(Order = 6)]
        public Guid? TaskId
        {
            get => _taskId;
            set => SetField(ref _taskId, value);
        }

        [DataMember(Order = 7)]
        public string TaskTitle
        {
            get => _taskTitle;
            set => SetField(ref _taskTitle, value ?? string.Empty);
        }

        [IgnoreDataMember]
        public bool IsSelected
        {
            get => _isSelected;
            set => SetField(ref _isSelected, value);
        }

        [IgnoreDataMember]
        public string TimeRange => StartedAt.ToString("HH:mm") + " - " + EndedAt.ToString("HH:mm");

        [IgnoreDataMember]
        public string DurationLabel => DurationLabelOf(DurationSeconds);

        [IgnoreDataMember]
        public string DateLabel => EndedAt.ToString("M月d日");

        [IgnoreDataMember]
        public string ModeLabel => Mode == FocusMode.Pomodoro ? "番茄" : "正计时";

        [IgnoreDataMember]
        public string TaskLabel => string.IsNullOrWhiteSpace(TaskTitle) ? "自由专注" : TaskTitle;

        public static string DurationLabelOf(int seconds)
        {
            if (seconds <= 0) return "0m";
            if (seconds < 60) return "1m";
            var minutes = (int)Math.Round(seconds / 60.0, MidpointRounding.AwayFromZero);
            if (minutes < 60) return minutes + "m";
            var hours = minutes / 60;
            var rest = minutes % 60;
            return hours + "h" + (rest == 0 ? string.Empty : " " + rest + "m");
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            _taskTitle = _taskTitle ?? string.Empty;
            _durationSeconds = Math.Max(0, _durationSeconds);
        }
    }
}
