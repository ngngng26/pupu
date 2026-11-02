using System;
using System.Runtime.Serialization;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class TaskList : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _name = string.Empty;
        private string _color = "#E8663C";
        private int _openCount;
        private bool _isActive;
        private bool _isPinned;
        private bool _isArchived;
        private string _folderName = string.Empty;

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
        public string Color
        {
            get => _color;
            set => SetField(ref _color, string.IsNullOrWhiteSpace(value) ? "#E8663C" : value.Trim());
        }

        [DataMember(Order = 4)]
        public bool IsPinned
        {
            get => _isPinned;
            set => SetField(ref _isPinned, value);
        }

        [DataMember(Order = 5)]
        public bool IsArchived
        {
            get => _isArchived;
            set => SetField(ref _isArchived, value);
        }

        [DataMember(Order = 6)]
        public string FolderName
        {
            get => _folderName;
            set
            {
                if (SetField(ref _folderName, (value ?? string.Empty).Trim()))
                {
                    OnPropertyChanged(nameof(HasFolder));
                }
            }
        }

        [IgnoreDataMember]
        public bool HasFolder => !string.IsNullOrWhiteSpace(FolderName);

        [IgnoreDataMember]
        public int OpenCount
        {
            get => _openCount;
            set => SetField(ref _openCount, value);
        }

        [IgnoreDataMember]
        public bool IsActive
        {
            get => _isActive;
            set => SetField(ref _isActive, value);
        }

        public override string ToString() => Name;
    }
}
