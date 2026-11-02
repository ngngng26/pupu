using System;
using System.IO;
using System.Runtime.Serialization;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class TaskReminderProfile : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _name = string.Empty;
        private string _soundPath = string.Empty;
        private string _backgroundPath = string.Empty;
        private string _popupText = string.Empty;
        private string _legacyTaskType;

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
            set
            {
                if (SetField(ref _name, (value ?? string.Empty).Trim()))
                {
                    OnPropertyChanged(nameof(DisplayName));
                }
            }
        }

        [DataMember(Order = 3)]
        public string SoundPath
        {
            get => _soundPath;
            set
            {
                if (SetField(ref _soundPath, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasCustomSound));
                    OnPropertyChanged(nameof(SoundLabel));
                }
            }
        }

        [DataMember(Order = 4)]
        public string BackgroundPath
        {
            get => _backgroundPath;
            set
            {
                if (SetField(ref _backgroundPath, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasCustomBackground));
                    OnPropertyChanged(nameof(BackgroundLabel));
                }
            }
        }

        [DataMember(Order = 5)]
        public string PopupText
        {
            get => _popupText;
            set => SetField(ref _popupText, value ?? string.Empty);
        }

        /// <summary>
        /// Old data stored one reminder profile per task type. Keep reading the
        /// property so existing custom sounds and backgrounds survive the
        /// upgrade, then migrate it into <see cref="Name"/>.
        /// </summary>
        [DataMember(Name = "TaskType", Order = 6, EmitDefaultValue = false)]
        public string LegacyTaskType
        {
            get => _legacyTaskType;
            set => _legacyTaskType = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        [IgnoreDataMember]
        public string DisplayName => string.IsNullOrWhiteSpace(Name) ? "默认提醒" : Name;

        [IgnoreDataMember]
        public bool HasCustomSound => !string.IsNullOrWhiteSpace(SoundPath);

        [IgnoreDataMember]
        public bool HasCustomBackground => !string.IsNullOrWhiteSpace(BackgroundPath);

        [IgnoreDataMember]
        public string SoundLabel => HasCustomSound ? Path.GetFileName(SoundPath) : "系统提示音";

        [IgnoreDataMember]
        public string BackgroundLabel => HasCustomBackground ? Path.GetFileName(BackgroundPath) : "默认弹窗背景";

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            if (_id == Guid.Empty)
            {
                _id = Guid.NewGuid();
            }

            if (string.IsNullOrWhiteSpace(_name))
            {
                _name = string.IsNullOrWhiteSpace(_legacyTaskType)
                    ? "默认提醒"
                    : _legacyTaskType.Trim();
            }

            _legacyTaskType = null;
            _soundPath = _soundPath ?? string.Empty;
            _backgroundPath = _backgroundPath ?? string.Empty;
            _popupText = _popupText ?? string.Empty;
        }

        public override string ToString() => DisplayName;
    }
}
