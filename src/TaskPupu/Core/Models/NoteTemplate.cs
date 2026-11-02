using System;
using System.Runtime.Serialization;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class NoteTemplate : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _name = string.Empty;
        private string _title = string.Empty;
        private string _tagsText = string.Empty;
        private string _content = string.Empty;
        private string _contentHtml = string.Empty;
        private Guid _listId = Guid.Empty;
        private TaskPriority _priority = TaskPriority.None;
        private bool _isPinned;

        [DataMember(Order = 1)]
        public Guid Id
        {
            get => _id;
            set => SetField(ref _id, value == Guid.Empty ? Guid.NewGuid() : value);
        }

        [DataMember(Order = 2)]
        public string Name
        {
            get => _name;
            set => SetField(ref _name, (value ?? string.Empty).Trim());
        }

        [DataMember(Order = 3)]
        public string Title
        {
            get => _title;
            set => SetField(ref _title, (value ?? string.Empty).Trim());
        }

        [DataMember(Order = 4)]
        public string TagsText
        {
            get => _tagsText;
            set => SetField(ref _tagsText, (value ?? string.Empty).Trim());
        }

        [DataMember(Order = 5)]
        public string Content
        {
            get => _content;
            set => SetField(ref _content, value ?? string.Empty);
        }

        /// <summary>
        /// Rich content captured from an existing note. When set it takes
        /// precedence over the plain <see cref="Content"/> text.
        /// </summary>
        [DataMember(Order = 6, EmitDefaultValue = false)]
        public string ContentHtml
        {
            get => _contentHtml;
            set => SetField(ref _contentHtml, value ?? string.Empty);
        }

        [DataMember(Order = 7)]
        public Guid ListId
        {
            get => _listId;
            set => SetField(ref _listId, value);
        }

        [DataMember(Order = 8)]
        public TaskPriority Priority
        {
            get => _priority;
            set => SetField(ref _priority, value);
        }

        [DataMember(Order = 9)]
        public bool IsPinned
        {
            get => _isPinned;
            set => SetField(ref _isPinned, value);
        }

        public override string ToString() => string.IsNullOrWhiteSpace(Name) ? "未命名模板" : Name;
    }
}
