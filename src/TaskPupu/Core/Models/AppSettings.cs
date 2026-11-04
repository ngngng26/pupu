using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class AppSettings : ObservableObject
    {
        private ThemeMode _theme = ThemeMode.Auto;
        private SortMode _sort = SortMode.Manual;
        private double _windowWidth = 1600;
        private double _windowHeight = 940;
        private string _backgroundImagePath = string.Empty;
        private bool _showLists = true;
        private bool _showTags = true;
        private bool _showFilters = true;
        private bool _showQuickAddModule = true;
        private bool _showCompletedGroup = true;
        private bool _showDetailNotes = true;
        private bool _showDetailSubtasks = true;
        private bool _showDetailAttachments = true;
        private TaskTemplate _taskTemplate = new TaskTemplate();
        private ObservableCollection<TaskTemplate> _taskTemplates = new ObservableCollection<TaskTemplate>();
        private bool _showRail = true;
        private bool _railOnRight;
        private bool _monitorLinkedFiles = true;
        private bool _remindersEnabled = true;
        private ObservableCollection<TaskReminderProfile> _reminderProfiles = new ObservableCollection<TaskReminderProfile>();
        private string _avatarImagePath = string.Empty;
        private string _userName = string.Empty;
        private ObservableCollection<string> _quickTimeRanges = new ObservableCollection<string>
        {
            "09:00-10:00",
            "14:00-15:00",
            "18:00-19:00",
            "20:00-21:30"
        };
        private ObservableCollection<RailItemSetting> _railItemSettings = CreateDefaultRailItems();
        // Task types are fixed now (任务 / 笔记). The collection is kept only so
        // older data files can still be read; it is cleared during normalization.
        private ObservableCollection<string> _taskTypes = new ObservableCollection<string>();
        private ObservableCollection<NoteTemplate> _noteTemplates = CreateDefaultNoteTemplates();
        private bool? _notesSectionExpanded = true;
        private ObservableCollection<string> _tagOrder = new ObservableCollection<string>();
        private ObservableCollection<string> _filterOrder = new ObservableCollection<string>();
        private string _shortcutNewTask = "Ctrl+N";
        private string _shortcutSearch = "Ctrl+F";
        private string _shortcutToday = "Ctrl+T";
        private string _shortcutToggleSidebar = "Ctrl+B";
        private bool _use12HourTime;
        private int _weekStartDay = 1;
        private bool _showLunarCalendar = true;
        private bool _showWeekNumbers;
        private bool _showHolidayAdjustments;
        private bool _timeZoneEnabled;
        private string _timeZoneId = string.Empty;
        private int _focusMinutes = 20;
        private bool _focusSoundEnabled = true;
        private int _focusShortBreakMinutes = 5;
        private int _focusLongBreakMinutes = 15;
        private int _focusLongBreakInterval = 4;
        private bool _focusAutoStartNext;
        private bool _focusAutoStartBreak;
        private Guid? _focusEndReminderProfileId;
        private Guid? _focusBreakReminderProfileId;
        private int _focusMiniStyle;
        private int _focusMiniTheme;
        private double _focusMiniOpacity = 0.94;
        private bool _focusMiniAutoOpen;
        private bool _aiTaskEnabled = true;
        private string _aiEndpoint = "https://api.deepseek.com/v1/chat/completions";
        private string _aiModel = "deepseek-chat";
        private string _aiApiKey = string.Empty;

        [DataMember(Order = 1)]
        public ThemeMode Theme
        {
            get => _theme;
            set => SetField(ref _theme, value);
        }

        [DataMember(Order = 2)]
        public SortMode Sort
        {
            get => _sort;
            set => SetField(ref _sort, value);
        }

        [DataMember(Order = 3)]
        public double WindowWidth
        {
            get => _windowWidth;
            set => SetField(ref _windowWidth, value < 1180 ? 1600 : value);
        }

        [DataMember(Order = 4)]
        public double WindowHeight
        {
            get => _windowHeight;
            set => SetField(ref _windowHeight, value < 720 ? 940 : value);
        }

        [DataMember(Order = 5)]
        public string BackgroundImagePath
        {
            get => _backgroundImagePath;
            set => SetField(ref _backgroundImagePath, value ?? string.Empty);
        }

        [DataMember(Order = 6)]
        public bool ShowLists
        {
            get => _showLists;
            set => SetField(ref _showLists, value);
        }

        [DataMember(Order = 7)]
        public bool ShowTags
        {
            get => _showTags;
            set => SetField(ref _showTags, value);
        }

        [DataMember(Order = 8)]
        public bool ShowFilters
        {
            get => _showFilters;
            set => SetField(ref _showFilters, value);
        }

        [DataMember(Order = 9)]
        public bool ShowQuickAddModule
        {
            get => _showQuickAddModule;
            set => SetField(ref _showQuickAddModule, value);
        }

        [DataMember(Order = 10)]
        public bool ShowCompletedGroup
        {
            get => _showCompletedGroup;
            set => SetField(ref _showCompletedGroup, value);
        }

        [DataMember(Order = 11)]
        public bool ShowDetailNotes
        {
            get => _showDetailNotes;
            set => SetField(ref _showDetailNotes, value);
        }

        [DataMember(Order = 12)]
        public bool ShowDetailSubtasks
        {
            get => _showDetailSubtasks;
            set => SetField(ref _showDetailSubtasks, value);
        }

        [DataMember(Order = 13)]
        public bool ShowDetailAttachments
        {
            get => _showDetailAttachments;
            set => SetField(ref _showDetailAttachments, value);
        }

        [DataMember(Order = 14)]
        public TaskTemplate TaskTemplate
        {
            get => _taskTemplate;
            set => SetField(ref _taskTemplate, value ?? new TaskTemplate());
        }

        [DataMember(Order = 15)]
        public bool ShowRail
        {
            get => _showRail;
            set => SetField(ref _showRail, value);
        }

        [DataMember(Order = 16)]
        public bool RailOnRight
        {
            get => _railOnRight;
            set => SetField(ref _railOnRight, value);
        }

        [DataMember(Order = 17)]
        public string AvatarImagePath
        {
            get => _avatarImagePath;
            set => SetField(ref _avatarImagePath, value ?? string.Empty);
        }

        [DataMember(Order = 18)]
        public ObservableCollection<string> QuickTimeRanges
        {
            get => _quickTimeRanges;
            set => SetField(ref _quickTimeRanges, value ?? new ObservableCollection<string>());
        }

        [DataMember(Order = 19)]
        public ObservableCollection<RailItemSetting> RailItemSettings
        {
            get => _railItemSettings;
            set => SetField(ref _railItemSettings, value ?? CreateDefaultRailItems());
        }

        [DataMember(Order = 20)]
        public ObservableCollection<string> TaskTypes
        {
            get => _taskTypes;
            set => SetField(ref _taskTypes, value ?? new ObservableCollection<string>());
        }

        [DataMember(Order = 21)]
        public bool MonitorLinkedFiles
        {
            get => _monitorLinkedFiles;
            set => SetField(ref _monitorLinkedFiles, value);
        }

        [DataMember(Order = 22)]
        public bool RemindersEnabled
        {
            get => _remindersEnabled;
            set => SetField(ref _remindersEnabled, value);
        }

        [DataMember(Order = 23)]
        public ObservableCollection<TaskReminderProfile> ReminderProfiles
        {
            get => _reminderProfiles;
            set => SetField(ref _reminderProfiles, value ?? new ObservableCollection<TaskReminderProfile>());
        }

        [DataMember(Order = 24)]
        public ObservableCollection<NoteTemplate> NoteTemplates
        {
            get => _noteTemplates;
            set => SetField(ref _noteTemplates, value ?? CreateDefaultNoteTemplates());
        }

        [DataMember(Order = 25)]
        public ObservableCollection<string> TagOrder
        {
            get => _tagOrder;
            set => SetField(ref _tagOrder, value ?? new ObservableCollection<string>());
        }

        [DataMember(Order = 26)]
        public ObservableCollection<string> FilterOrder
        {
            get => _filterOrder;
            set => SetField(ref _filterOrder, value ?? new ObservableCollection<string>());
        }

        [DataMember(Order = 28)]
        public string ShortcutNewTask
        {
            get => _shortcutNewTask;
            set => SetField(ref _shortcutNewTask, value ?? string.Empty);
        }

        [DataMember(Order = 29)]
        public string ShortcutSearch
        {
            get => _shortcutSearch;
            set => SetField(ref _shortcutSearch, value ?? string.Empty);
        }

        [DataMember(Order = 30)]
        public string ShortcutToday
        {
            get => _shortcutToday;
            set => SetField(ref _shortcutToday, value ?? string.Empty);
        }

        [DataMember(Order = 31)]
        public string ShortcutToggleSidebar
        {
            get => _shortcutToggleSidebar;
            set => SetField(ref _shortcutToggleSidebar, value ?? string.Empty);
        }

        [DataMember(Order = 32)]
        public bool NotesSectionExpanded
        {
            get => _notesSectionExpanded ?? true;
            set => SetField(ref _notesSectionExpanded, value);
        }

        [DataMember(Order = 33)]
        public string UserName
        {
            get => _userName;
            set => SetField(ref _userName, (value ?? string.Empty).Trim());
        }

        [DataMember(Order = 34)]
        public ObservableCollection<TaskTemplate> TaskTemplates
        {
            get => _taskTemplates;
            set => SetField(ref _taskTemplates, value ?? new ObservableCollection<TaskTemplate>());
        }

        [DataMember(Order = 35)]
        public bool Use12HourTime
        {
            get => _use12HourTime;
            set => SetField(ref _use12HourTime, value);
        }

        [DataMember(Order = 36)]
        public int WeekStartDay
        {
            get => _weekStartDay;
            set => SetField(ref _weekStartDay, value < 0 || value > 6 ? 1 : value);
        }

        [DataMember(Order = 37)]
        public bool ShowLunarCalendar
        {
            get => _showLunarCalendar;
            set => SetField(ref _showLunarCalendar, value);
        }

        [DataMember(Order = 38)]
        public bool ShowWeekNumbers
        {
            get => _showWeekNumbers;
            set => SetField(ref _showWeekNumbers, value);
        }

        [DataMember(Order = 39)]
        public bool ShowHolidayAdjustments
        {
            get => _showHolidayAdjustments;
            set => SetField(ref _showHolidayAdjustments, value);
        }

        [DataMember(Order = 40)]
        public bool TimeZoneEnabled
        {
            get => _timeZoneEnabled;
            set => SetField(ref _timeZoneEnabled, value);
        }

        [DataMember(Order = 41)]
        public string TimeZoneId
        {
            get => _timeZoneId;
            set => SetField(ref _timeZoneId, (value ?? string.Empty).Trim());
        }

        [DataMember(Order = 42)]
        public int FocusMinutes
        {
            get => _focusMinutes;
            set => SetField(ref _focusMinutes, value < 5 || value > 180 ? 20 : value);
        }

        [DataMember(Order = 43)]
        public bool FocusSoundEnabled
        {
            get => _focusSoundEnabled;
            set => SetField(ref _focusSoundEnabled, value);
        }

        [DataMember(Order = 44)]
        public int FocusShortBreakMinutes
        {
            get => _focusShortBreakMinutes;
            set => SetField(ref _focusShortBreakMinutes, value < 1 || value > 60 ? 5 : value);
        }

        [DataMember(Order = 45)]
        public int FocusLongBreakMinutes
        {
            get => _focusLongBreakMinutes;
            set => SetField(ref _focusLongBreakMinutes, value < 1 || value > 120 ? 15 : value);
        }

        [DataMember(Order = 46)]
        public int FocusLongBreakInterval
        {
            get => _focusLongBreakInterval;
            set => SetField(ref _focusLongBreakInterval, value < 1 || value > 12 ? 4 : value);
        }

        [DataMember(Order = 47)]
        public bool FocusAutoStartNext
        {
            get => _focusAutoStartNext;
            set => SetField(ref _focusAutoStartNext, value);
        }

        [DataMember(Order = 48)]
        public bool FocusAutoStartBreak
        {
            get => _focusAutoStartBreak;
            set => SetField(ref _focusAutoStartBreak, value);
        }

        [DataMember(Order = 49)]
        public Guid? FocusEndReminderProfileId
        {
            get => _focusEndReminderProfileId;
            set => SetField(ref _focusEndReminderProfileId, value);
        }

        [DataMember(Order = 50)]
        public Guid? FocusBreakReminderProfileId
        {
            get => _focusBreakReminderProfileId;
            set => SetField(ref _focusBreakReminderProfileId, value);
        }

        [DataMember(Order = 51)]
        public int FocusMiniStyle
        {
            get => _focusMiniStyle;
            set => SetField(ref _focusMiniStyle, value < 0 || value > 2 ? 0 : value);
        }

        [DataMember(Order = 52)]
        public int FocusMiniTheme
        {
            get => _focusMiniTheme;
            set => SetField(ref _focusMiniTheme, value < 0 || value > 2 ? 0 : value);
        }

        [DataMember(Order = 53)]
        public double FocusMiniOpacity
        {
            get => _focusMiniOpacity;
            set => SetField(ref _focusMiniOpacity, Math.Max(0.35, Math.Min(1.0, value)));
        }

        [DataMember(Order = 54)]
        public bool FocusMiniAutoOpen
        {
            get => _focusMiniAutoOpen;
            set => SetField(ref _focusMiniAutoOpen, value);
        }

        [DataMember(Order = 55)]
        public bool AiTaskEnabled
        {
            get => _aiTaskEnabled;
            set => SetField(ref _aiTaskEnabled, value);
        }

        [DataMember(Order = 56)]
        public string AiEndpoint
        {
            get => _aiEndpoint;
            set => SetField(ref _aiEndpoint,
                string.IsNullOrWhiteSpace(value) ? "https://api.deepseek.com/v1/chat/completions" : value.Trim());
        }

        [DataMember(Order = 57)]
        public string AiModel
        {
            get => _aiModel;
            set => SetField(ref _aiModel, string.IsNullOrWhiteSpace(value) ? "deepseek-chat" : value.Trim());
        }

        [DataMember(Order = 58)]
        public string AiApiKeyProtected { get; set; } = string.Empty;

        [IgnoreDataMember]
        public string AiApiKey
        {
            get => _aiApiKey;
            set
            {
                if (!SetField(ref _aiApiKey, value ?? string.Empty))
                {
                    return;
                }

                AiApiKeyProtected = ProtectAiKey(_aiApiKey);
                OnPropertyChanged(nameof(AiApiKeyProtected));
            }
        }

        private static string ProtectAiKey(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            try
            {
                var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null,
                    DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(bytes);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string UnprotectAiKey(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            try
            {
                var bytes = ProtectedData.Unprotect(Convert.FromBase64String(value), null,
                    DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                return string.Empty;
            }
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            // DataContract does not run field initializers for missing members.
            _weekStartDay = 1;
            _showLunarCalendar = true;
            _timeZoneId = string.Empty;
            _focusMinutes = 20;
            _focusSoundEnabled = true;
            _focusShortBreakMinutes = 5;
            _focusLongBreakMinutes = 15;
            _focusLongBreakInterval = 4;
            _focusMiniOpacity = 0.94;
            _aiTaskEnabled = true;
            _aiEndpoint = "https://api.deepseek.com/v1/chat/completions";
            _aiModel = "deepseek-chat";
            _aiApiKey = string.Empty;
            AiApiKeyProtected = string.Empty;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            QuickTimeRanges = QuickTimeRanges ?? new ObservableCollection<string>();
            RailItemSettings = RailItemSettings ?? CreateDefaultRailItems();
            // Types are fixed (任务 / 笔记); drop legacy custom task types.
            TaskTypes = new ObservableCollection<string>();
            ReminderProfiles = ReminderProfiles ?? new ObservableCollection<TaskReminderProfile>();
            if (FocusEndReminderProfileId == null && ReminderProfiles.Count > 0)
            {
                FocusEndReminderProfileId = ReminderProfiles[0].Id;
            }
            if (FocusBreakReminderProfileId == null && ReminderProfiles.Count > 0)
            {
                FocusBreakReminderProfileId = ReminderProfiles[0].Id;
            }
            NoteTemplates = NoteTemplates ?? CreateDefaultNoteTemplates();
            TaskTemplates = TaskTemplates ?? new ObservableCollection<TaskTemplate>();
            if (TaskTemplates.Count == 0)
            {
                TaskTemplates.Add(TaskTemplate ?? new TaskTemplate());
            }

            var savedDefault = TaskTemplate;
            TaskTemplate = savedDefault == null
                ? TaskTemplates[0]
                : TaskTemplates.FirstOrDefault(x => x != null && x.Id == savedDefault.Id)
                  ?? TaskTemplates[0];
            TagOrder = TagOrder ?? new ObservableCollection<string>();
            FilterOrder = FilterOrder ?? new ObservableCollection<string>();
            ShortcutNewTask = ShortcutNewTask ?? "Ctrl+N";
            ShortcutSearch = ShortcutSearch ?? "Ctrl+F";
            ShortcutToday = ShortcutToday ?? "Ctrl+T";
            ShortcutToggleSidebar = ShortcutToggleSidebar ?? "Ctrl+B";
            _notesSectionExpanded = _notesSectionExpanded ?? true;
            _userName = _userName ?? string.Empty;
            _weekStartDay = _weekStartDay < 0 || _weekStartDay > 6 ? 1 : _weekStartDay;
            _timeZoneId = _timeZoneId ?? string.Empty;
            _focusMinutes = _focusMinutes < 5 || _focusMinutes > 180 ? 20 : _focusMinutes;
            _focusShortBreakMinutes = _focusShortBreakMinutes < 1 || _focusShortBreakMinutes > 60 ? 5 : _focusShortBreakMinutes;
            _focusLongBreakMinutes = _focusLongBreakMinutes < 1 || _focusLongBreakMinutes > 120 ? 15 : _focusLongBreakMinutes;
            _focusLongBreakInterval = _focusLongBreakInterval < 1 || _focusLongBreakInterval > 12 ? 4 : _focusLongBreakInterval;
            _focusMiniStyle = _focusMiniStyle < 0 || _focusMiniStyle > 2 ? 0 : _focusMiniStyle;
            _focusMiniTheme = _focusMiniTheme < 0 || _focusMiniTheme > 2 ? 0 : _focusMiniTheme;
            _focusMiniOpacity = Math.Max(0.35, Math.Min(1.0, _focusMiniOpacity));
            _aiEndpoint = string.IsNullOrWhiteSpace(_aiEndpoint)
                ? "https://api.deepseek.com/v1/chat/completions"
                : _aiEndpoint.Trim();
            _aiModel = string.IsNullOrWhiteSpace(_aiModel) ? "deepseek-chat" : _aiModel.Trim();
            AiApiKeyProtected = AiApiKeyProtected ?? string.Empty;
            _aiApiKey = UnprotectAiKey(AiApiKeyProtected);
        }

        private static ObservableCollection<NoteTemplate> CreateDefaultNoteTemplates()
        {
            return new ObservableCollection<NoteTemplate>
            {
                new NoteTemplate
                {
                    Name = "会议笔记",
                    Title = "会议笔记",
                    TagsText = "会议",
                    Content = "会议主题：\n时间：\n参会人：\n\n讨论要点：\n- \n\n结论：\n- \n\n下一步：\n- [ ] 负责人 · 截止日期"
                },
                new NoteTemplate
                {
                    Name = "读书笔记",
                    Title = "读书笔记",
                    TagsText = "阅读",
                    Content = "书名：\n作者：\n\n核心观点：\n- \n\n金句摘录：\n> \n\n我的思考：\n- "
                },
                new NoteTemplate
                {
                    Name = "项目笔记",
                    Title = "项目笔记",
                    TagsText = "项目",
                    Content = "项目目标：\n\n当前进展：\n- \n\n风险与问题：\n- \n\n下一步：\n- [ ] "
                },
                new NoteTemplate
                {
                    Name = "随手记",
                    Title = "随手记",
                    TagsText = string.Empty,
                    Content = string.Empty
                }
            };
        }

        private static ObservableCollection<RailItemSetting> CreateDefaultRailItems()
        {
            return new ObservableCollection<RailItemSetting>
            {
                new RailItemSetting { Kind = "all", Order = 0 },
                new RailItemSetting { Kind = "calendar", Order = 1 },
                new RailItemSetting { Kind = "quadrant", Order = 2 },
                new RailItemSetting { Kind = "search", Order = 3 },
                new RailItemSetting { Kind = "add", Order = 4 }
            };
        }
    }
}
