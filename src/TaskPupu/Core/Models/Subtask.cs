using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.Serialization;
using TaskPupu.Core.Services;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class Subtask : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _title = string.Empty;
        private bool _isDone;
        private DateTime? _dueDate;
        private string _dueTime = string.Empty;
        private DateTime? _dueEndDate;
        private string _dueEndTime = string.Empty;
        private bool _dueAllDay;
        private string _timeZoneId = string.Empty;
        private ObservableCollection<Subtask> _children = new ObservableCollection<Subtask>();
        private Guid? _linkedTaskId;
        private string _linkedTaskTitle = string.Empty;
        private string _details = string.Empty;
        private string _detailsPlain = string.Empty;

        public Subtask()
        {
            _children.CollectionChanged += ChildrenOnCollectionChanged;
        }

        [DataMember(Order = 1)]
        public Guid Id
        {
            get => _id;
            set => SetField(ref _id, value == Guid.Empty ? Guid.NewGuid() : value);
        }

        [DataMember(Order = 2)]
        public string Title
        {
            get => _title;
            set => SetField(ref _title, (value ?? string.Empty).Trim());
        }

        [DataMember(Order = 3)]
        public bool IsDone
        {
            get => _isDone;
            set
            {
                if (!SetField(ref _isDone, value))
                {
                    return;
                }

                if (value)
                {
                    foreach (var child in Children)
                    {
                        if (child != null)
                        {
                            child.IsDone = true;
                        }
                    }
                }
            }
        }

        [DataMember(Order = 4)]
        public DateTime? DueDate
        {
            get => _dueDate;
            set
            {
                var normalized = value.HasValue ? value.Value.Date : (DateTime?)null;
                if (SetField(ref _dueDate, normalized))
                {
                    if (!normalized.HasValue)
                    {
                        _dueTime = string.Empty;
                        _dueEndDate = null;
                        _dueEndTime = string.Empty;
                        _dueAllDay = false;
                        _timeZoneId = string.Empty;
                        OnPropertyChanged(nameof(TimeZoneId));
                        OnPropertyChanged(nameof(DueTime));
                        OnPropertyChanged(nameof(DueEndDate));
                        OnPropertyChanged(nameof(DueEndTime));
                        OnPropertyChanged(nameof(DueAllDay));
                    }
                    else if (_dueEndDate.HasValue && _dueEndDate.Value.Date < normalized.Value.Date)
                    {
                        _dueEndDate = normalized;
                        OnPropertyChanged(nameof(DueEndDate));
                    }

                    NotifyDueChanged();
                }
            }
        }

        [DataMember(Order = 5)]
        public string DueTime
        {
            get => _dueTime;
            set
            {
                var normalized = DueDateFormatter.NormalizeTime(value);
                if (SetField(ref _dueTime, normalized))
                {
                    if (!string.IsNullOrEmpty(normalized) && _dueAllDay)
                    {
                        _dueAllDay = false;
                        OnPropertyChanged(nameof(DueAllDay));
                    }

                    NotifyDueChanged();
                }
            }
        }

        [DataMember(Order = 6)]
        public DateTime? DueEndDate
        {
            get => _dueEndDate;
            set
            {
                var normalized = value.HasValue ? value.Value.Date : (DateTime?)null;
                if (!DueDate.HasValue || !normalized.HasValue ||
                    normalized.Value.Date < DueDate.Value.Date)
                {
                    normalized = normalized.HasValue && DueDate.HasValue
                        ? DueDate.Value.Date
                        : (DateTime?)null;
                }

                if (SetField(ref _dueEndDate, normalized))
                {
                    if (!normalized.HasValue)
                    {
                        _dueEndTime = string.Empty;
                        _dueAllDay = false;
                        OnPropertyChanged(nameof(DueEndTime));
                        OnPropertyChanged(nameof(DueAllDay));
                    }

                    NotifyDueChanged();
                }
            }
        }

        [DataMember(Order = 7)]
        public string DueEndTime
        {
            get => _dueEndTime;
            set
            {
                var normalized = DueDateFormatter.NormalizeTime(value);
                if (SetField(ref _dueEndTime, normalized))
                {
                    if (!string.IsNullOrEmpty(normalized) && _dueAllDay)
                    {
                        _dueAllDay = false;
                        OnPropertyChanged(nameof(DueAllDay));
                    }

                    NotifyDueChanged();
                }
            }
        }

        [DataMember(Order = 8)]
        public bool DueAllDay
        {
            get => _dueAllDay;
            set
            {
                if (SetField(ref _dueAllDay, value))
                {
                    if (value)
                    {
                        if (!string.IsNullOrEmpty(_dueTime))
                        {
                            _dueTime = string.Empty;
                            OnPropertyChanged(nameof(DueTime));
                        }

                        if (!string.IsNullOrEmpty(_dueEndTime))
                        {
                            _dueEndTime = string.Empty;
                            OnPropertyChanged(nameof(DueEndTime));
                        }
                    }

                    NotifyDueChanged();
                }
            }
        }

        [DataMember(Order = 12)]
        public string TimeZoneId
        {
            get => _timeZoneId;
            set
            {
                if (SetField(ref _timeZoneId, (value ?? string.Empty).Trim()))
                {
                    OnPropertyChanged(nameof(TimeZoneLabel));
                }
            }
        }

        [DataMember(Order = 9)]
        public ObservableCollection<Subtask> Children
        {
            get
            {
                if (_children == null)
                {
                    _children = new ObservableCollection<Subtask>();
                    _children.CollectionChanged += ChildrenOnCollectionChanged;
                }

                return _children;
            }
            set
            {
                var next = value ?? new ObservableCollection<Subtask>();
                if (ReferenceEquals(_children, next))
                {
                    return;
                }

                if (_children != null)
                {
                    _children.CollectionChanged -= ChildrenOnCollectionChanged;
                }

                _children = next;
                _children.CollectionChanged += ChildrenOnCollectionChanged;
                OnPropertyChanged(nameof(Children));
                OnPropertyChanged(nameof(HasChildren));
            }
        }

        [DataMember(Order = 10)]
        public Guid? LinkedTaskId
        {
            get => _linkedTaskId;
            set
            {
                if (SetField(ref _linkedTaskId, value))
                {
                    OnPropertyChanged(nameof(HasLink));
                }
            }
        }

        [DataMember(Order = 11)]
        public string LinkedTaskTitle
        {
            get => _linkedTaskTitle;
            set
            {
                if (SetField(ref _linkedTaskTitle, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasLink));
                    OnPropertyChanged(nameof(LinkLabel));
                }
            }
        }

        [DataMember(Order = 13)]
        public string Details
        {
            get => _details;
            set
            {
                if (SetField(ref _details, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasDetails));
                }
            }
        }

        [DataMember(Order = 14)]
        public string DetailsPlain
        {
            get => _detailsPlain;
            set => SetField(ref _detailsPlain, value ?? string.Empty);
        }

        [IgnoreDataMember]
        public bool HasDetails => !string.IsNullOrWhiteSpace(Details);

        [IgnoreDataMember]
        public bool HasChildren => Children != null && Children.Count > 0;

        [IgnoreDataMember]
        public bool HasLink => LinkedTaskId.HasValue;

        [IgnoreDataMember]
        public string LinkLabel => string.IsNullOrWhiteSpace(LinkedTaskTitle) ? "已关联任务" : "关联：" + LinkedTaskTitle;

        [IgnoreDataMember]
        public string DueDateText
        {
            get => DueDate.HasValue ? DueDate.Value.ToString("yyyy-MM-dd") : string.Empty;
            set
            {
                var text = (value ?? string.Empty).Trim();
                DueDate = DateTime.TryParse(text, out var parsed) ? parsed.Date : (DateTime?)null;
            }
        }

        [IgnoreDataMember]
        public bool HasDue => DueDate.HasValue;

        [IgnoreDataMember]
        public string TimeZoneLabel => string.IsNullOrWhiteSpace(TimeZoneId)
            ? string.Empty
            : TimeZoneHelper.GetLabel(TimeZoneId);

        [IgnoreDataMember]
        public string DueLabel
        {
            get
            {
                if (!DueDate.HasValue)
                {
                    return string.Empty;
                }

                var start = DueDate.Value.Date;
                var end = DueEndDate?.Date ?? start;
                var today = DateTime.Today;
                var date = start == today
                    ? "今天"
                    : start == today.AddDays(1)
                        ? "明天"
                        : start.Year == today.Year
                            ? start.ToString("M月d日", CultureInfo.GetCultureInfo("zh-CN"))
                            : start.ToString("yyyy年M月d日", CultureInfo.GetCultureInfo("zh-CN"));

                if (DueAllDay)
                {
                    return end == start ? date + " 全天" : date + "–" + end.ToString("M月d日", CultureInfo.GetCultureInfo("zh-CN")) + " 全天";
                }

                var time = DateTimePreferences.FormatTime(DueDateFormatter.NormalizeTime(DueTime));
                var endTime = DateTimePreferences.FormatTime(DueDateFormatter.NormalizeTime(DueEndTime));
                if (end == start && !string.IsNullOrEmpty(time) && !string.IsNullOrEmpty(endTime))
                {
                    return date + " " + time + "–" + endTime;
                }

                if (end != start && (!string.IsNullOrEmpty(time) || !string.IsNullOrEmpty(endTime)))
                {
                    return date + (string.IsNullOrEmpty(time) ? string.Empty : " " + time) +
                           "–" + end.ToString("M月d日", CultureInfo.GetCultureInfo("zh-CN")) +
                           (string.IsNullOrEmpty(endTime) ? string.Empty : " " + endTime);
                }

                return string.IsNullOrEmpty(time) ? date : date + " " + time;
            }
        }

        private void ChildrenOnCollectionChanged(object sender,
            System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            OnPropertyChanged(nameof(HasChildren));
        }

        private void NotifyDueChanged()
        {
            OnPropertyChanged(nameof(HasDue));
            OnPropertyChanged(nameof(DueLabel));
            OnPropertyChanged(nameof(DueDateText));
        }

        public override string ToString() => Title;
    }
}
