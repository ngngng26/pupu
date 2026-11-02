using System;
using System.Collections.ObjectModel;
using System.Runtime.Serialization;
using TaskPupu.Core.Services;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class TaskTemplate : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _name = "默认任务模板";

        [DataMember(Order = 15)]
        public Guid Id
        {
            get => _id;
            set => _id = value == Guid.Empty ? Guid.NewGuid() : value;
        }

        [DataMember(Order = 14)]
        public string Name
        {
            get => _name;
            set => SetField(ref _name, string.IsNullOrWhiteSpace(value) ? "未命名任务模板" : value.Trim());
        }

        [DataMember(Order = 1)]
        public bool Enabled { get; set; }

        [DataMember(Order = 2)]
        public Guid? ListId { get; set; }

        [DataMember(Order = 3)]
        public TaskPriority Priority { get; set; } = TaskPriority.None;

        [DataMember(Order = 4)]
        public int? DueOffsetDays { get; set; }

        [DataMember(Order = 5)]
        public string DueTime { get; set; } = string.Empty;

        [IgnoreDataMember]
        public string DueTimeText
        {
            get => DateTimePreferences.FormatTime(DueTime);
            set => DueTime = DateTimePreferences.NormalizeTime(value);
        }

        [DataMember(Order = 6)]
        public string TagsText { get; set; } = string.Empty;

        [DataMember(Order = 7)]
        public string Notes { get; set; } = string.Empty;

        [DataMember(Order = 8)]
        public string SubtasksText { get; set; } = string.Empty;

        [DataMember(Order = 9)]
        public string TaskType { get; set; } = string.Empty;

        [DataMember(Order = 10)]
        public int? DueEndOffsetDays { get; set; }

        [DataMember(Order = 11)]
        public string DueEndTime { get; set; } = string.Empty;

        [IgnoreDataMember]
        public string DueEndTimeText
        {
            get => DateTimePreferences.FormatTime(DueEndTime);
            set => DueEndTime = DateTimePreferences.NormalizeTime(value);
        }

        [DataMember(Order = 12)]
        public bool DueAllDay { get; set; }

        [DataMember(Order = 13)]
        public string NotesHtml { get; set; } = string.Empty;

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            if (_id == Guid.Empty)
            {
                _id = Guid.NewGuid();
            }

            _name = string.IsNullOrWhiteSpace(_name) ? "默认任务模板" : _name.Trim();
            DueTime = DueTime ?? string.Empty;
            TagsText = TagsText ?? string.Empty;
            Notes = Notes ?? string.Empty;
            SubtasksText = SubtasksText ?? string.Empty;
            TaskType = TaskType ?? string.Empty;
            DueEndTime = DueEndTime ?? string.Empty;
            NotesHtml = NotesHtml ?? string.Empty;
        }

        public override string ToString() => string.IsNullOrWhiteSpace(Name) ? "任务模板" : Name;
    }
}
