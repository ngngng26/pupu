using System;
using System.Collections.ObjectModel;
using System.Runtime.Serialization;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    public enum FlowTriggerType
    {
        Manual,
        Directory,
        Container,
        Schedule
    }

    public enum FlowMonitorEvent
    {
        Any,
        Added,
        Changed,
        Removed
    }

    public enum FlowActionType
    {
        MoveFile,
        MapFile,
        RegexRename,
        ReadText,
        IfCondition,
        ShowMessage,
        CreateFileBox,
        RenameFileBox,
        RunProgram
    }

    public enum FlowConditionField
    {
        FilePath,
        FileName,
        FileExtension,
        FileExists,
        Text
    }

    public enum FlowConditionOperation
    {
        Exists,
        Equals,
        NotEquals,
        Contains,
        Matches,
        IsTrue
    }

    [DataContract]
    public sealed class FlowAction : ObservableObject
    {
        private FlowActionType _type = FlowActionType.MapFile;
        private string _sourcePath = string.Empty;
        private string _destinationDirectory = string.Empty;
        private Guid? _destinationContainerId;
        private string _pattern = string.Empty;
        private string _replacement = string.Empty;
        private int _maximumBytes = 65536;
        private FlowConditionField _conditionField = FlowConditionField.FileName;
        private FlowConditionOperation _conditionOperation = FlowConditionOperation.Contains;
        private string _conditionValue = string.Empty;
        private string _message = string.Empty;
        private string _boxName = string.Empty;
        private string _executable = string.Empty;
        private string _arguments = string.Empty;
        private string _workingDirectory = string.Empty;
        private bool _waitForExit;

        [DataMember(Order = 1)]
        public FlowActionType Type
        {
            get => _type;
            set
            {
                if (SetField(ref _type, value))
                {
                    OnPropertyChanged(nameof(TypeLabel));
                }
            }
        }

        [DataMember(Order = 2)]
        public string SourcePath
        {
            get => _sourcePath;
            set => SetField(ref _sourcePath, value ?? string.Empty);
        }

        [DataMember(Order = 3)]
        public string DestinationDirectory
        {
            get => _destinationDirectory;
            set => SetField(ref _destinationDirectory, value ?? string.Empty);
        }

        [DataMember(Order = 4)]
        public Guid? DestinationContainerId
        {
            get => _destinationContainerId;
            set => SetField(ref _destinationContainerId, value);
        }

        [DataMember(Order = 5)]
        public string Pattern
        {
            get => _pattern;
            set => SetField(ref _pattern, value ?? string.Empty);
        }

        [DataMember(Order = 6)]
        public string Replacement
        {
            get => _replacement;
            set => SetField(ref _replacement, value ?? string.Empty);
        }

        [DataMember(Order = 7)]
        public int MaximumBytes
        {
            get => _maximumBytes;
            set => SetField(ref _maximumBytes, Math.Max(0, Math.Min(10 * 1024 * 1024, value)));
        }

        [DataMember(Order = 8)]
        public FlowConditionField ConditionField
        {
            get => _conditionField;
            set => SetField(ref _conditionField, value);
        }

        [DataMember(Order = 9)]
        public FlowConditionOperation ConditionOperation
        {
            get => _conditionOperation;
            set => SetField(ref _conditionOperation, value);
        }

        [DataMember(Order = 10)]
        public string ConditionValue
        {
            get => _conditionValue;
            set => SetField(ref _conditionValue, value ?? string.Empty);
        }

        [DataMember(Order = 11)]
        public string Message
        {
            get => _message;
            set => SetField(ref _message, value ?? string.Empty);
        }

        [DataMember(Order = 12)]
        public string BoxName
        {
            get => _boxName;
            set => SetField(ref _boxName, value ?? string.Empty);
        }

        [DataMember(Order = 13)]
        public string Executable
        {
            get => _executable;
            set => SetField(ref _executable, value ?? string.Empty);
        }

        [DataMember(Order = 14)]
        public string Arguments
        {
            get => _arguments;
            set => SetField(ref _arguments, value ?? string.Empty);
        }

        [DataMember(Order = 15)]
        public string WorkingDirectory
        {
            get => _workingDirectory;
            set => SetField(ref _workingDirectory, value ?? string.Empty);
        }

        [DataMember(Order = 16)]
        public bool WaitForExit
        {
            get => _waitForExit;
            set => SetField(ref _waitForExit, value);
        }

        [IgnoreDataMember]
        public string TypeLabel
        {
            get
            {
                switch (Type)
                {
                    case FlowActionType.MoveFile: return "移动文件";
                    case FlowActionType.MapFile: return "收入收纳盒";
                    case FlowActionType.RegexRename: return "正则重命名";
                    case FlowActionType.ReadText: return "读取文本";
                    case FlowActionType.IfCondition: return "条件判断";
                    case FlowActionType.ShowMessage: return "显示提示";
                    case FlowActionType.CreateFileBox: return "新建收纳盒";
                    case FlowActionType.RenameFileBox: return "重命名收纳盒";
                    default: return "运行程序";
                }
            }
        }
    }

    [DataContract]
    public sealed class FlowDefinition : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _name = "新建自动整理";
        private bool _enabled = true;
        private FlowTriggerType _triggerType = FlowTriggerType.Manual;
        private string _directoryPath = string.Empty;
        private Guid? _containerId;
        private FlowMonitorEvent _monitorEvent = FlowMonitorEvent.Any;
        private string _nameRegex = string.Empty;
        private int _intervalSeconds = 30;
        private bool _includeSubdirectories = true;
        private int _scheduleHour = 9;
        private int _scheduleMinute;
        private DateTime? _lastRunAt;
        private string _lastResult = string.Empty;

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
            set => SetField(ref _name, string.IsNullOrWhiteSpace(value) ? "未命名自动整理" : value.Trim());
        }

        [DataMember(Order = 3)]
        public bool Enabled
        {
            get => _enabled;
            set => SetField(ref _enabled, value);
        }

        [DataMember(Order = 4)]
        public FlowTriggerType TriggerType
        {
            get => _triggerType;
            set
            {
                if (SetField(ref _triggerType, value))
                {
                    OnPropertyChanged(nameof(TriggerLabel));
                }
            }
        }

        [DataMember(Order = 5)]
        public string DirectoryPath
        {
            get => _directoryPath;
            set => SetField(ref _directoryPath, value ?? string.Empty);
        }

        [DataMember(Order = 6)]
        public Guid? ContainerId
        {
            get => _containerId;
            set => SetField(ref _containerId, value);
        }

        [DataMember(Order = 7)]
        public FlowMonitorEvent MonitorEvent
        {
            get => _monitorEvent;
            set => SetField(ref _monitorEvent, value);
        }

        [DataMember(Order = 8)]
        public string NameRegex
        {
            get => _nameRegex;
            set => SetField(ref _nameRegex, value ?? string.Empty);
        }

        [DataMember(Order = 9)]
        public int IntervalSeconds
        {
            get => _intervalSeconds;
            set => SetField(ref _intervalSeconds, Math.Max(5, Math.Min(86400, value)));
        }

        [DataMember(Order = 10)]
        public int ScheduleHour
        {
            get => _scheduleHour;
            set => SetField(ref _scheduleHour, Math.Max(0, Math.Min(23, value)));
        }

        [DataMember(Order = 15)]
        public bool IncludeSubdirectories
        {
            get => _includeSubdirectories;
            set => SetField(ref _includeSubdirectories, value);
        }

        [DataMember(Order = 11)]
        public int ScheduleMinute
        {
            get => _scheduleMinute;
            set => SetField(ref _scheduleMinute, Math.Max(0, Math.Min(59, value)));
        }

        [DataMember(Order = 12)]
        public ObservableCollection<FlowAction> Actions { get; set; } =
            new ObservableCollection<FlowAction>();

        [DataMember(Order = 13)]
        public DateTime? LastRunAt
        {
            get => _lastRunAt;
            set
            {
                if (SetField(ref _lastRunAt, value))
                {
                    OnPropertyChanged(nameof(LastRunText));
                }
            }
        }

        [DataMember(Order = 14)]
        public string LastResult
        {
            get => _lastResult;
            set => SetField(ref _lastResult, value ?? string.Empty);
        }

        [IgnoreDataMember]
        public string TriggerLabel
        {
            get
            {
                switch (TriggerType)
                {
                    case FlowTriggerType.Directory: return "目录监控";
                    case FlowTriggerType.Container: return "收纳盒监控";
                    case FlowTriggerType.Schedule: return "定时触发";
                    default: return "手动触发";
                }
            }
        }

        [IgnoreDataMember]
        public string LastRunText => LastRunAt.HasValue
            ? LastRunAt.Value.ToString("MM-dd HH:mm") + " · " + LastResult
            : "尚未运行";

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            _includeSubdirectories = true;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            _name = string.IsNullOrWhiteSpace(_name) ? "未命名自动整理" : _name.Trim();
            _directoryPath = _directoryPath ?? string.Empty;
            _nameRegex = _nameRegex ?? string.Empty;
            _lastResult = _lastResult ?? string.Empty;
            Actions = Actions ?? new ObservableCollection<FlowAction>();
        }
    }
}
