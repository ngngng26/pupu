using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class NoteItem : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _title = string.Empty;
        private string _contentHtml = string.Empty;
        private string _contentText = string.Empty;
        private ObservableCollection<string> _tags = new ObservableCollection<string>();
        private DateTime _createdAt = DateTime.Now;
        private DateTime _updatedAt = DateTime.Now;
        private bool _isPinned;
        private Guid? _listId = Guid.Empty;
        private TaskPriority _priority = TaskPriority.None;
        private string _taskType = ItemType.Note;
        private string _listColor = "#8A94A6";
        private ObservableCollection<NoteActivity> _activities = new ObservableCollection<NoteActivity>();

        public NoteItem()
        {
            _tags.CollectionChanged += (s, e) =>
            {
                OnPropertyChanged(nameof(TagsText));
                OnPropertyChanged(nameof(HasTags));
            };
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
            set
            {
                if (SetField(ref _title, (value ?? string.Empty).Trim()))
                {
                    OnPropertyChanged(nameof(DisplayTitle));
                }
            }
        }

        [DataMember(Order = 3)]
        public string ContentHtml
        {
            get => _contentHtml;
            set => SetField(ref _contentHtml, value ?? string.Empty);
        }

        [DataMember(Order = 4)]
        public string ContentText
        {
            get => _contentText;
            set
            {
                if (SetField(ref _contentText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(Excerpt));
                }
            }
        }

        [DataMember(Order = 5)]
        public ObservableCollection<string> Tags
        {
            get
            {
                if (_tags == null)
                {
                    _tags = new ObservableCollection<string>();
                    _tags.CollectionChanged += (s, e) =>
                    {
                        OnPropertyChanged(nameof(TagsText));
                        OnPropertyChanged(nameof(HasTags));
                    };
                }

                return _tags;
            }
            set
            {
                var next = value ?? new ObservableCollection<string>();
                if (ReferenceEquals(_tags, next))
                {
                    return;
                }

                _tags = next;
                _tags.CollectionChanged += (s, e) =>
                {
                    OnPropertyChanged(nameof(TagsText));
                    OnPropertyChanged(nameof(HasTags));
                };
                OnPropertyChanged(nameof(Tags));
                OnPropertyChanged(nameof(TagsText));
                OnPropertyChanged(nameof(HasTags));
            }
        }

        [DataMember(Order = 6)]
        public DateTime CreatedAt
        {
            get => _createdAt;
            set => SetField(ref _createdAt, value);
        }

        [DataMember(Order = 7)]
        public DateTime UpdatedAt
        {
            get => _updatedAt;
            set
            {
                if (SetField(ref _updatedAt, value))
                {
                    OnPropertyChanged(nameof(UpdatedLabel));
                }
            }
        }

        [DataMember(Order = 8)]
        public bool IsPinned
        {
            get => _isPinned;
            set => SetField(ref _isPinned, value);
        }

        [DataMember(Order = 9)]
        public Guid? ListId
        {
            get => _listId;
            set
            {
                if (SetField(ref _listId, value))
                {
                    OnPropertyChanged(nameof(ListLabel));
                }
            }
        }

        [DataMember(Order = 10)]
        public TaskPriority Priority
        {
            get => _priority;
            set
            {
                if (SetField(ref _priority, value))
                {
                    OnPropertyChanged(nameof(PriorityLabel));
                }
            }
        }

        [DataMember(Order = 11)]
        public string TaskType
        {
            get => _taskType;
            set => SetField(ref _taskType, (value ?? string.Empty).Trim());
        }

        [DataMember(Order = 12, EmitDefaultValue = false)]
        public ObservableCollection<NoteActivity> Activities
        {
            get
            {
                if (_activities == null)
                {
                    _activities = new ObservableCollection<NoteActivity>();
                }

                return _activities;
            }
            set => _activities = value ?? new ObservableCollection<NoteActivity>();
        }

        public void AddActivity(string userName, string action, string detail = null)
        {
            var text = (action ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return;
            }

            Activities.Insert(0, new NoteActivity
            {
                At = DateTime.Now,
                UserName = (userName ?? string.Empty).Trim(),
                Action = text,
                Detail = (detail ?? string.Empty).Trim()
            });

            while (Activities.Count > 200)
            {
                Activities.RemoveAt(Activities.Count - 1);
            }
        }

        [IgnoreDataMember]
        public string ListColor
        {
            get => _listColor;
            set => SetField(ref _listColor, string.IsNullOrWhiteSpace(value) ? "#8A94A6" : value);
        }

        [IgnoreDataMember]
        public string ListLabel { get; set; } = "收集箱";

        [IgnoreDataMember]
        public string PriorityLabel
        {
            get
            {
                switch (Priority)
                {
                    case TaskPriority.Low:
                        return "低优先级";
                    case TaskPriority.Normal:
                        return "中优先级";
                    case TaskPriority.High:
                        return "高优先级";
                    default:
                        return string.Empty;
                }
            }
        }

        [IgnoreDataMember]
        public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? "未命名笔记" : Title;

        [IgnoreDataMember]
        public string TypeLabel => ItemType.Note;

        [IgnoreDataMember]
        public string Excerpt
        {
            get
            {
                var text = (ContentText ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
                return text.Length > 90 ? text.Substring(0, 90) + "…" : text;
            }
        }

        [IgnoreDataMember]
        public string TagsText
        {
            get => string.Join(" ", Tags);
            set
            {
                var names = (value ?? string.Empty)
                    .Split(new[] { ' ', ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim())
                    .Where(x => x.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(20)
                    .ToList();
                Tags = new ObservableCollection<string>(names);
                Touch();
            }
        }

        [IgnoreDataMember]
        public bool HasTags => Tags.Count > 0;

        [IgnoreDataMember]
        public string UpdatedLabel => UpdatedAt.ToString("M月d日 HH:mm", CultureInfo.CurrentCulture);

        public void Touch()
        {
            UpdatedAt = DateTime.Now;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            _taskType = ItemType.Note;
            _tags = _tags ?? new ObservableCollection<string>();
            _activities = _activities ?? new ObservableCollection<NoteActivity>();
            _contentHtml = _contentHtml ?? string.Empty;
            _contentText = _contentText ?? string.Empty;
            if (!_listId.HasValue)
            {
                _listId = Guid.Empty;
            }
        }
    }
}
