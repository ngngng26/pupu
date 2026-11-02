using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.Serialization;
using TaskPupu.Core.Services;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class TaskItem : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private Guid? _listId;
        private string _title = string.Empty;
        private string _notes = string.Empty;
        private string _notesHtml = string.Empty;
        private string _taskType = ItemType.Task;
        private TaskQuadrant _quadrant = TaskQuadrant.Automatic;
        private DateTime? _reminderAt;
        private DateTime? _reminderShownAt;
        private Guid? _reminderProfileId;
        private string _listColor = "#8A94A6";
        private bool _isSubtasksExpanded;
        private bool _isCompleted;
        private DateTime? _completedAt;
        private DateTime? _dueDate;
        private string _dueTime = string.Empty;
        private string _timeZoneId = string.Empty;
        private DateTime? _dueEndDate;
        private string _dueEndTime = string.Empty;
        private bool _dueAllDay;
        private TaskPriority _priority = TaskPriority.None;
        private DateTime _createdAt = DateTime.Now;
        private DateTime _updatedAt = DateTime.Now;
        private ObservableCollection<string> _tags = new ObservableCollection<string>();
        private ObservableCollection<Subtask> _subtasks = new ObservableCollection<Subtask>();
        private ObservableCollection<Attachment> _attachments = new ObservableCollection<Attachment>();
        private bool _isPinned;
        private DateTime? _deletedAt;
        private bool _isSelected;

        public TaskItem()
        {
            AttachCollectionEvents();
        }

        [DataMember(Order = 1)]
        public Guid Id
        {
            get => _id;
            set => SetField(ref _id, value == Guid.Empty ? Guid.NewGuid() : value);
        }

        [DataMember(Order = 2)]
        public Guid? ListId
        {
            get => _listId;
            set
            {
                if (SetField(ref _listId, value == Guid.Empty ? null : value))
                {
                    OnPropertyChanged(nameof(ListIdPicker));
                }
            }
        }

        [DataMember(Order = 3)]
        public string Title
        {
            get => _title;
            set => SetField(ref _title, value ?? string.Empty);
        }

        [DataMember(Order = 4)]
        public string Notes
        {
            get => _notes;
            set
            {
                if (SetField(ref _notes, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasNotes));
                }
            }
        }

        [DataMember(Order = 21)]
        public string TaskType
        {
            get => _taskType;
            set
            {
                if (SetField(ref _taskType, (value ?? string.Empty).Trim()))
                {
                    OnPropertyChanged(nameof(HasTaskType));
                }
            }
        }

        [IgnoreDataMember]
        public bool HasTaskType => !string.IsNullOrWhiteSpace(TaskType);

        [IgnoreDataMember]
        public string ListColor
        {
            get => _listColor;
            set => SetField(ref _listColor, string.IsNullOrWhiteSpace(value) ? "#8A94A6" : value);
        }

        [IgnoreDataMember]
        public bool IsSubtasksExpanded
        {
            get => _isSubtasksExpanded;
            set => SetField(ref _isSubtasksExpanded, value);
        }

        [DataMember(Order = 22)]
        public TaskQuadrant Quadrant
        {
            get => _quadrant;
            set
            {
                if (SetField(ref _quadrant, value))
                {
                    OnPropertyChanged(nameof(HasQuadrantOverride));
                    OnPropertyChanged(nameof(QuadrantLabel));
                }
            }
        }

        [IgnoreDataMember]
        public bool HasQuadrantOverride => Quadrant != TaskQuadrant.Automatic;

        [IgnoreDataMember]
        public string QuadrantLabel
        {
            get
            {
                switch (Quadrant)
                {
                    case TaskQuadrant.ImportantUrgent:
                        return "重要且紧急";
                    case TaskQuadrant.ImportantNotUrgent:
                        return "重要不紧急";
                    case TaskQuadrant.UrgentNotImportant:
                        return "紧急不重要";
                    case TaskQuadrant.NotImportantNotUrgent:
                        return "不重要不紧急";
                    default:
                        return "自动四象限";
                }
            }
        }

        [DataMember(Order = 23)]
        public DateTime? ReminderAt
        {
            get => _reminderAt;
            set
            {
                if (SetField(ref _reminderAt, value))
                {
                    _reminderShownAt = null;
                    OnPropertyChanged(nameof(ReminderShownAt));
                    OnPropertyChanged(nameof(HasReminder));
                    OnPropertyChanged(nameof(ReminderLabel));
                    OnPropertyChanged(nameof(ReminderAtText));
                }
            }
        }

        [DataMember(Order = 24)]
        public DateTime? ReminderShownAt
        {
            get => _reminderShownAt;
            set => SetField(ref _reminderShownAt, value);
        }

        /// <summary>
        /// The custom reminder template selected for this task. Null means the
        /// first/default template is used.
        /// </summary>
        [DataMember(Order = 25)]
        public Guid? ReminderProfileId
        {
            get => _reminderProfileId;
            set
            {
                if (SetField(ref _reminderProfileId, value == Guid.Empty ? null : value))
                {
                    OnPropertyChanged(nameof(HasReminderProfile));
                }
            }
        }

        [IgnoreDataMember]
        public bool HasReminderProfile => ReminderProfileId.HasValue;

        [IgnoreDataMember]
        public bool HasReminder => ReminderAt.HasValue;

        [IgnoreDataMember]
        public string ReminderLabel
        {
            get
            {
                if (!ReminderAt.HasValue)
                {
                    return "设置提醒";
                }

                var value = ReminderAt.Value;
                var today = DateTime.Today;
                if (value.Date == today)
                {
                    return "今天 " + DateTimePreferences.FormatTime(value.ToString("HH:mm"));
                }

                if (value.Date == today.AddDays(1))
                {
                    return "明天 " + DateTimePreferences.FormatTime(value.ToString("HH:mm"));
                }

                return value.ToString("M月d日") + " " +
                       DateTimePreferences.FormatTime(value.ToString("HH:mm"));
            }
        }

        [DataMember(Order = 20)]
        public string NotesHtml
        {
            get => _notesHtml;
            set
            {
                if (SetField(ref _notesHtml, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasNotes));
                }
            }
        }

        [DataMember(Order = 5)]
        public bool IsCompleted
        {
            get => _isCompleted;
            set
            {
                if (!SetField(ref _isCompleted, value))
                {
                    return;
                }

                if (value)
                {
                    if (!_completedAt.HasValue)
                    {
                        CompletedAt = DateTime.Now;
                    }

                    var subtasks = Subtasks;
                    if (subtasks != null)
                    {
                        foreach (var subtask in subtasks)
                        {
                            if (subtask != null)
                            {
                                subtask.IsDone = true;
                            }
                        }
                    }
                }
                else
                {
                    CompletedAt = null;
                }

                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(RowDateLabel));
                OnPropertyChanged(nameof(RowDateTone));
            }
        }

        [DataMember(Order = 6)]
        public DateTime? CompletedAt
        {
            get => _completedAt;
            set
            {
                if (SetField(ref _completedAt, value))
                {
                    OnPropertyChanged(nameof(CompletedLabel));
                    OnPropertyChanged(nameof(RowDateLabel));
                    OnPropertyChanged(nameof(RowDateTone));
                }
            }
        }

        [DataMember(Order = 7)]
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
                        if (!string.IsNullOrEmpty(_dueTime))
                        {
                            _dueTime = string.Empty;
                            OnPropertyChanged(nameof(DueTime));
                        }

                        _dueEndDate = null;
                        _dueEndTime = string.Empty;
                        _dueAllDay = false;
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

        [DataMember(Order = 8)]
        public string DueTime
        {
            get => _dueTime;
            set
            {
                var normalized = string.IsNullOrWhiteSpace(value)
                    ? string.Empty
                    : DueDateFormatter.NormalizeTime(value);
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

        [DataMember(Order = 26)]
        public string TimeZoneId
        {
            get => _timeZoneId;
            set
            {
                if (SetField(ref _timeZoneId, (value ?? string.Empty).Trim()))
                {
                    OnPropertyChanged(nameof(TimeZoneLabel));
                    OnPropertyChanged(nameof(DetailDueLabel));
                }
            }
        }

        [IgnoreDataMember]
        public string DueTimeText
        {
            get => DateTimePreferences.FormatTime(_dueTime);
            set => DueTime = value;
        }

        [IgnoreDataMember]
        public string DueEndTimeText
        {
            get => DateTimePreferences.FormatTime(_dueEndTime);
            set => DueEndTime = value;
        }

        [DataMember(Order = 17)]
        public DateTime? DueEndDate
        {
            get => _dueEndDate;
            set
            {
                var normalized = value.HasValue ? value.Value.Date : (DateTime?)null;
                if (!normalized.HasValue)
                {
                    normalized = null;
                }
                else if (!DueDate.HasValue)
                {
                    normalized = null;
                }
                else if (normalized.Value.Date < DueDate.Value.Date)
                {
                    normalized = DueDate.Value.Date;
                }

                if (SetField(ref _dueEndDate, normalized))
                {
                    if (!normalized.HasValue)
                    {
                        if (!string.IsNullOrEmpty(_dueEndTime))
                        {
                            _dueEndTime = string.Empty;
                            OnPropertyChanged(nameof(DueEndTime));
                        }

                        if (_dueAllDay)
                        {
                            _dueAllDay = false;
                            OnPropertyChanged(nameof(DueAllDay));
                        }
                    }

                    NotifyDueChanged();
                }
            }
        }

        [DataMember(Order = 18)]
        public string DueEndTime
        {
            get => _dueEndTime;
            set
            {
                var normalized = string.IsNullOrWhiteSpace(value)
                    ? string.Empty
                    : DueDateFormatter.NormalizeTime(value);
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

        [DataMember(Order = 19)]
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

        [DataMember(Order = 9)]
        public TaskPriority Priority
        {
            get => _priority;
            set
            {
                if (SetField(ref _priority, value))
                {
                    OnPropertyChanged(nameof(PriorityLabel));
                    OnPropertyChanged(nameof(IsHighPriority));
                }
            }
        }

        [DataMember(Order = 10)]
        public DateTime CreatedAt
        {
            get => _createdAt;
            set => SetField(ref _createdAt, value);
        }

        [DataMember(Order = 11)]
        public DateTime UpdatedAt
        {
            get => _updatedAt;
            set => SetField(ref _updatedAt, value);
        }

        [DataMember(Order = 12)]
        public ObservableCollection<string> Tags
        {
            get => _tags;
            set
            {
                var next = value ?? new ObservableCollection<string>();
                if (ReferenceEquals(_tags, next))
                {
                    return;
                }

                if (_tags != null)
                {
                    _tags.CollectionChanged -= TagsOnCollectionChanged;
                }

                _tags = next;
                _tags.CollectionChanged += TagsOnCollectionChanged;
                OnPropertyChanged();
                NotifyTagsChanged();
            }
        }

        [DataMember(Order = 13)]
        public ObservableCollection<Subtask> Subtasks
        {
            get => _subtasks;
            set
            {
                var next = value ?? new ObservableCollection<Subtask>();
                if (ReferenceEquals(_subtasks, next))
                {
                    return;
                }

                if (_subtasks != null)
                {
                    _subtasks.CollectionChanged -= SubtasksOnCollectionChanged;
                    foreach (var item in _subtasks)
                    {
                        item.PropertyChanged -= SubtaskOnPropertyChanged;
                    }
                }

                _subtasks = next;
                _subtasks.CollectionChanged += SubtasksOnCollectionChanged;
                foreach (var item in _subtasks)
                {
                    item.PropertyChanged += SubtaskOnPropertyChanged;
                }

                OnPropertyChanged();
                NotifySubtasksChanged();
            }
        }

        [DataMember(Order = 15)]
        public bool IsPinned
        {
            get => _isPinned;
            set => SetField(ref _isPinned, value);
        }

        [DataMember(Order = 16)]
        public DateTime? DeletedAt
        {
            get => _deletedAt;
            set
            {
                if (SetField(ref _deletedAt, value))
                {
                    OnPropertyChanged(nameof(IsDeleted));
                    OnPropertyChanged(nameof(DeletedLabel));
                    OnPropertyChanged(nameof(StatusText));
                }
            }
        }

        [DataMember(Order = 14)]
        public ObservableCollection<Attachment> Attachments
        {
            get => _attachments;
            set
            {
                var next = value ?? new ObservableCollection<Attachment>();
                if (ReferenceEquals(_attachments, next))
                {
                    return;
                }

                if (_attachments != null)
                {
                    _attachments.CollectionChanged -= AttachmentsOnCollectionChanged;
                    foreach (var item in _attachments)
                    {
                        item.PropertyChanged -= AttachmentOnPropertyChanged;
                    }
                }

                _attachments = next;
                _attachments.CollectionChanged += AttachmentsOnCollectionChanged;
                foreach (var item in _attachments)
                {
                    item.PropertyChanged += AttachmentOnPropertyChanged;
                }

                OnPropertyChanged();
                NotifyAttachmentsChanged();
            }
        }

        [IgnoreDataMember]
        public bool IsSelected
        {
            get => _isSelected;
            set => SetField(ref _isSelected, value);
        }

        [IgnoreDataMember]
        public bool IsDeleted => DeletedAt.HasValue;

        [IgnoreDataMember]
        public string DeletedLabel => DeletedAt.HasValue
            ? DeletedAt.Value.ToString("M月d日 HH:mm") + " 删除"
            : string.Empty;

        [IgnoreDataMember]
        public string DueLabel => DueDateFormatter.Format(this, DateTime.Now);

        [IgnoreDataMember]
        public string TimeZoneLabel => string.IsNullOrWhiteSpace(TimeZoneId)
            ? string.Empty
            : TimeZoneHelper.GetLabel(TimeZoneId);

        [IgnoreDataMember]
        public string DetailDueLabel => DueDateFormatter.FormatDetail(this, DateTime.Now);

        [IgnoreDataMember]
        public string DueRangeLabel => DueDateFormatter.Format(this, DateTime.Now);

        [IgnoreDataMember]
        public bool HasDueRange => DueDate.HasValue && DueEndDate.HasValue &&
                                   (DueAllDay ||
                                    DueEndDate.Value.Date > DueDate.Value.Date ||
                                    !string.IsNullOrEmpty(DueEndTime));

        [IgnoreDataMember]
        public string RowDateLabel => IsCompleted && CompletedAt.HasValue
            ? CompletedAt.Value.ToString("M月d日")
            : DueDateFormatter.FormatRow(this, DateTime.Now);

        [IgnoreDataMember]
        public DueTone RowDateTone => IsCompleted ? DueTone.None : DueTone;

        [IgnoreDataMember]
        public string DueEndDateText
        {
            get => DueEndDate.HasValue ? DueEndDate.Value.ToString("yyyy-MM-dd") : string.Empty;
            set
            {
                var text = (value ?? string.Empty).Trim();
                DueEndDate = DateTime.TryParse(text, out var parsed) ? parsed.Date : (DateTime?)null;
            }
        }

        [IgnoreDataMember]
        public string ReminderAtText
        {
            get => ReminderAt.HasValue ? DateTimePreferences.FormatDateTime(ReminderAt.Value) : string.Empty;
            set
            {
                var text = (value ?? string.Empty).Trim();
                ReminderAt = DateTimePreferences.TryParseDateTime(text, out var parsed)
                    ? parsed
                    : (DateTime?)null;
            }
        }

        public string DueDateText
        {
            get => DueDate.HasValue ? DueDate.Value.ToString("yyyy-MM-dd") : string.Empty;
            set
            {
                var text = (value ?? string.Empty).Trim();
                if (text.Length == 0)
                {
                    DueDate = null;
                    DueEndDate = null;
                    DueAllDay = false;
                    return;
                }

                if (DateTime.TryParse(text, out var parsed))
                {
                    DueDate = parsed.Date;
                }
                else
                {
                    OnPropertyChanged();
                }
            }
        }

        [IgnoreDataMember]
        public string TagsText
        {
            get => string.Join(" ", Tags);
            set
            {
                var incoming = (value ?? string.Empty)
                    .Split(new[] { ' ', ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim().TrimStart('#'))
                    .Where(x => x.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(20)
                    .ToList();

                Tags.Clear();
                foreach (var tag in incoming)
                {
                    Tags.Add(tag.Length > 24 ? tag.Substring(0, 24) : tag);
                }

                OnPropertyChanged();
            }
        }

        [IgnoreDataMember]
        public DueTone DueTone => DueDateFormatter.GetTone(this, DateTime.Now);

        [IgnoreDataMember]
        public bool HasDueDate => DueDate.HasValue;

        [IgnoreDataMember]
        public Guid ListIdPicker
        {
            get => ListId ?? Guid.Empty;
            set
            {
                ListId = value == Guid.Empty ? (Guid?)null : value;
                OnPropertyChanged();
            }
        }

        [IgnoreDataMember]
        public bool IsHighPriority => Priority == TaskPriority.High;

        [IgnoreDataMember]
        public string PriorityLabel
        {
            get
            {
                switch (Priority)
                {
                    case TaskPriority.High:
                        return "高";
                    case TaskPriority.Normal:
                        return "中";
                    case TaskPriority.Low:
                        return "低";
                    default:
                        return "无";
                }
            }
        }

        [IgnoreDataMember]
        public bool HasNotes => !string.IsNullOrWhiteSpace(Notes) ||
                                !string.IsNullOrWhiteSpace(NotesHtml);

        [IgnoreDataMember]
        public bool HasTags => Tags.Count > 0;

        [IgnoreDataMember]
        public bool HasSubtasks => Subtasks.Count > 0;

        [IgnoreDataMember]
        public string SubtaskSummary
        {
            get
            {
                var done = Subtasks.Count(x => x.IsDone);
                return done + "/" + Subtasks.Count;
            }
        }

        [IgnoreDataMember]
        public bool HasAttachments => Attachments.Count > 0;

        [IgnoreDataMember]
        public int AttachmentCount => Attachments.Count;

        [IgnoreDataMember]
        public bool HasMissingAttachments => Attachments.Any(x => x.IsMissing);

        [IgnoreDataMember]
        public bool HasUpdatedAttachments => Attachments.Any(x => x.HasUpdate);

        [IgnoreDataMember]
        public string AttachmentSummary => Attachments.Count == 1 ? "1 个文件" : Attachments.Count + " 个文件";

        [IgnoreDataMember]
        public string CompletedLabel => CompletedAt.HasValue ? CompletedAt.Value.ToString("M月d日 HH:mm") : string.Empty;

        [IgnoreDataMember]
        public string StatusText => IsDeleted ? "垃圾桶" : IsCompleted ? "已完成" : "待办";

        private void NotifyDueChanged()
        {
            OnPropertyChanged(nameof(DueLabel));
            OnPropertyChanged(nameof(DetailDueLabel));
            OnPropertyChanged(nameof(DueRangeLabel));
            OnPropertyChanged(nameof(HasDueRange));
            OnPropertyChanged(nameof(DueTone));
            OnPropertyChanged(nameof(HasDueDate));
            OnPropertyChanged(nameof(DueDateText));
            OnPropertyChanged(nameof(DueEndDateText));
            OnPropertyChanged(nameof(DueTimeText));
            OnPropertyChanged(nameof(DueEndTimeText));
            OnPropertyChanged(nameof(RowDateLabel));
            OnPropertyChanged(nameof(RowDateTone));
        }

        private void NotifyTagsChanged()
        {
            OnPropertyChanged(nameof(HasTags));
            OnPropertyChanged(nameof(TagsText));
        }

        private void NotifySubtasksChanged()
        {
            OnPropertyChanged(nameof(HasSubtasks));
            OnPropertyChanged(nameof(SubtaskSummary));
        }

        private void NotifyAttachmentsChanged()
        {
            OnPropertyChanged(nameof(HasAttachments));
            OnPropertyChanged(nameof(AttachmentCount));
            OnPropertyChanged(nameof(AttachmentSummary));
            OnPropertyChanged(nameof(HasMissingAttachments));
            OnPropertyChanged(nameof(HasUpdatedAttachments));
        }

        private void AttachCollectionEvents()
        {
            // Safe to call repeatedly: deserialization and normal setters may both pass through here.
            _tags.CollectionChanged -= TagsOnCollectionChanged;
            _subtasks.CollectionChanged -= SubtasksOnCollectionChanged;
            _attachments.CollectionChanged -= AttachmentsOnCollectionChanged;

            _tags.CollectionChanged += TagsOnCollectionChanged;
            _subtasks.CollectionChanged += SubtasksOnCollectionChanged;
            _attachments.CollectionChanged += AttachmentsOnCollectionChanged;

            foreach (var subtask in _subtasks)
            {
                subtask.PropertyChanged -= SubtaskOnPropertyChanged;
                subtask.PropertyChanged += SubtaskOnPropertyChanged;
            }

            foreach (var attachment in _attachments)
            {
                attachment.PropertyChanged -= AttachmentOnPropertyChanged;
                attachment.PropertyChanged += AttachmentOnPropertyChanged;
            }
        }

        private void TagsOnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            NotifyTagsChanged();
        }

        private void SubtasksOnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (Subtask item in e.OldItems)
                {
                    item.PropertyChanged -= SubtaskOnPropertyChanged;
                }
            }

            if (e.NewItems != null)
            {
                foreach (Subtask item in e.NewItems)
                {
                    item.PropertyChanged += SubtaskOnPropertyChanged;
                }
            }

            NotifySubtasksChanged();
        }

        private void AttachmentsOnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (Attachment item in e.OldItems)
                {
                    item.PropertyChanged -= AttachmentOnPropertyChanged;
                }
            }

            if (e.NewItems != null)
            {
                foreach (Attachment item in e.NewItems)
                {
                    item.PropertyChanged += AttachmentOnPropertyChanged;
                }
            }

            NotifyAttachmentsChanged();
        }

        private void SubtaskOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            OnPropertyChanged(nameof(SubtaskSummary));
        }

        private void AttachmentOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Attachment.IsMissing))
            {
                OnPropertyChanged(nameof(HasMissingAttachments));
            }

            if (e.PropertyName == nameof(Attachment.IsChanged))
            {
                OnPropertyChanged(nameof(HasUpdatedAttachments));
            }
        }

        public void Touch()
        {
            UpdatedAt = DateTime.Now;
        }

        public void NotifyTimeSensitiveChanged()
        {
            OnPropertyChanged(nameof(DueLabel));
            OnPropertyChanged(nameof(DetailDueLabel));
            OnPropertyChanged(nameof(DueTone));
            OnPropertyChanged(nameof(RowDateLabel));
            OnPropertyChanged(nameof(RowDateTone));
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            _tags = _tags ?? new ObservableCollection<string>();
            _subtasks = _subtasks ?? new ObservableCollection<Subtask>();
            _attachments = _attachments ?? new ObservableCollection<Attachment>();
            AttachCollectionEvents();
        }

        public override string ToString() => Title;
    }
}
