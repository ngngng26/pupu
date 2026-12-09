using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using TaskPupu.Core.Models;
using TaskPupu.Core.Services;
using TaskPupu.Core.Utilities;
using TaskPupu.Services;

namespace TaskPupu.ViewModels
{
    public sealed class MainViewModel : ObservableObject, IDisposable
    {
        private readonly TaskRepository _repository;
        private readonly AttachmentService _attachments;
        private readonly BackupService _backups;
        private readonly IDialogService _dialogs;
        private readonly AppLogger _logger;

        private readonly DispatcherTimer _saveTimer;
        private readonly DispatcherTimer _refreshTimer;
        private readonly DispatcherTimer _searchTimer;
        private readonly DispatcherTimer _snackbarTimer;
        private readonly DispatcherTimer _clockTimer;
        private readonly DispatcherTimer _linkedFileTimer;
        private readonly DispatcherTimer _reminderTimer;

        private readonly ObservableCollection<TaskItem> _openTasks = new ObservableCollection<TaskItem>();
        private readonly ObservableCollection<TaskItem> _completedTasks = new ObservableCollection<TaskItem>();
        private readonly ObservableCollection<TaskSection> _sections = new ObservableCollection<TaskSection>();
        private readonly ObservableCollection<SmartNavItem> _smartNavItems = new ObservableCollection<SmartNavItem>();
        private readonly ObservableCollection<TagNavItem> _tagNavItems = new ObservableCollection<TagNavItem>();
        private readonly ObservableCollection<FilterNavItem> _filterNavItems = new ObservableCollection<FilterNavItem>();
        private readonly ObservableCollection<TaskItem> _trashTasks = new ObservableCollection<TaskItem>();
        private readonly ObservableCollection<TaskList> _visibleLists = new ObservableCollection<TaskList>();
        private ICollectionView _visibleListsView;
        private readonly ObservableCollection<TaskList> _archivedLists = new ObservableCollection<TaskList>();
        private readonly ObservableCollection<CalendarDayItem> _calendarDays = new ObservableCollection<CalendarDayItem>();
        private readonly ObservableCollection<TaskItem> _calendarTasks = new ObservableCollection<TaskItem>();
        private readonly ObservableCollection<QuadrantGroup> _quadrantGroups = new ObservableCollection<QuadrantGroup>();
        private readonly ObservableCollection<TaskItem> _searchResults = new ObservableCollection<TaskItem>();
        private readonly ObservableCollection<NoteItem> _searchNoteResults = new ObservableCollection<NoteItem>();
        private readonly ObservableCollection<FileBoxSearchResult> _searchFileResults =
            new ObservableCollection<FileBoxSearchResult>();
        private readonly ObservableCollection<NoteItem> _notes = new ObservableCollection<NoteItem>();
        private readonly ObservableCollection<FileBox> _fileBoxes = new ObservableCollection<FileBox>();
        private readonly ObservableCollection<FlowDefinition> _flows = new ObservableCollection<FlowDefinition>();
        private readonly ObservableCollection<MergedHost> _mergedHosts = new ObservableCollection<MergedHost>();
        private readonly ObservableCollection<FocusSession> _focusSessions = new ObservableCollection<FocusSession>();
        private readonly ObservableCollection<SearchFilterOption> _searchDateOptions = new ObservableCollection<SearchFilterOption>();
        private readonly ObservableCollection<SearchFilterOption> _searchListOptions = new ObservableCollection<SearchFilterOption>();
        private readonly ObservableCollection<SearchFilterOption> _searchTagOptions = new ObservableCollection<SearchFilterOption>();
        private readonly ObservableCollection<SearchFilterOption> _searchStatusOptions = new ObservableCollection<SearchFilterOption>();
        private readonly ObservableCollection<RailItemViewModel> _railItems = new ObservableCollection<RailItemViewModel>();
        private readonly ObservableCollection<TaskTypeOption> _taskTypeOptions = new ObservableCollection<TaskTypeOption>();
        private readonly ObservableCollection<SearchFilterOption> _searchTypeOptions = new ObservableCollection<SearchFilterOption>();
        private readonly ObservableCollection<SearchFilterOption> _searchFileTypeOptions =
            new ObservableCollection<SearchFilterOption>();
        private string _selectedSearchType = "all";
        private string _selectedSearchFileType = "all";
        private TaskTemplate _selectedTaskTemplate;
        private NoteTemplate _selectedNoteTemplate;
        private bool _isSidebarCollapsed;
        private bool _isListsExpanded = true;
        private bool _isTagsExpanded = true;
        private bool _isFiltersExpanded = true;
        private readonly ObservableCollection<DailyCompletion> _weeklyCompletions = new ObservableCollection<DailyCompletion>();
        private readonly ObservableCollection<StatusOption> _statusOptions = new ObservableCollection<StatusOption>();
        private readonly ObservableCollection<SortOption> _sortOptions = new ObservableCollection<SortOption>();
        private readonly ObservableCollection<ThemeOption> _themeOptions = new ObservableCollection<ThemeOption>();
        private readonly ObservableCollection<ListChoice> _listChoices = new ObservableCollection<ListChoice>();
        private readonly ObservableCollection<PreviewChip> _quickAddChips = new ObservableCollection<PreviewChip>();
        private readonly ObservableCollection<PriorityOption> _priorityOptions = new ObservableCollection<PriorityOption>();
        private readonly ObservableCollection<TagPreset> _tagPresets = new ObservableCollection<TagPreset>();
        private readonly ObservableCollection<TaskFilterDefinition> _taskFilters = new ObservableCollection<TaskFilterDefinition>();
        private readonly ObservableCollection<TagChoiceItem> _tagChoices = new ObservableCollection<TagChoiceItem>();
        private readonly ObservableCollection<string> _knownTags = new ObservableCollection<string>();
        private readonly ObservableCollection<DueOffsetOption> _templateDueOptions = new ObservableCollection<DueOffsetOption>();
        private readonly ObservableCollection<DueOffsetOption> _templateDueEndOptions = new ObservableCollection<DueOffsetOption>();

        private TaskViewKind _viewKind = TaskViewKind.All;
        private Guid? _currentListId;
        private string _currentTag = string.Empty;
        private TaskFilterKind? _currentFilter;
        private Guid? _currentCustomFilterId;
        private IList<string> _currentFilterTags = new List<string>();
        private IList<TaskFilterCondition> _currentFilterConditions = new List<TaskFilterCondition>();
        private bool _currentFilterMatchAll;
        private string _currentFilterSearch = string.Empty;
        private string _currentFilterLabel = string.Empty;
        private StatusFilter _status = StatusFilter.All;
        private string _searchText = string.Empty;
        private int _completedCount;
        private int _trashCount;
        private bool _hasSections;
        private int _summaryOpen;
        private int _summaryToday;
        private int _summaryOverdue;
        private int _summaryCompleted;
        private int _summaryWeekCompleted;
        private int _summaryTrash;
        private int _summaryAttachmentCount;
        private long _summaryAttachmentBytes;
        private int _summaryCompletionPercent;
        private string _summaryWeekRange = string.Empty;
        private string _quickAddText = string.Empty;
        private string _newSubtaskTitle = string.Empty;
        private string _newTagPresetName = string.Empty;
        private ImageSource _backgroundImageSource;
        private ImageSource _avatarImageSource;
        private ImageBrush _avatarBrush;
        private string _newQuickTimeRange = string.Empty;
        private TaskItem _selectedTask;
        private NoteItem _selectedNote;
        private bool _hasVisibleNotes;
        private readonly ObservableCollection<NoteItem> _visibleNotes = new ObservableCollection<NoteItem>();
        private bool _isDetailOpen;
        private bool _isLoading = true;
        private bool _isFileBusy;
        private double _fileOperationPercent;
        private string _fileOperationText = string.Empty;
        private bool _hasSaveError;
        private string _saveErrorText = string.Empty;
        private string _snackbarMessage = string.Empty;
        private bool _isSnackbarVisible;
        private bool _canUndo;
        private AppData _undoSnapshot;
        private string _initialWarning;
        private DateTime? _seededAt;
        private DateTime _lastDay = DateTime.Today;
        private bool _syncingStatus;
        private bool _syncingSort;
        private bool _syncingTheme;
        private StatusOption _selectedStatusOption;
        private SortOption _selectedSortOption;
        private ThemeOption _selectedThemeOption;

        private DateTime _calendarMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        private DateTime _calendarSelectedDate = DateTime.Today;
        private string _calendarMonthLabel = string.Empty;
        private string _calendarSelectedTitle = string.Empty;

        private string _currentViewTitle = "今天";
        private string _currentViewSubtitle = string.Empty;
        private string _todayDateText = string.Empty;
        private string _greetingText = string.Empty;
        private string _quickAddPlaceholder = string.Empty;
        private string _emptyTitle = string.Empty;
        private string _emptyDescription = string.Empty;
        private string _openSectionTitle = "待办";
        private string _completedSectionTitle = "已完成";
        private string _todayProgressLabel = "0 / 0";
        private string _todayEncouragement = string.Empty;
        private bool _todayAllDone;
        private double _todayPercent;
        private bool _showTodayCard;
        private bool _showQuickAdd = true;
        private bool _isStatusEnabled = true;
        private bool _hasVisibleTasks;
        private bool _isSearchActive;
        private bool _isSearchView;
        private bool _canReorder;
        private string _searchResultText = string.Empty;
        private string _searchPageCountText = string.Empty;
        private string _searchEmptyTitle = "没有找到你想要的";
        private string _searchEmptyHint = "试试换个关键词";
        private bool _hasSearchResults;
        private bool _hasSearchNoteResults;
        private bool _hasSearchFileResults;
        private string _selectedSearchDate = "all";
        private string _selectedSearchList = "all";
        private string _selectedSearchTag = "all";
        private string _selectedSearchStatus = "all";
        private DateTime? _searchDateStart;
        private DateTime? _searchDateEnd;
        private bool _searchDateAllDay;
        private string _searchDateLabel = "所有日期";
        private bool _syncingSearchFilters;

        public MainViewModel(
            TaskRepository repository,
            AttachmentService attachments,
            BackupService backups,
            IDialogService dialogs,
            AppLogger logger,
            LoadResult loadResult)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _attachments = attachments ?? throw new ArgumentNullException(nameof(attachments));
            _backups = backups ?? throw new ArgumentNullException(nameof(backups));
            _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
            _logger = logger;
            _initialWarning = loadResult?.Warning;
            FileBoxService = new FileBoxService(repository.Paths, ScheduleSave);

            Settings = loadResult?.Data?.Settings ?? new AppSettings();
            if (loadResult?.Data != null)
            {
                foreach (var list in loadResult.Data.Lists ?? new ObservableCollection<TaskList>())
                {
                    Lists.Add(list);
                }

                foreach (var task in loadResult.Data.Tasks ?? new ObservableCollection<TaskItem>())
                {
                    Tasks.Add(task);
                }

                foreach (var note in loadResult.Data.Notes ?? new ObservableCollection<NoteItem>())
                {
                    Notes.Add(note);
                }

                foreach (var box in loadResult.Data.FileBoxes ?? new ObservableCollection<FileBox>())
                {
                    if (box != null && !_fileBoxes.Any(x => x.Id == box.Id))
                    {
                        _fileBoxes.Add(box);
                    }
                }

                foreach (var flow in loadResult.Data.Flows ?? new ObservableCollection<FlowDefinition>())
                {
                    if (flow != null && !_flows.Any(x => x.Id == flow.Id))
                    {
                        _flows.Add(flow);
                    }
                }

                foreach (var host in loadResult.Data.MergedHosts ?? new ObservableCollection<MergedHost>())
                {
                    if (host != null && !_mergedHosts.Any(x => x.Id == host.Id))
                    {
                        _mergedHosts.Add(host);
                    }
                }

                foreach (var session in loadResult.Data.FocusSessions ?? new ObservableCollection<FocusSession>())
                {
                    if (session != null && !_focusSessions.Any(x => x.Id == session.Id))
                    {
                        _focusSessions.Add(session);
                    }
                }

                foreach (var preset in loadResult.Data.TagPresets ?? new ObservableCollection<TagPreset>())
                {
                    if (preset != null && !string.IsNullOrWhiteSpace(preset.Name) &&
                        !_tagPresets.Any(x => string.Equals(x.Name, preset.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        _tagPresets.Add(preset);
                    }
                }

                foreach (var filter in loadResult.Data.TaskFilters ?? new ObservableCollection<TaskFilterDefinition>())
                {
                    if (filter != null && !string.IsNullOrWhiteSpace(filter.Name))
                    {
                        _taskFilters.Add(filter);
                    }
                }

                _seededAt = loadResult.Data.SeededAt;
            }

            EnsureTaskTemplates();
            DateTimePreferences.Update(Settings);
            FlowEngine = new FlowService(
                _flows,
                FileBoxService,
                () => _fileBoxes,
                id => _fileBoxes.FirstOrDefault(x => x.Id == id),
                box => _fileBoxes.Add(box),
                ScheduleSave,
                action =>
                {
                    var dispatcher = Application.Current?.Dispatcher;
                    if (dispatcher != null)
                    {
                        dispatcher.BeginInvoke(action);
                    }
                    else
                    {
                        action();
                    }
                });
            FlowEngine.Message += (sender, args) => ShowToast(args.Title + "：" + args.Message);
            _selectedTaskTemplate = TaskTemplates.FirstOrDefault(x => x != null) ?? Settings.TaskTemplate;
            _selectedNoteTemplate = NoteTemplates.FirstOrDefault(x => x != null);
            RefreshBackground();            RefreshAvatar();
            MigrateLegacyNoteTasks();
            foreach (var task in Tasks)
            {
                task.TaskType = ItemType.Task;
            }

            foreach (var note in Notes)
            {
                note.TaskType = ItemType.Note;
            }

            EnsureNoteTaskType();
            InitializeOptions();
            InitializeCommands();
            RebuildTaskTypeOptions();
            EnsureReminderProfiles();
            BuildRailItems();
            InitializeSmartNavigation();
            InitializeTagAndFilterNavigation();
            RebuildListChoices();

            AttachCollectionTracking();
            foreach (var task in Tasks)
            {
                AttachTask(task);
            }

            foreach (var list in Lists)
            {
                AttachList(list);
            }

            Settings.PropertyChanged += SettingsOnPropertyChanged;
            ThemeManager.ThemeChanged += ThemeManagerOnThemeChanged;

            _saveTimer = CreateTimer(TimeSpan.FromMilliseconds(700), SaveTimerOnTick);
            _refreshTimer = CreateTimer(TimeSpan.FromMilliseconds(220), RefreshTimerOnTick);
            _searchTimer = CreateTimer(TimeSpan.FromMilliseconds(300), SearchTimerOnTick);
            _snackbarTimer = CreateTimer(TimeSpan.FromSeconds(6), SnackbarTimerOnTick);
            _clockTimer = CreateTimer(TimeSpan.FromSeconds(30), ClockTimerOnTick);
            _clockTimer.Start();
            _linkedFileTimer = CreateTimer(TimeSpan.FromSeconds(5), LinkedFileTimerOnTick);
            _linkedFileTimer.Start();
            _reminderTimer = CreateTimer(TimeSpan.FromSeconds(15), ReminderTimerOnTick);
            _reminderTimer.Start();

            _isLoading = false;
            FlowEngine.Start();

            foreach (var task in Tasks)
            {
                try
                {
                    _attachments.RefreshTaskFiles(task, false);
                }
                catch (Exception ex)
                {
                    _logger?.Error("检查附件状态失败。", ex);
                }
            }

            _syncingSort = true;
            SelectedSortOption = SortOptions.FirstOrDefault(x => x.Value == Settings.Sort) ?? SortOptions[0];
            _syncingSort = false;

            _syncingTheme = true;
            SelectedThemeOption = ThemeOptions.FirstOrDefault(x => x.Value == Settings.Theme) ?? ThemeOptions[0];
            _syncingTheme = false;

            _syncingStatus = true;
            SelectedStatusOption = StatusOptions.First(x => x.Value == StatusFilter.All);
            _syncingStatus = false;

            _viewKind = TaskViewKind.All;
            RebuildVisibleLists();
            RefreshTagChoices();
            InitializeSearchFilters();
            UpdateActiveNavigation();
            RefreshView();
        }

        public ObservableCollection<TaskItem> Tasks { get; } = new ObservableCollection<TaskItem>();
        public ObservableCollection<TaskList> Lists { get; } = new ObservableCollection<TaskList>();
        public ObservableCollection<NoteItem> Notes => _notes;
        public ObservableCollection<FileBox> FileBoxes => _fileBoxes;
        public FileBoxService FileBoxService { get; }
        public ObservableCollection<FlowDefinition> Flows => _flows;
        public ObservableCollection<MergedHost> MergedHosts => _mergedHosts;
        public ObservableCollection<FocusSession> FocusSessions => _focusSessions;
        public FlowService FlowEngine { get; private set; }

        public void SaveFileBoxes()
        {
            ScheduleSave();
        }

        public void SaveFlows()
        {
            ScheduleSave();
        }

        public void SaveFocusSessions()
        {
            ScheduleSave();
        }
        public ObservableCollection<TaskItem> OpenTasks => _openTasks;
        public ObservableCollection<TaskItem> CompletedTasks => _completedTasks;
        public ObservableCollection<TaskSection> Sections => _sections;
        public ObservableCollection<SmartNavItem> SmartNavItems => _smartNavItems;
        public ObservableCollection<TagNavItem> TagNavItems => _tagNavItems;
        public ObservableCollection<FilterNavItem> FilterNavItems => _filterNavItems;
        public ObservableCollection<TaskItem> TrashTasks => _trashTasks;
        public ObservableCollection<TaskList> VisibleLists => _visibleLists;
        public ICollectionView VisibleListsView => _visibleListsView;
        public ObservableCollection<TaskList> ArchivedLists => _archivedLists;
        public ObservableCollection<CalendarDayItem> CalendarDays => _calendarDays;
        public ObservableCollection<TaskItem> CalendarTasks => _calendarTasks;
        public ObservableCollection<string> CalendarWeekdayHeaders { get; } =
            new ObservableCollection<string>();
        public ObservableCollection<string> CalendarWeekNumbers { get; } =
            new ObservableCollection<string>();
        public ObservableCollection<QuadrantGroup> QuadrantGroups => _quadrantGroups;
        public ObservableCollection<TaskItem> SearchResults => _searchResults;
        public ObservableCollection<NoteItem> SearchNoteResults => _searchNoteResults;
        public ObservableCollection<FileBoxSearchResult> SearchFileResults => _searchFileResults;
        public ObservableCollection<SearchFilterOption> SearchDateOptions => _searchDateOptions;
        public ObservableCollection<SearchFilterOption> SearchListOptions => _searchListOptions;
        public ObservableCollection<SearchFilterOption> SearchTagOptions => _searchTagOptions;
        public ObservableCollection<SearchFilterOption> SearchStatusOptions => _searchStatusOptions;
        public ObservableCollection<RailItemViewModel> RailItems => _railItems;
        public ObservableCollection<TaskTypeOption> TaskTypeOptions => _taskTypeOptions;
        public ObservableCollection<NoteTemplate> NoteTemplates => Settings.NoteTemplates;
        public ObservableCollection<TaskTemplate> TaskTemplates => Settings.TaskTemplates;
        public ObservableCollection<SearchFilterOption> SearchTypeOptions => _searchTypeOptions;
        public ObservableCollection<SearchFilterOption> SearchFileTypeOptions => _searchFileTypeOptions;
        public ObservableCollection<TimeFormatOption> TimeFormatOptions { get; } =
            new ObservableCollection<TimeFormatOption>
            {
                new TimeFormatOption { Value = false, Label = "24 小时制（14:30）" },
                new TimeFormatOption { Value = true, Label = "12 小时制（下午 2:30）" }
            };
        public ObservableCollection<WeekStartOption> WeekStartOptions { get; } =
            new ObservableCollection<WeekStartOption>
            {
                new WeekStartOption { Value = 1, Label = "周一" },
                new WeekStartOption { Value = 2, Label = "周二" },
                new WeekStartOption { Value = 3, Label = "周三" },
                new WeekStartOption { Value = 4, Label = "周四" },
                new WeekStartOption { Value = 5, Label = "周五" },
                new WeekStartOption { Value = 6, Label = "周六" },
                new WeekStartOption { Value = 0, Label = "周日" }
            };
        public ObservableCollection<TimeZoneOption> TimeZoneOptions => TimeZoneHelper.Options;

        public TaskTemplate SelectedTaskTemplate
        {
            get => _selectedTaskTemplate;
            set
            {
                if (!SetField(ref _selectedTaskTemplate, value) || value == null)
                {
                    return;
                }

                Settings.TaskTemplate = value;
                ScheduleSave();
            }
        }

        public NoteTemplate SelectedNoteTemplate
        {
            get => _selectedNoteTemplate;
            set => SetField(ref _selectedNoteTemplate, value);
        }

        public string SelectedSearchType
        {
            get => _selectedSearchType;
            set
            {
                var next = value ?? "all";
                if (SetField(ref _selectedSearchType, next))
                {
                    OnPropertyChanged(nameof(SearchTypeLabel));
                    OnPropertyChanged(nameof(ShowSearchFileTypeFilter));
                    if (!string.Equals(next, "all", StringComparison.Ordinal) &&
                        !string.Equals(next, "files", StringComparison.Ordinal) &&
                        !string.Equals(_selectedSearchFileType, "all", StringComparison.Ordinal))
                    {
                        _selectedSearchFileType = "all";
                        OnPropertyChanged(nameof(SelectedSearchFileType));
                        OnPropertyChanged(nameof(SearchFileTypeLabel));
                        OnPropertyChanged(nameof(SearchFileTypeButtonLabel));
                        OnPropertyChanged(nameof(SearchFileSummary));
                    }

                    if (!_syncingSearchFilters)
                    {
                        ScheduleRefresh();
                    }
                }
            }
        }

        public string SelectedSearchFileType
        {
            get => _selectedSearchFileType;
            set
            {
                if (SetField(ref _selectedSearchFileType, value ?? "all"))
                {
                    OnPropertyChanged(nameof(SearchFileTypeLabel));
                    OnPropertyChanged(nameof(SearchFileTypeButtonLabel));
                    OnPropertyChanged(nameof(SearchFileSummary));
                    if (!_syncingSearchFilters)
                    {
                        ScheduleRefresh();
                    }
                }
            }
        }

        public string SearchPageCountText
        {
            get => _searchPageCountText;
            private set => SetField(ref _searchPageCountText, value);
        }

        public bool HasSearchResults
        {
            get => _hasSearchResults;
            private set => SetField(ref _hasSearchResults, value);
        }

        public bool HasSearchNoteResults
        {
            get => _hasSearchNoteResults;
            private set => SetField(ref _hasSearchNoteResults, value);
        }

        public bool HasSearchFileResults
        {
            get => _hasSearchFileResults;
            private set => SetField(ref _hasSearchFileResults, value);
        }

        public bool ShowSearchFileTypeFilter =>
            string.Equals(_selectedSearchType, "all", StringComparison.Ordinal) ||
            string.Equals(_selectedSearchType, "files", StringComparison.Ordinal);

        public string SearchFileSummary
        {
            get
            {
                if (_searchFileResults.Count == 0)
                {
                    return string.Empty;
                }

                return string.Equals(_selectedSearchFileType, "all", StringComparison.Ordinal)
                    ? _searchFileResults.Count + " 个文件"
                    : SearchFileTypeLabel + " · " + _searchFileResults.Count + " 个文件";
            }
        }

        public bool HasSearchTaskResults => _searchResults.Count > 0;

        public string SearchDateLabel
        {
            get => _searchDateLabel;
            private set => SetField(ref _searchDateLabel, value);
        }

        public DateTime? SearchDateStart => _searchDateStart;
        public DateTime? SearchDateEnd => _searchDateEnd;
        public bool SearchDateAllDay => _searchDateAllDay;

        public string SelectedSearchDate
        {
            get => _selectedSearchDate;
            set
            {
                if (SetField(ref _selectedSearchDate, value ?? "all") && !_syncingSearchFilters)
                {
                    RefreshView();
                }
            }
        }

        public string SelectedSearchList
        {
            get => _selectedSearchList;
            set
            {
                if (SetField(ref _selectedSearchList, value ?? "all"))
                {
                    OnPropertyChanged(nameof(SearchListLabel));
                    if (!_syncingSearchFilters)
                    {
                        ScheduleRefresh();
                    }
                }
            }
        }

        public string SelectedSearchTag
        {
            get => _selectedSearchTag;
            set
            {
                if (SetField(ref _selectedSearchTag, value ?? "all"))
                {
                    OnPropertyChanged(nameof(SearchTagLabel));
                    if (!_syncingSearchFilters)
                    {
                        ScheduleRefresh();
                    }
                }
            }
        }

        public string SelectedSearchStatus
        {
            get => _selectedSearchStatus;
            set
            {
                if (SetField(ref _selectedSearchStatus, value ?? "all"))
                {
                    OnPropertyChanged(nameof(SearchStatusLabel));
                    if (!_syncingSearchFilters)
                    {
                        ScheduleRefresh();
                    }
                }
            }
        }

        public string SearchListLabel => OptionLabel(_searchListOptions, _selectedSearchList, "所有清单");
        public string SearchTagLabel => OptionLabel(_searchTagOptions, _selectedSearchTag, "所有标签");
        public string SearchTypeLabel => OptionLabel(_searchTypeOptions, _selectedSearchType, "所有类型");
        public string SearchFileTypeLabel =>
            OptionLabel(_searchFileTypeOptions, _selectedSearchFileType, "所有");
        public string SearchFileTypeButtonLabel => "文件：" + SearchFileTypeLabel;
        public string SearchStatusLabel => OptionLabel(_searchStatusOptions, _selectedSearchStatus, "所有状态");

        private static string OptionLabel(IEnumerable<SearchFilterOption> options, string value, string fallback)
        {
            return options.FirstOrDefault(x => string.Equals(x.Value, value, StringComparison.OrdinalIgnoreCase))
                       ?.Label
                   ?? fallback;
        }

        public string CalendarMonthLabel
        {
            get => _calendarMonthLabel;
            private set => SetField(ref _calendarMonthLabel, value);
        }

        public string CalendarSelectedTitle
        {
            get => _calendarSelectedTitle;
            private set => SetField(ref _calendarSelectedTitle, value);
        }
        public ObservableCollection<DailyCompletion> WeeklyCompletions => _weeklyCompletions;
        public ObservableCollection<StatusOption> StatusOptions => _statusOptions;
        public ObservableCollection<SortOption> SortOptions => _sortOptions;
        public ObservableCollection<ThemeOption> ThemeOptions => _themeOptions;
        public ObservableCollection<ListChoice> ListChoices => _listChoices;
        public ObservableCollection<PreviewChip> QuickAddChips => _quickAddChips;
        public ObservableCollection<PriorityOption> PriorityOptions => _priorityOptions;
        public ObservableCollection<TagPreset> TagPresets => _tagPresets;
        public ObservableCollection<TaskFilterDefinition> TaskFilters => _taskFilters;
        public ObservableCollection<TagChoiceItem> TagChoices => _tagChoices;
        public ObservableCollection<string> KnownTags => _knownTags;
        public ObservableCollection<DueOffsetOption> TemplateDueOptions => _templateDueOptions;
        public ObservableCollection<DueOffsetOption> TemplateDueEndOptions => _templateDueEndOptions;

        public AppSettings Settings { get; }
        public string DataRoot => _repository.Paths.DataRoot;
        public string AppVersion => "0.26.10.36";
        public IReadOnlyList<ReleaseNote> AppReleaseNotes => ReleaseNotes.All;

        public string UserGreeting
        {
            get
            {
                var name = CurrentUserName;
                return string.Equals(name, "我", StringComparison.Ordinal) ? "你好" : "你好，" + name;
            }
        }

        public string CurrentUserName
        {
            get
            {
                var name = (Settings?.UserName ?? string.Empty).Trim();
                return name.Length == 0 ? "我" : name;
            }
        }

        public ImageSource BackgroundImageSource
        {
            get => _backgroundImageSource;
            private set => SetField(ref _backgroundImageSource, value);
        }

        public ImageSource AvatarImageSource
        {
            get => _avatarImageSource;
            private set
            {
                if (SetField(ref _avatarImageSource, value))
                {
                    AvatarBrush = value == null
                        ? null
                        : new ImageBrush(value) { Stretch = Stretch.UniformToFill };
                    OnPropertyChanged(nameof(HasCustomAvatar));
                }
            }
        }

        public ImageBrush AvatarBrush
        {
            get => _avatarBrush;
            private set => SetField(ref _avatarBrush, value);
        }

        public bool HasCustomAvatar => AvatarImageSource != null;

        public string NewQuickTimeRange
        {
            get => _newQuickTimeRange;
            set => SetField(ref _newQuickTimeRange, value);
        }

        public string NewTagPresetName
        {
            get => _newTagPresetName;
            set => SetField(ref _newTagPresetName, value);
        }

        public Guid? CurrentCustomFilterId => _currentCustomFilterId;
        public string InitialWarning => _initialWarning;

        public event EventHandler NewTaskPageRequested;
        public event EventHandler<TaskReminderEventArgs> ReminderDue;

        public ICommand AddTaskCommand { get; private set; }
        public ICommand RailAddTaskCommand { get; private set; }
        public ICommand OpenSearchCommand { get; private set; }
        public ICommand MoveRailItemUpCommand { get; private set; }
        public ICommand MoveRailItemDownCommand { get; private set; }
        public ICommand ChooseRailIconCommand { get; private set; }
        public ICommand ResetRailIconCommand { get; private set; }
        public ICommand ChooseReminderSoundCommand { get; private set; }
        public ICommand ChooseReminderBackgroundCommand { get; private set; }
        public ICommand ClearReminderProfileCommand { get; private set; }
        public ICommand AddReminderProfileCommand { get; private set; }
        public ICommand DeleteReminderProfileCommand { get; private set; }
        public ICommand OpenTaskCommand { get; private set; }
        public ICommand OpenNoteCommand { get; private set; }
        public ICommand CloseDetailCommand { get; private set; }
        public ICommand ToggleTaskCommand { get; private set; }
        public ICommand DeleteTaskCommand { get; private set; }
        public ICommand ClearCompletedCommand { get; private set; }
        public ICommand UndoCommand { get; private set; }
        public ICommand ClearSearchCommand { get; private set; }
        public ICommand CloseSearchCommand { get; private set; }
        public ICommand NavigateSmartCommand { get; private set; }
        public ICommand NavigateListCommand { get; private set; }
        public ICommand NavigateKindCommand { get; private set; }
        public ICommand NavigateTagCommand { get; private set; }
        public ICommand NavigateFilterCommand { get; private set; }
        public ICommand ToggleSectionCommand { get; private set; }
        public ICommand PostponeSectionCommand { get; private set; }
        public ICommand ViewAllCompletedCommand { get; private set; }
        public ICommand TogglePinCommand { get; private set; }
        public ICommand ToggleHighPriorityCommand { get; private set; }
        public ICommand DuplicateTaskCommand { get; private set; }
        public ICommand RestoreTaskCommand { get; private set; }
        public ICommand PermanentlyDeleteTaskCommand { get; private set; }
        public ICommand EmptyTrashCommand { get; private set; }
        public ICommand SetDueTodayCommand { get; private set; }
        public ICommand ClearReminderCommand { get; private set; }
        public ICommand SetReminderSameAsDueCommand { get; private set; }
        public ICommand AddNoteTemplateCommand { get; private set; }
        public ICommand DeleteNoteTemplateCommand { get; private set; }
        public ICommand AddTaskTemplateCommand { get; private set; }
        public ICommand DeleteTaskTemplateCommand { get; private set; }
        public ICommand SetDueTomorrowCommand { get; private set; }
        public ICommand ClearDueCommand { get; private set; }
        public ICommand ChooseBackgroundCommand { get; private set; }
        public ICommand ResetBackgroundCommand { get; private set; }
        public ICommand ChooseAvatarCommand { get; private set; }
        public ICommand ResetAvatarCommand { get; private set; }
        public ICommand AddQuickTimeRangeCommand { get; private set; }
        public ICommand DeleteQuickTimeRangeCommand { get; private set; }
        public ICommand AddTagPresetCommand { get; private set; }
        public ICommand DeleteTagPresetCommand { get; private set; }
        public ICommand ResetUiModulesCommand { get; private set; }
        public ICommand ToggleTagCommand { get; private set; }
        public ICommand RestoreListCommand { get; private set; }
        public ICommand CalendarPreviousMonthCommand { get; private set; }
        public ICommand CalendarNextMonthCommand { get; private set; }
        public ICommand CalendarTodayCommand { get; private set; }
        public ICommand SelectCalendarDayCommand { get; private set; }
        public ICommand AddSubtaskCommand { get; private set; }
        public ICommand DeleteSubtaskCommand { get; private set; }
        public ICommand MoveTaskUpCommand { get; private set; }
        public ICommand MoveTaskDownCommand { get; private set; }
        public ICommand AddCopiedFilesCommand { get; private set; }
        public ICommand AddLinkedFilesCommand { get; private set; }
        public ICommand OpenAttachmentCommand { get; private set; }
        public ICommand RevealAttachmentCommand { get; private set; }
        public ICommand RemoveAttachmentCommand { get; private set; }
        public ICommand RelocateAttachmentCommand { get; private set; }
        public ICommand OpenTaskFolderCommand { get; private set; }
        public ICommand RefreshFilesCommand { get; private set; }
        public ICommand ExportBackupCommand { get; private set; }
        public ICommand ImportBackupCommand { get; private set; }
        public ICommand CleanupFilesCommand { get; private set; }
        public ICommand ClearAllTasksCommand { get; private set; }
        public ICommand RestoreSampleCommand { get; private set; }
        public ICommand OpenDataFolderCommand { get; private set; }
        public ICommand SaveNowCommand { get; private set; }
        public ICommand RetrySaveCommand { get; private set; }
        public ICommand CloseSnackbarCommand { get; private set; }

        public TaskViewKind CurrentViewKind => _viewKind;
        public Guid? CurrentListId => _currentListId;
        public string CurrentTag => _currentTag;
        public TaskFilterKind? CurrentFilter => _currentFilter;
        public string CurrentFilterLabel => _currentFilterLabel;
        public bool IsCompletedView => _viewKind == TaskViewKind.Completed;
        public bool IsSummaryView => _viewKind == TaskViewKind.Summary;
        public bool IsTrashView => _viewKind == TaskViewKind.Trash;
        public bool IsCalendarView => _viewKind == TaskViewKind.Calendar;
        public bool IsQuadrantView => _viewKind == TaskViewKind.Quadrant;
        public bool IsAllView => _viewKind == TaskViewKind.All;
        public bool IsTodayView => _viewKind == TaskViewKind.Today;
        public bool IsRailAllActive => !IsSearchActive && _viewKind == TaskViewKind.All;
        public bool IsRailTodayActive => !IsSearchActive && _viewKind == TaskViewKind.Today;
        public bool IsRailSummaryActive => !IsSearchActive && _viewKind == TaskViewKind.Summary;
        public bool IsRailCalendarActive => !IsSearchActive && _viewKind == TaskViewKind.Calendar;
        public bool IsRailQuadrantActive => !IsSearchActive && _viewKind == TaskViewKind.Quadrant;
        public bool IsCompletedActive => !IsSearchActive && _viewKind == TaskViewKind.Completed;
        public bool IsTrashActive => !IsSearchActive && _viewKind == TaskViewKind.Trash;
        public bool CanShowTaskSections => !IsSummaryView && !IsTrashView && !IsCalendarView && !IsQuadrantView;
        public bool ShowSummaryContent => IsSummaryView && !ShowSearchPage;
        public bool ShowTrashContent => IsTrashView && !ShowSearchPage;
        public bool ShowCalendarContent => IsCalendarView && !ShowSearchPage;
        public bool ShowQuadrantContent => IsQuadrantView && !ShowSearchPage;
        public bool ShowSearchPage => IsSearchView || IsSearchActive;
        public bool ShowTaskSections => !ShowSummaryContent && !ShowTrashContent && !ShowCalendarContent && !ShowQuadrantContent && !ShowSearchPage;
        public bool ShowSearchBox => !IsSummaryView && !IsTrashView && !IsCalendarView && !IsQuadrantView && !ShowSearchPage;

        public int CompletedCount
        {
            get => _completedCount;
            private set => SetField(ref _completedCount, value);
        }

        public int TrashCount
        {
            get => _trashCount;
            private set => SetField(ref _trashCount, value);
        }

        public bool HasSections
        {
            get => _hasSections;
            private set => SetField(ref _hasSections, value);
        }

        public bool HasTrashTasks => TrashTasks.Count > 0;

        public int SummaryOpen
        {
            get => _summaryOpen;
            private set => SetField(ref _summaryOpen, value);
        }

        public int SummaryToday
        {
            get => _summaryToday;
            private set => SetField(ref _summaryToday, value);
        }

        public int SummaryOverdue
        {
            get => _summaryOverdue;
            private set => SetField(ref _summaryOverdue, value);
        }

        public int SummaryCompleted
        {
            get => _summaryCompleted;
            private set => SetField(ref _summaryCompleted, value);
        }

        public int SummaryWeekCompleted
        {
            get => _summaryWeekCompleted;
            private set => SetField(ref _summaryWeekCompleted, value);
        }

        public int SummaryTrash
        {
            get => _summaryTrash;
            private set => SetField(ref _summaryTrash, value);
        }

        public int SummaryAttachmentCount
        {
            get => _summaryAttachmentCount;
            private set => SetField(ref _summaryAttachmentCount, value);
        }

        public long SummaryAttachmentBytes
        {
            get => _summaryAttachmentBytes;
            private set
            {
                if (SetField(ref _summaryAttachmentBytes, value))
                {
                    OnPropertyChanged(nameof(SummaryAttachmentSizeLabel));
                }
            }
        }

        public string SummaryAttachmentSizeLabel => Core.Models.FileSizeFormatter.Format(_summaryAttachmentBytes);

        public int SummaryCompletionPercent
        {
            get => _summaryCompletionPercent;
            private set => SetField(ref _summaryCompletionPercent, value);
        }

        public string SummaryWeekRange
        {
            get => _summaryWeekRange;
            private set => SetField(ref _summaryWeekRange, value);
        }

        public bool IsSearchActive
        {
            get => _isSearchActive;
            private set
            {
                if (SetField(ref _isSearchActive, value))
                {
                    NotifySearchLayoutChanged();
                }
            }
        }

        public bool IsSearchView
        {
            get => _isSearchView;
            private set
            {
                if (SetField(ref _isSearchView, value))
                {
                    OnPropertyChanged(nameof(IsRailSearchActive));
                    NotifySearchLayoutChanged();
                }
            }
        }

        private void NotifySearchLayoutChanged()
        {
            OnPropertyChanged(nameof(ShowSearchPage));
            OnPropertyChanged(nameof(ShowSummaryContent));
            OnPropertyChanged(nameof(ShowTrashContent));
            OnPropertyChanged(nameof(ShowCalendarContent));
            OnPropertyChanged(nameof(ShowQuadrantContent));
            OnPropertyChanged(nameof(ShowTaskSections));
            OnPropertyChanged(nameof(ShowSearchBox));
        }

        public bool IsRailSearchActive => IsSearchView;

        public string SearchEmptyTitle
        {
            get => _searchEmptyTitle;
            private set => SetField(ref _searchEmptyTitle, value);
        }

        public string SearchEmptyHint
        {
            get => _searchEmptyHint;
            private set => SetField(ref _searchEmptyHint, value);
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetField(ref _searchText, value ?? string.Empty))
                {
                    _searchTimer.Stop();
                    _searchTimer.Start();
                    OnPropertyChanged(nameof(IsSearchActive));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public string QuickAddText
        {
            get => _quickAddText;
            set
            {
                if (SetField(ref _quickAddText, value ?? string.Empty))
                {
                    UpdateQuickAddPreview();
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public string NewSubtaskTitle
        {
            get => _newSubtaskTitle;
            set
            {
                if (SetField(ref _newSubtaskTitle, value ?? string.Empty))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public TaskItem SelectedTask
        {
            get => _selectedTask;
            set
            {
                var previous = _selectedTask;
                if (!SetField(ref _selectedTask, value))
                {
                    return;
                }

                if (previous != null)
                {
                    previous.IsSelected = false;
                }

                if (value != null)
                {
                    value.IsSelected = true;
                }

                if (value != null && _selectedNote != null)
                {
                    _selectedNote = null;
                    OnPropertyChanged(nameof(SelectedNote));
                    OnPropertyChanged(nameof(HasSelectedNote));
                    OnPropertyChanged(nameof(HasDetailSelection));
                }

                OnPropertyChanged(nameof(HasSelectedTask));
                OnPropertyChanged(nameof(HasDetailSelection));
                IsDetailOpen = value != null || _selectedNote != null;
                NewSubtaskTitle = string.Empty;
                RefreshTagChoices();
                if (value != null)
                {
                    try
                    {
                        _attachments.RefreshTaskFiles(value, false);
                    }
                    catch (Exception ex)
                    {
                        Log(ex, "刷新附件状态失败");
                    }
                }

                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsSidebarCollapsed
        {
            get => _isSidebarCollapsed;
            set => SetField(ref _isSidebarCollapsed, value);
        }

        public bool IsListsExpanded
        {
            get => _isListsExpanded;
            set => SetField(ref _isListsExpanded, value);
        }

        public bool HasListFolders => Lists.Any(x => x != null && !x.IsArchived && x.HasFolder);

        public bool IsNotesExpanded
        {
            get => Settings.NotesSectionExpanded;
            set
            {
                if (Settings.NotesSectionExpanded == value)
                {
                    return;
                }

                Settings.NotesSectionExpanded = value;
                OnPropertyChanged();
            }
        }

        public bool IsTagsExpanded
        {
            get => _isTagsExpanded;
            set => SetField(ref _isTagsExpanded, value);
        }

        public bool IsFiltersExpanded
        {
            get => _isFiltersExpanded;
            set => SetField(ref _isFiltersExpanded, value);
        }

        public bool HasSelectedTask => _selectedTask != null;

        public NoteItem SelectedNote
        {
            get => _selectedNote;
            set
            {
                if (!SetField(ref _selectedNote, value))
                {
                    return;
                }

                if (value != null && _selectedTask != null)
                {
                    SelectedTask = null;
                }

                OnPropertyChanged(nameof(HasSelectedNote));
                OnPropertyChanged(nameof(HasDetailSelection));
                IsDetailOpen = value != null || _selectedTask != null;
            }
        }

        public bool HasSelectedNote => _selectedNote != null;
        public bool HasDetailSelection => _selectedTask != null || _selectedNote != null;

        public ObservableCollection<NoteItem> VisibleNotes => _visibleNotes;

        public bool HasVisibleNotes
        {
            get => _hasVisibleNotes;
            private set => SetField(ref _hasVisibleNotes, value);
        }

        public string VisibleNoteCountText => _visibleNotes.Count + " 条笔记";

        public bool IsDetailOpen
        {
            get => _isDetailOpen;
            private set => SetField(ref _isDetailOpen, value);
        }

        public bool IsFileBusy
        {
            get => _isFileBusy;
            private set
            {
                if (SetField(ref _isFileBusy, value))
                {
                    OnPropertyChanged(nameof(IsNotFileBusy));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public bool IsNotFileBusy => !_isFileBusy;

        public string FileOperationText
        {
            get => _fileOperationText;
            private set => SetField(ref _fileOperationText, value);
        }

        public double FileOperationPercent
        {
            get => _fileOperationPercent;
            private set => SetField(ref _fileOperationPercent, value);
        }

        public bool HasSaveError
        {
            get => _hasSaveError;
            private set => SetField(ref _hasSaveError, value);
        }

        public string SaveErrorText
        {
            get => _saveErrorText;
            private set => SetField(ref _saveErrorText, value);
        }

        public string SnackbarMessage
        {
            get => _snackbarMessage;
            private set => SetField(ref _snackbarMessage, value);
        }

        public bool IsSnackbarVisible
        {
            get => _isSnackbarVisible;
            private set => SetField(ref _isSnackbarVisible, value);
        }

        public bool CanUndo
        {
            get => _canUndo;
            private set
            {
                if (SetField(ref _canUndo, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public string CurrentViewTitle
        {
            get => _currentViewTitle;
            private set => SetField(ref _currentViewTitle, value);
        }

        public string CurrentViewSubtitle
        {
            get => _currentViewSubtitle;
            private set => SetField(ref _currentViewSubtitle, value);
        }

        public string TodayDateText
        {
            get => _todayDateText;
            private set => SetField(ref _todayDateText, value);
        }

        public string GreetingText
        {
            get => _greetingText;
            private set => SetField(ref _greetingText, value);
        }

        public string QuickAddPlaceholder
        {
            get => _quickAddPlaceholder;
            private set => SetField(ref _quickAddPlaceholder, value);
        }

        public string EmptyTitle
        {
            get => _emptyTitle;
            private set => SetField(ref _emptyTitle, value);
        }

        public string EmptyDescription
        {
            get => _emptyDescription;
            private set => SetField(ref _emptyDescription, value);
        }

        public string OpenSectionTitle
        {
            get => _openSectionTitle;
            private set => SetField(ref _openSectionTitle, value);
        }

        public string CompletedSectionTitle
        {
            get => _completedSectionTitle;
            private set => SetField(ref _completedSectionTitle, value);
        }

        public string TodayProgressLabel
        {
            get => _todayProgressLabel;
            private set => SetField(ref _todayProgressLabel, value);
        }

        public string TodayEncouragement
        {
            get => _todayEncouragement;
            private set => SetField(ref _todayEncouragement, value);
        }

        public bool TodayAllDone
        {
            get => _todayAllDone;
            private set => SetField(ref _todayAllDone, value);
        }

        public double TodayPercent
        {
            get => _todayPercent;
            private set => SetField(ref _todayPercent, value);
        }

        public bool ShowTodayCard
        {
            get => _showTodayCard;
            private set => SetField(ref _showTodayCard, value);
        }

        public bool ShowQuickAdd
        {
            get => _showQuickAdd;
            private set => SetField(ref _showQuickAdd, value);
        }

        public bool IsStatusEnabled
        {
            get => _isStatusEnabled;
            private set => SetField(ref _isStatusEnabled, value);
        }

        public bool HasVisibleTasks
        {
            get => _hasVisibleTasks;
            private set => SetField(ref _hasVisibleTasks, value);
        }

        public bool HasOpenTasks => OpenTasks.Count > 0;
        public bool HasCompletedTasks => CompletedTasks.Count > 0;
        public bool ShowCompletedSection => CompletedTasks.Count > 0;
        public bool ShowOpenSection => OpenTasks.Count > 0;

        public bool CanReorder
        {
            get => _canReorder;
            private set => SetField(ref _canReorder, value);
        }

        public string SearchResultText
        {
            get => _searchResultText;
            private set => SetField(ref _searchResultText, value);
        }

        public StatusOption SelectedStatusOption
        {
            get => _selectedStatusOption;
            set
            {
                if (SetField(ref _selectedStatusOption, value) && !_syncingStatus && value != null)
                {
                    _status = value.Value;
                    RefreshView();
                }
            }
        }

        public SortOption SelectedSortOption
        {
            get => _selectedSortOption;
            set
            {
                if (!SetField(ref _selectedSortOption, value) || value == null || _syncingSort)
                {
                    return;
                }

                if (Settings.Sort != value.Value)
                {
                    Settings.Sort = value.Value;
                }

                CanReorder = Settings.Sort == SortMode.Manual;
                RefreshView();
                ScheduleSave();
            }
        }

        public ThemeOption SelectedThemeOption
        {
            get => _selectedThemeOption;
            set
            {
                if (!SetField(ref _selectedThemeOption, value) || value == null || _syncingTheme)
                {
                    return;
                }

                if (Settings.Theme != value.Value)
                {
                    Settings.Theme = value.Value;
                }

                ThemeManager.Apply(value.Value);
                ScheduleSave();
            }
        }

        public void OpenTask(TaskItem task)
        {
            if (task == null)
            {
                return;
            }

            // Search results are a navigation page, not an editor page.
            // Clicking a result leaves search and opens the normal task detail.
            if (ShowSearchPage)
            {
                CloseSearchPage();
            }

            SelectedTask = task;
            IsDetailOpen = true;
            NewSubtaskTitle = string.Empty;
            try
            {
                _attachments.RefreshTaskFiles(task, false);
            }
            catch (Exception ex)
            {
                Log(ex, "刷新附件状态失败");
            }

            CommandManager.InvalidateRequerySuggested();
        }

        public void CloseDetail()
        {
            if (SelectedTask != null && string.IsNullOrWhiteSpace(SelectedTask.Title))
            {
                SelectedTask.Title = "未命名任务";
            }

            SelectedTask = null;
            SelectedNote = null;
            IsDetailOpen = false;
        }

        public NoteItem FindNote(Guid noteId)
        {
            return Notes.FirstOrDefault(x => x != null && x.Id == noteId);
        }

        public TaskItem FindTask(Guid taskId)
        {
            return Tasks.FirstOrDefault(x => x != null && x.Id == taskId);
        }

        public void OpenNote(NoteItem note)
        {
            if (note == null)
            {
                return;
            }

            if (ShowSearchPage)
            {
                CloseSearchPage();
            }

            SelectedNote = note;
        }

        public void ToggleTask(TaskItem task)
        {
            if (task == null)
            {
                return;
            }

            PrepareUndo();
            task.IsCompleted = !task.IsCompleted;
            task.Touch();
            ShowSnackbar(task.IsCompleted ? "已完成「" + ShortTitle(task.Title) + "」" : "已恢复「" + ShortTitle(task.Title) + "」", true);
            ScheduleSave();
            RefreshView();
        }

        public void DeleteTask(TaskItem task)
        {
            if (task == null || task.IsDeleted)
            {
                return;
            }

            PrepareUndo();
            var title = ShortTitle(task.Title);
            task.DeletedAt = DateTime.Now;
            task.IsSelected = false;
            if (SelectedTask == task)
            {
                SelectedTask = null;
            }

            RefreshView();
            ShowSnackbar("已移到垃圾桶「" + title + "」，文件仍保留在资料库", true);
            ScheduleSave();
        }

        public void ClearCompleted()
        {
            var completed = Tasks.Where(x => !x.IsDeleted && x.IsCompleted).ToList();
            if (completed.Count == 0)
            {
                ShowSnackbar("没有可清空的已完成任务", false);
                return;
            }

            PrepareUndo();
            var now = DateTime.Now;
            foreach (var task in completed)
            {
                task.DeletedAt = now;
                task.IsSelected = false;
            }

            if (completed.Any(x => x == SelectedTask))
            {
                SelectedTask = null;
            }

            RefreshView();
            ShowSnackbar("已把 " + completed.Count + " 个已完成任务移到垃圾桶", true);
            ScheduleSave();
        }

        public void RestoreTask(TaskItem task)
        {
            if (task == null || !task.IsDeleted)
            {
                return;
            }

            PrepareUndo();
            task.DeletedAt = null;
            task.Touch();
            RefreshView();
            ShowSnackbar("已恢复「" + ShortTitle(task.Title) + "」", true);
            ScheduleSave();
        }

        public void PermanentlyDeleteTask(TaskItem task)
        {
            if (task == null || !task.IsDeleted)
            {
                return;
            }

            if (!_dialogs.Confirm(
                    "彻底删除任务",
                    "「" + ShortTitle(task.Title) + "」会从垃圾桶中永久移除。资料库中的文件副本不会自动删除，可在设置中清理。",
                    "彻底删除",
                    true))
            {
                return;
            }

            PrepareUndo();
            if (SelectedTask == task)
            {
                SelectedTask = null;
            }

            Tasks.Remove(task);
            RefreshView();
            ShowSnackbar("已彻底删除任务", true);
            ScheduleSave();
        }

        public void EmptyTrash()
        {
            var deleted = Tasks.Where(x => x.IsDeleted).ToList();
            if (deleted.Count == 0)
            {
                ShowSnackbar("垃圾桶是空的", false);
                return;
            }

            if (!_dialogs.Confirm(
                    "清空垃圾桶",
                    "将永久移除垃圾桶中的 " + deleted.Count + " 个任务。资料库文件不会自动删除。",
                    "清空垃圾桶",
                    true))
            {
                return;
            }

            PrepareUndo();
            foreach (var task in deleted)
            {
                Tasks.Remove(task);
            }

            SelectedTask = null;
            RefreshView();
            ShowSnackbar("已清空垃圾桶", true);
            ScheduleSave();
        }

        public void TogglePin(TaskItem task)
        {
            if (task == null)
            {
                return;
            }

            task.IsPinned = !task.IsPinned;
            task.Touch();
            ShowSnackbar(task.IsPinned ? "已置顶" : "已取消置顶", false);
            ScheduleSave();
            RefreshView();
        }

        public void SetTaskPriority(TaskItem task, TaskPriority priority)
        {
            if (task == null)
            {
                return;
            }

            task.Priority = priority;
            task.Touch();
            ScheduleSave();
            RefreshView();
        }

        public void SetTaskType(TaskItem task, string taskType)
        {
            if (task == null)
            {
                return;
            }

            task.TaskType = ItemType.Task;
            task.Touch();
            ScheduleSave();
            RefreshView();
        }

        public void SetTaskReminder(TaskItem task, DateTime? date, string time, bool allDay)
        {
            if (task == null)
            {
                return;
            }

            if (!date.HasValue)
            {
                task.ReminderAt = null;
            }
            else
            {
                var normalized = string.IsNullOrWhiteSpace(time) ? "09:00" : DueDateFormatter.NormalizeTime(time);
                if (!TimeSpan.TryParseExact(normalized, @"hh\:mm", null, out var parsedTime))
                {
                    parsedTime = new TimeSpan(9, 0, 0);
                }

                task.ReminderAt = date.Value.Date.Add(parsedTime);
            }

            task.Touch();
            ScheduleSave();
        }

        public void ClearSelectedReminder()
        {
            if (SelectedTask == null)
            {
                return;
            }

            SelectedTask.ReminderAt = null;
            SelectedTask.Touch();
            ScheduleSave();
        }

        private void SetReminderSameAsDue()
        {
            var task = SelectedTask;
            if (task?.DueDate == null)
            {
                return;
            }

            task.ReminderAt = task.DueDate.Value.Date.Add(
                TimeSpan.TryParseExact(
                    string.IsNullOrWhiteSpace(task.DueTime) ? "09:00" : DueDateFormatter.NormalizeTime(task.DueTime),
                    @"hh\:mm", null, out var time)
                    ? time
                    : new TimeSpan(9, 0, 0));
            task.ReminderShownAt = null;
            task.Touch();
            ScheduleSave();
        }

        public void SetTaskQuadrant(TaskItem task, TaskQuadrant quadrant)
        {
            if (task == null)
            {
                return;
            }

            task.Quadrant = quadrant;
            task.Touch();
            ScheduleSave();
            RefreshView();
        }

        public void ToggleHighPriority(TaskItem task)
        {
            if (task == null)
            {
                return;
            }

            task.Priority = task.Priority == TaskPriority.High ? TaskPriority.None : TaskPriority.High;
            task.Touch();
            ScheduleSave();
            RefreshView();
        }

        public async Task DuplicateTaskAsync(TaskItem source)
        {
            if (source == null)
            {
                return;
            }

            var clone = new TaskItem
            {
                Title = source.Title + " 副本",
                Notes = source.Notes,
                NotesHtml = source.NotesHtml,
                TaskType = source.TaskType,
                Quadrant = source.Quadrant,
                ListId = source.ListId,
                DueDate = source.DueDate,
                DueTime = source.DueTime,
                DueEndDate = source.DueEndDate,
                DueEndTime = source.DueEndTime,
                DueAllDay = source.DueAllDay,
                TimeZoneId = source.TimeZoneId,
                Priority = source.Priority,
                ReminderProfileId = source.ReminderProfileId,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            foreach (var tag in source.Tags)
            {
                clone.Tags.Add(tag);
            }

            foreach (var subtask in source.Subtasks)
            {
                clone.Subtasks.Add(CloneSubtask(subtask));
            }

            var copiedFiles = new List<string>();
            foreach (var attachment in source.Attachments)
            {
                if (attachment.Mode == AttachmentMode.Linked)
                {
                    clone.Attachments.Add(new Attachment
                    {
                        OriginalName = attachment.OriginalName,
                        Mode = AttachmentMode.Linked,
                        LinkedPath = attachment.LinkedPath,
                        SizeBytes = attachment.SizeBytes,
                        AddedAt = DateTime.Now
                    });
                }
                else
                {
                    var path = _attachments.GetFullPath(source, attachment);
                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                    {
                        copiedFiles.Add(path);
                    }
                }
            }

            if (copiedFiles.Count > 0)
            {
                var result = await _attachments.AddFilesAsync(clone, copiedFiles, AttachmentMode.Copied);
                if (result.HasErrors)
                {
                    _dialogs.ShowMessage("副本已创建，但部分文件未复制", string.Join(Environment.NewLine, result.Errors.Take(8)));
                }
            }

            Tasks.Insert(0, clone);
            SelectedTask = clone;
            RefreshView();
            ShowSnackbar("已创建副本「" + ShortTitle(clone.Title) + "」", false);
            ScheduleSave();
        }

        public void MoveTask(TaskItem task, int offset)
        {
            if (task == null || Settings.Sort != SortMode.Manual)
            {
                return;
            }

            var index = Tasks.IndexOf(task);
            if (index < 0)
            {
                return;
            }

            var target = index + offset;
            if (target < 0 || target >= Tasks.Count)
            {
                return;
            }

            Tasks.Move(index, target);
            RefreshView();
            ScheduleSave();
        }

        public void AddSubtask()
        {
            var task = SelectedTask;
            var title = (NewSubtaskTitle ?? string.Empty).Trim();
            if (task == null || title.Length == 0)
            {
                return;
            }

            task.Subtasks.Add(new Subtask { Title = title });
            task.Touch();
            NewSubtaskTitle = string.Empty;
            ScheduleSave();
            RefreshView();
        }

        private static Subtask CloneSubtask(Subtask source)
        {
            var clone = new Subtask
            {
                Title = source.Title,
                IsDone = source.IsDone,
                DueDate = source.DueDate,
                DueTime = source.DueTime,
                DueEndDate = source.DueEndDate,
                DueEndTime = source.DueEndTime,
                DueAllDay = source.DueAllDay,
                TimeZoneId = source.TimeZoneId,
                LinkedTaskId = source.LinkedTaskId,
                LinkedTaskTitle = source.LinkedTaskTitle
            };
            foreach (var child in source.Children)
            {
                clone.Children.Add(CloneSubtask(child));
            }

            return clone;
        }

        public async Task AttachFilesToTaskAsync(TaskItem task, AttachmentMode mode)
        {
            if (task == null || IsFileBusy)
            {
                return;
            }

            var files = _dialogs.PickFiles();
            if (files == null || files.Length == 0)
            {
                return;
            }

            await AttachFilesCoreAsync(task, files, mode);
        }

        public void RemoveAttachmentFromTask(TaskItem task, Attachment attachment)
        {
            if (task == null || attachment == null)
            {
                return;
            }

            _attachments.RemoveReference(task, attachment);
            ScheduleSave();
            RefreshView();
        }

        public void OpenAttachmentForTask(TaskItem task, Attachment attachment)
        {
            try
            {
                _attachments.OpenAttachment(task, attachment);
            }
            catch (Exception ex)
            {
                HandleError(ex);
            }
        }

        public string GetAttachmentFullPath(TaskItem task, Attachment attachment)
        {
            return task == null || attachment == null
                ? string.Empty
                : _attachments.GetFullPath(task, attachment);
        }

        public void RevealAttachmentForTask(TaskItem task, Attachment attachment)
        {
            try
            {
                _attachments.RevealAttachment(task, attachment);
            }
            catch (Exception ex)
            {
                HandleError(ex);
            }
        }

        public void OpenTaskFolderForTask(TaskItem task)
        {
            if (task == null)
            {
                return;
            }

            try
            {
                _attachments.OpenTaskFolder(task.Id);
            }
            catch (Exception ex)
            {
                HandleError(ex);
            }
        }

        public void NotifyExternalTaskChanged(TaskItem task)
        {
            if (task == null)
            {
                return;
            }

            task.Touch();
            ScheduleSave();
        }

        public void NotifySubtaskOrderChanged()
        {
            if (SelectedTask == null)
            {
                return;
            }

            SelectedTask.Touch();
            ScheduleSave();
        }

        public void DeleteSubtask(Subtask subtask)
        {
            if (SelectedTask == null || subtask == null)
            {
                return;
            }

            SelectedTask.Subtasks.Remove(subtask);
            SelectedTask.Touch();
            ScheduleSave();
            RefreshView();
        }

        public void SetDueToday()
        {
            if (SelectedTask == null) return;
            SelectedTask.DueDate = DateTime.Today;
            SelectedTask.DueEndDate = null;
            SelectedTask.DueEndTime = string.Empty;
            SelectedTask.DueAllDay = false;
            SelectedTask.Touch();
            ScheduleSave();
            RefreshView();
        }

        public void SetDueTomorrow()
        {
            if (SelectedTask == null) return;
            SelectedTask.DueDate = DateTime.Today.AddDays(1);
            SelectedTask.DueEndDate = null;
            SelectedTask.DueEndTime = string.Empty;
            SelectedTask.DueAllDay = false;
            SelectedTask.Touch();
            ScheduleSave();
            RefreshView();
        }

        public void ClearDue()
        {
            if (SelectedTask == null) return;
            SelectedTask.DueDate = null;
            SelectedTask.DueEndDate = null;
            SelectedTask.DueTime = string.Empty;
            SelectedTask.DueEndTime = string.Empty;
            SelectedTask.DueAllDay = false;
            SelectedTask.Touch();
            ScheduleSave();
            RefreshView();
        }

        public void UpdateSelectedTaskRichText(string html, string text)
        {
            var task = SelectedTask;
            if (task == null)
            {
                return;
            }

            task.NotesHtml = html ?? string.Empty;
            task.Notes = text ?? string.Empty;
            task.Touch();
            ScheduleSave();
        }

        public void SetSelectedDue(DateTime? date, string time)
        {
            SetSelectedDue(date, time, null, string.Empty, false);
        }

        public void SetSelectedDue(
            DateTime? date,
            string time,
            DateTime? endDate,
            string endTime,
            bool allDay,
            string timeZoneId = null)
        {
            if (SelectedTask == null)
            {
                return;
            }

            SelectedTask.DueDate = date;
            SelectedTask.DueEndDate = date.HasValue ? endDate : null;
            SelectedTask.DueTime = date.HasValue ? DueDateFormatter.NormalizeTime(time) : string.Empty;
            SelectedTask.DueEndTime = date.HasValue && endDate.HasValue
                ? DueDateFormatter.NormalizeTime(endTime)
                : string.Empty;
            SelectedTask.DueAllDay = date.HasValue && allDay;
            if (!date.HasValue)
            {
                SelectedTask.TimeZoneId = string.Empty;
            }
            else if (timeZoneId != null && Settings.TimeZoneEnabled)
            {
                SelectedTask.TimeZoneId = timeZoneId;
            }

            SelectedTask.Touch();
            ScheduleSave();
            RefreshView();
        }

        public void SetSubtaskDue(
            Subtask subtask,
            DateTime? date,
            string time,
            DateTime? endDate,
            string endTime,
            bool allDay,
            string timeZoneId = null)
        {
            if (subtask == null)
            {
                return;
            }

            subtask.DueDate = date;
            subtask.DueEndDate = date.HasValue ? endDate : null;
            subtask.DueTime = date.HasValue ? DueDateFormatter.NormalizeTime(time) : string.Empty;
            subtask.DueEndTime = date.HasValue && endDate.HasValue
                ? DueDateFormatter.NormalizeTime(endTime)
                : string.Empty;
            subtask.DueAllDay = date.HasValue && allDay;
            if (date.HasValue && timeZoneId != null && Settings.TimeZoneEnabled)
            {
                subtask.TimeZoneId = timeZoneId;
            }
            else if (!date.HasValue)
            {
                subtask.TimeZoneId = string.Empty;
            }

            SelectedTask?.Touch();
            ScheduleSave();
        }

        public void ClearSubtaskDue(Subtask subtask)
        {
            if (subtask == null)
            {
                return;
            }

            subtask.DueDate = null;
            subtask.DueEndDate = null;
            subtask.DueTime = string.Empty;
            subtask.DueEndTime = string.Empty;
            subtask.DueAllDay = false;
            SelectedTask?.Touch();
            ScheduleSave();
        }

        public void ClearSelectedDue()
        {
            if (SelectedTask == null)
            {
                return;
            }

            SelectedTask.DueDate = null;
            SelectedTask.DueEndDate = null;
            SelectedTask.DueTime = string.Empty;
            SelectedTask.DueEndTime = string.Empty;
            SelectedTask.DueAllDay = false;
            SelectedTask.Touch();
            ScheduleSave();
            RefreshView();
        }

        public void RefreshTagChoices()
        {
            RefreshKnownTags();
            _tagChoices.Clear();
            if (SelectedTask == null)
            {
                return;
            }

            var names = new List<string>();
            void AddName(string name)
            {
                var trimmed = (name ?? string.Empty).Trim();
                if (trimmed.Length == 0 ||
                    names.Any(x => string.Equals(x, trimmed, StringComparison.OrdinalIgnoreCase)))
                {
                    return;
                }

                names.Add(trimmed);
            }

            foreach (var preset in _tagPresets)
            {
                AddName(preset.Name);
            }

            foreach (var task in Tasks.Where(x => !x.IsDeleted))
            {
                foreach (var tag in task.Tags)
                {
                    AddName(tag);
                }
            }

            foreach (var tag in SelectedTask.Tags)
            {
                AddName(tag);
            }

            foreach (var name in names)
            {
                _tagChoices.Add(new TagChoiceItem
                {
                    Name = name,
                    IsSelected = SelectedTask.Tags.Any(x =>
                        string.Equals(x, name, StringComparison.OrdinalIgnoreCase))
                });
            }
        }

        public void ToggleTag(TagChoiceItem item)
        {
            if (item == null || SelectedTask == null || string.IsNullOrWhiteSpace(item.Name))
            {
                return;
            }

            var existing = SelectedTask.Tags.FirstOrDefault(x =>
                string.Equals(x, item.Name, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                SelectedTask.Tags.Add(item.Name.Trim());
            }
            else
            {
                SelectedTask.Tags.Remove(existing);
            }

            SelectedTask.Touch();
            RefreshTagChoices();
            ScheduleSave();
            RefreshView();
        }

        public bool AddTagPreset(string name)
        {
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0 || name.Length > 24)
            {
                return false;
            }

            if (_tagPresets.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            _tagPresets.Add(new TagPreset { Name = name });
            RefreshTagChoices();
            ScheduleSave();
            RefreshView();
            return true;
        }

        public void AddTagPreset()
        {
            var name = (NewTagPresetName ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                ShowSnackbar("先输入一个标签名", false);
                return;
            }

            if (name.Length > 24)
            {
                ShowSnackbar("标签名最多 24 个字符", false);
                return;
            }

            if (!AddTagPreset(name))
            {
                ShowSnackbar("这个标签已经在预设里了", false);
                return;
            }

            NewTagPresetName = string.Empty;
            ShowSnackbar("已添加常用标签「" + name + "」", false);
        }

        public void DeleteTagPreset(TagPreset preset)
        {
            if (preset == null)
            {
                return;
            }

            _tagPresets.Remove(preset);
            RefreshTagChoices();
            ScheduleSave();
            RefreshView();
            ShowSnackbar("已移除常用标签「" + preset.Name + "」", false);
        }

        public List<string> GetKnownTags()
        {
            var result = new List<string>();
            void Add(string value)
            {
                var trimmed = (value ?? string.Empty).Trim();
                if (trimmed.Length > 0 &&
                    !result.Any(x => string.Equals(x, trimmed, StringComparison.OrdinalIgnoreCase)))
                {
                    result.Add(trimmed);
                }
            }

            foreach (var preset in _tagPresets)
            {
                Add(preset.Name);
            }

            foreach (var task in Tasks.Where(x => !x.IsDeleted))
            {
                foreach (var tag in task.Tags)
                {
                    Add(tag);
                }
            }

            foreach (var note in Notes)
            {
                foreach (var tag in note.Tags)
                {
                    Add(tag);
                }
            }

            return result.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private void RefreshKnownTags()
        {
            var tags = GetKnownTags();
            if (_knownTags.SequenceEqual(tags, StringComparer.CurrentCultureIgnoreCase))
            {
                return;
            }

            _knownTags.Clear();
            foreach (var tag in tags)
            {
                _knownTags.Add(tag);
            }
        }

        public string ValidateFilterName(string name, TaskFilterDefinition except = null)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                return "过滤器名称不能为空。";
            }

            if (trimmed.Length > 20)
            {
                return "过滤器名称最多 20 个字符。";
            }

            if (_taskFilters.Any(x => x != except &&
                                      string.Equals(x.Name, trimmed, StringComparison.CurrentCultureIgnoreCase)))
            {
                return "已经有同名过滤器了，换一个名字吧。";
            }

            return null;
        }

        public int CountFilter(TaskFilterDefinition definition)
        {
            if (definition == null)
            {
                return 0;
            }

            return Tasks.Count(task =>
                !task.IsDeleted &&
                (definition.Conditions.Count > 0
                    ? TaskQuery.MatchesFilterConditions(task, definition.Conditions, definition.MatchAll)
                    : (definition.Tags.Count == 0 ||
                       TaskQuery.MatchesFilterTags(task, definition.Tags, definition.MatchAll))) &&
                (string.IsNullOrWhiteSpace(definition.SearchText) ||
                 TaskQuery.MatchesSearch(task, definition.SearchText)));
        }

        public TaskFilterDefinition SaveCustomFilter(
            TaskFilterDefinition existing,
            string name,
            IEnumerable<string> tags,
            bool matchAll,
            string searchText = null,
            IEnumerable<TaskFilterCondition> conditions = null,
            bool useAdvanced = false)
        {
            var selectedTags = (tags ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var keyword = (searchText ?? string.Empty).Trim();
            var selectedConditions = (conditions ?? Enumerable.Empty<TaskFilterCondition>())
                .Where(x => x != null)
                .Select(x => new TaskFilterCondition
                {
                    Field = x.Field,
                    Operator = x.Operator,
                    Value = (x.Value ?? string.Empty).Trim(),
                    Value2 = (x.Value2 ?? string.Empty).Trim()
                })
                .Where(x => !string.IsNullOrWhiteSpace(x.Value))
                .ToList();
            if (selectedTags.Count == 0 && keyword.Length == 0 && selectedConditions.Count == 0)
            {
                ShowSnackbar("过滤器至少需要一个条件", false);
                return null;
            }

            var error = ValidateFilterName(name, existing);
            if (!string.IsNullOrWhiteSpace(error))
            {
                ShowSnackbar(error, false);
                return null;
            }

            if (existing == null)
            {
                existing = new TaskFilterDefinition();
                _taskFilters.Add(existing);
            }

            existing.Name = name.Trim();
            existing.Tags = new ObservableCollection<string>(selectedTags);
            existing.MatchAll = matchAll;
            existing.SearchText = keyword;
            existing.Conditions = new ObservableCollection<TaskFilterCondition>(selectedConditions);
            existing.UseAdvanced = useAdvanced;
            if (_viewKind == TaskViewKind.Filter && _currentCustomFilterId == existing.Id)
            {
                _currentFilterTags = selectedTags;
                _currentFilterConditions = selectedConditions;
                _currentFilterMatchAll = matchAll;
                _currentFilterSearch = keyword;
                _currentFilterLabel = existing.Name;
            }

            RebuildFilterNavigation();
            UpdateCounts(DateTime.Now);
            UpdateActiveNavigation();
            RefreshView();
            ScheduleSave();
            ShowSnackbar("已保存过滤器「" + existing.Name + "」", false);
            return existing;
        }

        public void DeleteCustomFilter(TaskFilterDefinition definition)
        {
            if (definition == null || !_taskFilters.Contains(definition))
            {
                return;
            }

            var wasCurrent = _viewKind == TaskViewKind.Filter &&
                             _currentCustomFilterId == definition.Id;
            _taskFilters.Remove(definition);
            RebuildFilterNavigation();
            if (wasCurrent)
            {
                NavigateTo(TaskViewKind.All, null);
            }
            else
            {
                UpdateCounts(DateTime.Now);
                UpdateActiveNavigation();
                RefreshView();
            }

            ScheduleSave();
            ShowSnackbar("已删除过滤器「" + definition.Name + "」", false);
        }

        public void ResetUiModules()
        {
            Settings.ShowLists = true;
            Settings.ShowTags = true;
            Settings.ShowFilters = true;
            Settings.ShowQuickAddModule = true;
            Settings.ShowCompletedGroup = true;
            Settings.ShowDetailNotes = true;
            Settings.ShowDetailSubtasks = true;
            Settings.ShowDetailAttachments = true;
            RefreshView();
            ScheduleSave();
            ShowSnackbar("界面模块已恢复默认", false);
        }

        public void RefreshBackground()
        {
            ImageSource source = null;
            var relative = (Settings.BackgroundImagePath ?? string.Empty).Trim();
            if (relative.Length > 0)
            {
                try
                {
                    var full = Path.IsPathRooted(relative)
                        ? relative
                        : Path.Combine(DataRoot, relative);
                    if (File.Exists(full))
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                        bitmap.UriSource = new Uri(full, UriKind.Absolute);
                        bitmap.EndInit();
                        bitmap.Freeze();
                        source = bitmap;
                    }
                }
                catch (Exception ex)
                {
                    Log(ex, "加载自定义背景失败");
                }
            }

            if (source == null)
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri("pack://application:,,,/Assets/sidebar-mountains.png", UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                source = bitmap;
            }

            BackgroundImageSource = source;
        }

        public void ChooseBackground()
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择背景图片",
                Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif|所有文件|*.*",
                CheckFileExists = true
            };
            var owner = Application.Current?.Windows
                            .OfType<Window>()
                            .FirstOrDefault(x => x.IsActive)
                        ?? Application.Current?.MainWindow;
            var picked = owner != null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
            if (picked != true)
            {
                return;
            }

            try
            {
                var directory = Path.Combine(DataRoot, "background");
                Directory.CreateDirectory(directory);
                var extension = Path.GetExtension(dialog.FileName).ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(extension))
                {
                    extension = ".png";
                }

                var target = Path.Combine(directory, "custom" + extension);
                File.Copy(dialog.FileName, target, true);
                Settings.BackgroundImagePath = Path.Combine("background", "custom" + extension);
                RefreshBackground();
                ScheduleSave();
                ShowSnackbar("背景已更新", false);
            }
            catch (Exception ex)
            {
                Log(ex, "设置自定义背景失败");
                _dialogs.ShowMessage("背景设置失败", "无法复制这张图片：" + Environment.NewLine + ex.Message);
            }
        }

        public void ResetBackground()
        {
            Settings.BackgroundImagePath = string.Empty;
            RefreshBackground();
            ScheduleSave();
            ShowSnackbar("已恢复默认背景", false);
        }

        public void RefreshAvatar()
        {
            ImageSource source = null;
            var relative = (Settings.AvatarImagePath ?? string.Empty).Trim();
            if (relative.Length > 0)
            {
                try
                {
                    var full = Path.IsPathRooted(relative)
                        ? relative
                        : Path.Combine(DataRoot, relative);
                    if (File.Exists(full))
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                        bitmap.UriSource = new Uri(full, UriKind.Absolute);
                        bitmap.EndInit();
                        bitmap.Freeze();
                        source = bitmap;
                    }
                }
                catch (Exception ex)
                {
                    Log(ex, "加载头像失败");
                }
            }

            AvatarImageSource = source;
        }

        public void ChooseAvatar()
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择头像图片",
                Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif|所有文件|*.*",
                CheckFileExists = true
            };
            var owner = Application.Current?.Windows
                            .OfType<Window>()
                            .FirstOrDefault(x => x.IsActive)
                        ?? Application.Current?.MainWindow;
            var picked = owner != null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
            if (picked != true)
            {
                return;
            }

            try
            {
                var directory = Path.Combine(DataRoot, "avatar");
                Directory.CreateDirectory(directory);
                var extension = Path.GetExtension(dialog.FileName).ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(extension))
                {
                    extension = ".png";
                }

                var target = Path.Combine(directory, "custom" + extension);
                File.Copy(dialog.FileName, target, true);
                Settings.AvatarImagePath = Path.Combine("avatar", "custom" + extension);
                RefreshAvatar();
                ScheduleSave();
                ShowSnackbar("头像已更新", false);
            }
            catch (Exception ex)
            {
                Log(ex, "设置头像失败");
                _dialogs.ShowMessage("头像设置失败", "无法复制这张图片：" + Environment.NewLine + ex.Message);
            }
        }

        public void ResetAvatar()
        {
            Settings.AvatarImagePath = string.Empty;
            RefreshAvatar();
            ScheduleSave();
            ShowSnackbar("已恢复默认头像", false);
        }

        private void StartNewTaskPage()
        {
            var listId = _viewKind == TaskViewKind.List ? _currentListId : (Guid?)null;
            NavigateTo(TaskViewKind.All, null);

            var draft = new QuickAddDraft
            {
                Title = "未命名任务",
                ListId = listId
            };
            ApplyTemplateToDraft(draft);
            var task = new TaskItem
            {
                Title = draft.Title,
                ListId = draft.ListId,
                DueDate = draft.DueDate,
                DueTime = draft.DueTime,
                Priority = draft.Priority,
                ReminderProfileId = Settings.ReminderProfiles?.FirstOrDefault()?.Id,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            foreach (var tag in draft.Tags)
            {
                task.Tags.Add(tag);
            }

            ApplyTemplateContent(task);
            Tasks.Insert(0, task);
            SelectedTask = task;
            ScheduleSave();
            RefreshView();
            SelectedTask = task;
            NewTaskPageRequested?.Invoke(this, EventArgs.Empty);
        }

        private void RebuildTaskTypeOptions()
        {
            _taskTypeOptions.Clear();
            _taskTypeOptions.Add(new TaskTypeOption { Value = ItemType.Task, Label = "任务" });
            _taskTypeOptions.Add(new TaskTypeOption { Value = ItemType.Note, Label = "笔记" });

            _syncingSearchFilters = true;
            var selectedSearchType = _selectedSearchType;
            _searchTypeOptions.Clear();
            _searchTypeOptions.Add(new SearchFilterOption { Value = "all", Label = "所有类型" });
            _searchTypeOptions.Add(new SearchFilterOption { Value = ItemType.Task, Label = "任务" });
            _searchTypeOptions.Add(new SearchFilterOption { Value = ItemType.Note, Label = "笔记" });
            _searchTypeOptions.Add(new SearchFilterOption { Value = "files", Label = "收纳盒文件" });

            _searchFileTypeOptions.Clear();
            _searchFileTypeOptions.Add(new SearchFilterOption { Value = "all", Label = "所有" });
            _searchFileTypeOptions.Add(new SearchFilterOption { Value = "image", Label = "图片" });
            _searchFileTypeOptions.Add(new SearchFilterOption { Value = "document", Label = "文档" });
            _searchFileTypeOptions.Add(new SearchFilterOption { Value = "score", Label = "乐谱" });
            _searchFileTypeOptions.Add(new SearchFilterOption { Value = "audio", Label = "音频" });
            _searchFileTypeOptions.Add(new SearchFilterOption { Value = "video", Label = "视频" });
            _searchFileTypeOptions.Add(new SearchFilterOption { Value = "archive", Label = "压缩包" });
            _searchFileTypeOptions.Add(new SearchFilterOption { Value = "folder", Label = "文件夹" });
            _searchFileTypeOptions.Add(new SearchFilterOption { Value = "other", Label = "其他" });

            if (_searchTypeOptions.All(x => x.Value != selectedSearchType))
            {
                _selectedSearchType = "all";
            }

            if (_searchFileTypeOptions.All(x => x.Value != _selectedSearchFileType))
            {
                _selectedSearchFileType = "all";
            }

            OnPropertyChanged(nameof(SelectedSearchType));
            OnPropertyChanged(nameof(ShowSearchFileTypeFilter));
            OnPropertyChanged(nameof(SelectedSearchFileType));
            OnPropertyChanged(nameof(SearchFileTypeLabel));
            OnPropertyChanged(nameof(SearchFileTypeButtonLabel));
            _syncingSearchFilters = false;
        }

        private void EnsureReminderProfiles()
        {
            if (Settings.ReminderProfiles == null)
            {
                Settings.ReminderProfiles = new ObservableCollection<TaskReminderProfile>();
            }

            if (Settings.ReminderProfiles.Count == 0)
            {
                Settings.ReminderProfiles.Add(new TaskReminderProfile
                {
                    Name = "默认提醒",
                    PopupText = "该做这件事了"
                });
            }

            var seen = new HashSet<Guid>();
            var index = 0;
            foreach (var profile in Settings.ReminderProfiles.Where(x => x != null))
            {
                index++;
                if (profile.Id == Guid.Empty || !seen.Add(profile.Id))
                {
                    profile.Id = Guid.NewGuid();
                    seen.Add(profile.Id);
                }

                if (string.IsNullOrWhiteSpace(profile.Name))
                {
                    profile.Name = index == 1 ? "默认提醒" : "提醒 " + index;
                }

                if (string.IsNullOrWhiteSpace(profile.PopupText))
                {
                    profile.PopupText = "该做这件事了";
                }
            }

            var defaultProfile = Settings.ReminderProfiles.FirstOrDefault();
            if (defaultProfile != null)
            {
                if (Settings.FocusEndReminderProfileId == null)
                {
                    Settings.FocusEndReminderProfileId = defaultProfile.Id;
                }
                if (Settings.FocusBreakReminderProfileId == null)
                {
                    Settings.FocusBreakReminderProfileId = defaultProfile.Id;
                }
                foreach (var task in Tasks.Where(x => !x.ReminderProfileId.HasValue))
                {
                    task.ReminderProfileId = defaultProfile.Id;
                }
            }
        }

        public TaskReminderProfile GetReminderProfile(TaskItem task)
        {
            return GetReminderProfile(task?.ReminderProfileId);
        }

        public TaskReminderProfile GetReminderProfile(Guid? profileId)
        {
            EnsureReminderProfiles();
            if (profileId.HasValue)
            {
                var matched = Settings.ReminderProfiles.FirstOrDefault(x => x.Id == profileId.Value);
                if (matched != null)
                {
                    return matched;
                }
            }

            return Settings.ReminderProfiles.FirstOrDefault();
        }

        private void AddReminderProfile()
        {
            EnsureReminderProfiles();
            var index = Settings.ReminderProfiles.Count + 1;
            var profile = new TaskReminderProfile
            {
                Name = "提醒 " + index,
                PopupText = "该做这件事了"
            };
            Settings.ReminderProfiles.Add(profile);
            ScheduleSave();
            ShowSnackbar("已新建提醒「" + profile.Name + "」，可以在设置中修改声音和背景。", false);
        }

        private void DeleteReminderProfile(object parameter)
        {
            EnsureReminderProfiles();
            if (Settings.ReminderProfiles.Count <= 1)
            {
                ShowSnackbar("至少保留一个提醒模板", false);
                return;
            }

            var id = ReminderIdFrom(parameter);
            var profile = id.HasValue
                ? Settings.ReminderProfiles.FirstOrDefault(x => x.Id == id.Value)
                : parameter as TaskReminderProfile;
            if (profile == null)
            {
                return;
            }

            foreach (var task in Tasks.Where(x => x.ReminderProfileId == profile.Id))
            {
                task.ReminderProfileId = null;
            }

            Settings.ReminderProfiles.Remove(profile);
            var fallback = Settings.ReminderProfiles.FirstOrDefault();
            foreach (var task in Tasks.Where(x => !x.ReminderProfileId.HasValue))
            {
                task.ReminderProfileId = fallback?.Id;
            }

            ScheduleSave();
            ShowSnackbar("已删除提醒「" + profile.DisplayName + "」", false);
        }

        private static Guid? ReminderIdFrom(object parameter)
        {
            if (parameter is Guid id)
            {
                return id;
            }

            if (parameter is TaskReminderProfile profile)
            {
                return profile.Id;
            }

            if (parameter is string text && Guid.TryParse(text, out var parsed))
            {
                return parsed;
            }

            return null;
        }

        private void ChooseReminderSound(object parameter)
        {
            var profile = GetReminderProfile(ReminderIdFrom(parameter));
            if (profile == null)
            {
                return;
            }

            var dialog = new OpenFileDialog
            {
                Title = "选择提醒铃声",
                Filter = "声音文件|*.wav;*.mp3;*.wma;*.m4a|所有文件|*.*",
                CheckFileExists = true
            };
            var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive)
                        ?? Application.Current?.MainWindow;
            if ((owner != null ? dialog.ShowDialog(owner) : dialog.ShowDialog()) != true)
            {
                return;
            }

            try
            {
                var directory = Path.Combine(DataRoot, "reminders");
                Directory.CreateDirectory(directory);
                var extension = Path.GetExtension(dialog.FileName).ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(extension))
                {
                    extension = ".wav";
                }

                var name = "sound-" + profile.Id.ToString("N") + extension;
                File.Copy(dialog.FileName, Path.Combine(directory, name), true);
                profile.SoundPath = Path.Combine("reminders", name);
                ScheduleSave();
                ShowSnackbar("提醒铃声已更新", false);
            }
            catch (Exception ex)
            {
                Log(ex, "设置提醒铃声失败");
                _dialogs.ShowMessage("提醒铃声设置失败", ex.Message);
            }
        }

        private void ChooseReminderBackground(object parameter)
        {
            var profile = GetReminderProfile(ReminderIdFrom(parameter));
            if (profile == null)
            {
                return;
            }

            var dialog = new OpenFileDialog
            {
                Title = "选择提醒弹窗背景",
                Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif|所有文件|*.*",
                CheckFileExists = true
            };
            var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive)
                        ?? Application.Current?.MainWindow;
            if ((owner != null ? dialog.ShowDialog(owner) : dialog.ShowDialog()) != true)
            {
                return;
            }

            try
            {
                var directory = Path.Combine(DataRoot, "reminders");
                Directory.CreateDirectory(directory);
                var extension = Path.GetExtension(dialog.FileName).ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(extension))
                {
                    extension = ".png";
                }

                var name = "background-" + profile.Id.ToString("N") + extension;
                File.Copy(dialog.FileName, Path.Combine(directory, name), true);
                profile.BackgroundPath = Path.Combine("reminders", name);
                ScheduleSave();
                ShowSnackbar("提醒弹窗背景已更新", false);
            }
            catch (Exception ex)
            {
                Log(ex, "设置提醒弹窗背景失败");
                _dialogs.ShowMessage("提醒弹窗背景设置失败", ex.Message);
            }
        }

        private void ClearReminderProfile(object parameter)
        {
            var profile = GetReminderProfile(ReminderIdFrom(parameter));
            if (profile == null)
            {
                return;
            }

            profile.SoundPath = string.Empty;
            profile.BackgroundPath = string.Empty;
            profile.PopupText = "该做这件事了";
            ScheduleSave();
            ShowSnackbar("已恢复默认提醒外观", false);
        }

        private void EnsureNoteTaskType()
        {
            // Types are fixed now; remove any legacy custom task types.
            Settings.TaskTypes?.Clear();
        }

        private void MigrateLegacyNoteTasks()
        {
            var legacy = Tasks.Where(x =>
                    !x.IsDeleted &&
                    string.Equals((x.TaskType ?? string.Empty).Trim(), "笔记", StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (var task in legacy)
            {
                var note = new NoteItem
                {
                    Title = string.IsNullOrWhiteSpace(task.Title) ? "未命名笔记" : task.Title,
                    ContentText = task.Notes ?? string.Empty,
                    ContentHtml = task.NotesHtml ?? string.Empty,
                    ListId = task.ListId ?? Guid.Empty,
                    Priority = task.Priority,
                    TaskType = ItemType.Note,
                    CreatedAt = task.CreatedAt,
                    UpdatedAt = task.UpdatedAt,
                    IsPinned = task.IsPinned
                };
                foreach (var tag in task.Tags)
                {
                    if (!string.IsNullOrWhiteSpace(tag) &&
                        !note.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                    {
                        note.Tags.Add(tag);
                    }
                }

                Notes.Add(note);
                Tasks.Remove(task);
            }
        }

        public NoteItem CreateNote(NoteTemplate template)
        {
            var title = string.IsNullOrWhiteSpace(template?.Title)
                ? (string.IsNullOrWhiteSpace(template?.Name) ? "新笔记" : template.Name)
                : template.Title;
            var content = template?.Content ?? string.Empty;
            var contentHtml = template?.ContentHtml ?? string.Empty;
            if (string.IsNullOrWhiteSpace(contentHtml) && !string.IsNullOrWhiteSpace(content))
            {
                contentHtml = "<p>" + System.Net.WebUtility.HtmlEncode(content)
                    .Replace("\r\n", "\n")
                    .Replace("\r", "\n")
                    .Replace("\n", "<br>") + "</p>";
            }

            var listId = template?.ListId ?? Guid.Empty;
            if (listId != Guid.Empty && Lists.All(x => x.Id != listId))
            {
                listId = Guid.Empty;
            }

            var note = new NoteItem
            {
                Title = title,
                ContentText = content,
                ContentHtml = contentHtml,
                ListId = listId,
                Priority = template?.Priority ?? TaskPriority.None,
                IsPinned = template?.IsPinned ?? false,
                TaskType = ItemType.Note,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            if (!string.IsNullOrWhiteSpace(template?.TagsText))
            {
                foreach (var tag in template.TagsText.Split(
                             new[] { ' ', ',', '，', ';', '；' },
                             StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!string.Equals(tag, "笔记", StringComparison.OrdinalIgnoreCase) &&
                        !note.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                    {
                        note.Tags.Add(tag);
                    }
                }
            }

            Notes.Insert(0, note);
            note.AddActivity(CurrentUserName, "创建笔记",
                template == null ? null : "使用模板「" + (string.IsNullOrWhiteSpace(template.Name) ? "未命名模板" : template.Name) + "」");
            ScheduleSave();
            return note;
        }

        public void DeleteNote(NoteItem note)
        {
            if (note != null)
            {
                Notes.Remove(note);
                ScheduleSave();
            }
        }

        public void NotifyNotesChanged()
        {
            ScheduleSave();
        }

        public void RecordNoteActivity(NoteItem note, string action, string detail = null)
        {
            if (note == null || string.IsNullOrWhiteSpace(action))
            {
                return;
            }

            note.AddActivity(CurrentUserName, action, detail);
            ScheduleSave();
        }

        public TaskItem ConvertNoteToTask(NoteItem note, bool removeSource = true)
        {
            if (note == null)
            {
                return null;
            }

            var task = new TaskItem
            {
                Title = note.DisplayTitle,
                Notes = note.ContentText ?? string.Empty,
                NotesHtml = note.ContentHtml ?? string.Empty,
                ListId = note.ListId == Guid.Empty ? (Guid?)null : note.ListId,
                Priority = note.Priority,
                TaskType = ItemType.Task,
                ReminderProfileId = Settings.ReminderProfiles?.FirstOrDefault()?.Id,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            foreach (var tag in note.Tags)
            {
                if (!string.IsNullOrWhiteSpace(tag) && !task.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                {
                    task.Tags.Add(tag);
                }
            }

            Tasks.Insert(0, task);
            if (removeSource)
            {
                Notes.Remove(note);
            }

            ScheduleSave();
            RefreshView();
            return task;
        }

        public NoteItem ConvertTaskToNote(TaskItem task, bool removeSource = true)
        {
            if (task == null)
            {
                return null;
            }

            var note = new NoteItem
            {
                Title = string.IsNullOrWhiteSpace(task.Title) ? "未命名笔记" : task.Title,
                ContentText = task.Notes ?? string.Empty,
                ContentHtml = task.NotesHtml ?? string.Empty,
                ListId = task.ListId ?? Guid.Empty,
                Priority = task.Priority,
                TaskType = ItemType.Note,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            foreach (var tag in task.Tags)
            {
                if (!string.IsNullOrWhiteSpace(tag) && !note.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                {
                    note.Tags.Add(tag);
                }
            }

            Notes.Insert(0, note);
            note.AddActivity(CurrentUserName, "从任务转换", "来源任务：" + (task.Title ?? string.Empty));
            if (removeSource)
            {
                if (ReferenceEquals(SelectedTask, task))
                {
                    CloseDetail();
                }

                Tasks.Remove(task);
            }

            ScheduleSave();
            RefreshView();
            return note;
        }

        public void CreateNoteFromTemplate(NoteTemplate template)
        {
            CreateNote(template);
        }

        public NoteTemplate AddNoteTemplateFromNote(NoteItem note)
        {
            if (note == null)
            {
                return null;
            }

            if (Settings.NoteTemplates == null)
            {
                Settings.NoteTemplates = new ObservableCollection<NoteTemplate>();
            }

            var template = new NoteTemplate
            {
                Name = note.DisplayTitle,
                Title = note.DisplayTitle,
                TagsText = string.Join(" ", note.Tags),
                Content = note.ContentText ?? string.Empty,
                ContentHtml = note.ContentHtml ?? string.Empty,
                ListId = note.ListId ?? Guid.Empty,
                Priority = note.Priority,
                IsPinned = note.IsPinned
            };
            Settings.NoteTemplates.Insert(0, template);
            ScheduleSave();
            return template;
        }

        private void EnsureTaskTemplates()
        {
            if (Settings.TaskTemplates == null)
            {
                Settings.TaskTemplates = new ObservableCollection<TaskTemplate>();
            }

            for (var i = Settings.TaskTemplates.Count - 1; i >= 0; i--)
            {
                if (Settings.TaskTemplates[i] == null)
                {
                    Settings.TaskTemplates.RemoveAt(i);
                }
            }

            if (Settings.TaskTemplates.Count == 0)
            {
                Settings.TaskTemplates.Add(Settings.TaskTemplate ?? new TaskTemplate());
            }

            if (Settings.TaskTemplate == null ||
                !Settings.TaskTemplates.Contains(Settings.TaskTemplate))
            {
                Settings.TaskTemplate = Settings.TaskTemplates[0];
            }

            for (var i = 0; i < Settings.TaskTemplates.Count; i++)
            {
                var template = Settings.TaskTemplates[i];
                if (string.IsNullOrWhiteSpace(template.Name))
                {
                    template.Name = i == 0 ? "默认任务模板" : "任务模板 " + (i + 1);
                }
            }
        }

        private void AddTaskTemplate()
        {
            EnsureTaskTemplates();
            var template = new TaskTemplate
            {
                Name = "任务模板 " + (Settings.TaskTemplates.Count + 1),
                Enabled = true
            };
            Settings.TaskTemplates.Add(template);
            SelectedTaskTemplate = template;
            ScheduleSave();
        }

        private void DeleteTaskTemplate(TaskTemplate template)
        {
            EnsureTaskTemplates();
            if (template == null || Settings.TaskTemplates.Count <= 1)
            {
                ShowToast("至少保留一个任务模板");
                return;
            }

            Settings.TaskTemplates.Remove(template);
            SelectedTaskTemplate = Settings.TaskTemplates[0];
            ScheduleSave();
        }

        private void AddNoteTemplate()
        {
            if (Settings.NoteTemplates == null)
            {
                Settings.NoteTemplates = new ObservableCollection<NoteTemplate>();
            }

            var template = new NoteTemplate
            {
                Name = "新笔记模板",
                Title = "新笔记",
                TagsText = string.Empty,
                Content = string.Empty
            };
            Settings.NoteTemplates.Add(template);
            SelectedNoteTemplate = template;
            ScheduleSave();
        }

        private void DeleteNoteTemplate(NoteTemplate template)
        {
            if (template == null || Settings.NoteTemplates == null)
            {
                return;
            }

            Settings.NoteTemplates.Remove(template);
            if (ReferenceEquals(SelectedNoteTemplate, template))
            {
                SelectedNoteTemplate = Settings.NoteTemplates.FirstOrDefault();
            }

            ScheduleSave();
        }

        private void EnsureRailSettings()
        {
            if (Settings.RailItemSettings == null)
            {
                Settings.RailItemSettings = new ObservableCollection<RailItemSetting>();
            }

            var defaults = new[]
            {
                new RailItemSetting { Kind = "all", Order = 0 },
                new RailItemSetting { Kind = "calendar", Order = 1 },
                new RailItemSetting { Kind = "quadrant", Order = 2 },
                new RailItemSetting { Kind = "search", Order = 3 },
                new RailItemSetting { Kind = "add", Order = 4 }
            };
            foreach (var item in defaults)
            {
                if (Settings.RailItemSettings.All(x =>
                        !string.Equals(x.Kind, item.Kind, StringComparison.OrdinalIgnoreCase)))
                {
                    Settings.RailItemSettings.Add(item);
                }
            }

            foreach (var kind in new[] { "storage", "flow", "focus" })
            {
                if (Settings.RailItemSettings.Any(x =>
                        string.Equals(x.Kind, kind, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var insertAt = 0;
                for (var i = 0; i < Settings.RailItemSettings.Count; i++)
                {
                    var existing = (Settings.RailItemSettings[i].Kind ?? string.Empty).ToLowerInvariant();
                    if (existing == "all" || existing == "calendar" || existing == "storage" ||
                        existing == "flow" || existing == "focus")
                    {
                        insertAt = i + 1;
                    }
                }

                Settings.RailItemSettings.Insert(insertAt, new RailItemSetting
                {
                    Kind = kind,
                    Order = insertAt,
                    IsVisible = true
                });
            }

            Settings.RailItemSettings = new ObservableCollection<RailItemSetting>(
                Settings.RailItemSettings
                    .Where(x => x != null && !string.IsNullOrWhiteSpace(x.Kind))
                    .OrderBy(x => x.Order));
            for (var i = 0; i < Settings.RailItemSettings.Count; i++)
            {
                Settings.RailItemSettings[i].Order = i;
            }
        }

        private void BuildRailItems()
        {
            EnsureRailSettings();
            _railItems.Clear();
            foreach (var setting in Settings.RailItemSettings.OrderBy(x => x.Order))
            {
                var kind = (setting.Kind ?? string.Empty).ToLowerInvariant();
                var item = new RailItemViewModel
                {
                    Kind = kind,
                    ImageSource = LoadRailIcon(setting.IconPath),
                    IsVisible = setting.IsVisible
                };
                switch (kind)
                {
                    case "all":
                        item.Label = "任务";
                        item.Glyph = "\uE73E";
                        item.ToolTip = "任务";
                        item.Command = NavigateKindCommand;
                        item.CommandParameter = TaskViewKind.All;
                        break;
                    case "calendar":
                        item.Label = "任务日历";
                        item.Glyph = "\uE787";
                        item.ToolTip = "任务日历";
                        item.Command = NavigateKindCommand;
                        item.CommandParameter = TaskViewKind.Calendar;
                        break;
                    case "storage":
                        item.Label = "文件收纳盒";
                        item.Glyph = "\uE8B7";
                        item.ToolTip = "文件收纳盒";
                        break;
                    case "flow":
                        item.Label = "自动整理";
                        item.Glyph = "\uE8F1";
                        item.ToolTip = "自动整理";
                        break;
                    case "focus":
                        item.Label = "番茄专注";
                        item.Glyph = "\uE916";
                        item.ToolTip = "番茄专注";
                        break;
                    case "quadrant":
                        item.Label = "四象限";
                        item.Glyph = "\uE80A";
                        item.ToolTip = "四象限";
                        item.Command = NavigateKindCommand;
                        item.CommandParameter = TaskViewKind.Quadrant;
                        break;
                    case "search":
                        item.Label = "搜索";
                        item.Glyph = "\uE721";
                        item.ToolTip = "搜索";
                        item.Command = OpenSearchCommand;
                        break;
                    case "add":
                        item.Label = "新建任务";
                        item.Glyph = "\uE710";
                        item.ToolTip = "新建任务";
                        item.Command = RailAddTaskCommand;
                        break;
                    default:
                        continue;
                }

                _railItems.Add(item);
            }

            UpdateRailItemStates();
        }

        private ImageSource LoadRailIcon(string relativePath)
        {
            var relative = (relativePath ?? string.Empty).Trim();
            if (relative.Length == 0)
            {
                return null;
            }

            try
            {
                var full = Path.IsPathRooted(relative)
                    ? relative
                    : Path.Combine(DataRoot, relative);
                if (!File.Exists(full))
                {
                    return null;
                }

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bitmap.UriSource = new Uri(full, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null;
            }
        }

        private void UpdateRailItemStates()
        {
            foreach (var item in _railItems)
            {
                item.IsActive = item.Kind == "all"
                    ? IsRailAllActive
                    : item.Kind == "calendar"
                        ? IsRailCalendarActive
                        : item.Kind == "quadrant"
                            ? IsRailQuadrantActive
                            : item.Kind == "search" && IsRailSearchActive;
            }
        }

        public void SetRailItemVisible(RailItemViewModel item, bool visible)
        {
            if (item == null)
            {
                return;
            }

            var setting = Settings.RailItemSettings?.FirstOrDefault(x =>
                string.Equals(x.Kind, item.Kind, StringComparison.OrdinalIgnoreCase));
            if (setting == null)
            {
                return;
            }

            setting.IsVisible = visible;
            item.IsVisible = visible;
            BuildRailItems();
            ScheduleSave();
        }

        private void MoveRailItem(RailItemViewModel item, int delta)
        {
            if (item == null)
            {
                return;
            }

            var settings = Settings.RailItemSettings
                .OrderBy(x => x.Order)
                .ToList();
            var index = settings.FindIndex(x =>
                string.Equals(x.Kind, item.Kind, StringComparison.OrdinalIgnoreCase));
            var next = index + delta;
            if (index < 0 || next < 0 || next >= settings.Count)
            {
                return;
            }

            var moved = settings[index];
            settings.RemoveAt(index);
            settings.Insert(next, moved);
            for (var i = 0; i < settings.Count; i++)
            {
                settings[i].Order = i;
            }

            Settings.RailItemSettings = new ObservableCollection<RailItemSetting>(settings);
            BuildRailItems();
            ScheduleSave();
        }

        private void ChooseRailIcon(RailItemViewModel item)
        {
            if (item == null)
            {
                return;
            }

            var dialog = new OpenFileDialog
            {
                Title = "选择图标图片",
                Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|所有文件|*.*",
                CheckFileExists = true
            };
            var owner = Application.Current?.Windows
                            .OfType<Window>()
                            .FirstOrDefault(x => x.IsActive)
                        ?? Application.Current?.MainWindow;
            var picked = owner != null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
            if (picked != true)
            {
                return;
            }

            try
            {
                var setting = Settings.RailItemSettings.FirstOrDefault(x =>
                    string.Equals(x.Kind, item.Kind, StringComparison.OrdinalIgnoreCase));
                if (setting == null)
                {
                    return;
                }

                var directory = Path.Combine(DataRoot, "icons");
                Directory.CreateDirectory(directory);
                var extension = Path.GetExtension(dialog.FileName).ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(extension))
                {
                    extension = ".png";
                }

                var fileName = "rail-" + item.Kind + extension;
                File.Copy(dialog.FileName, Path.Combine(directory, fileName), true);
                setting.IconPath = Path.Combine("icons", fileName);
                BuildRailItems();
                ScheduleSave();
                ShowSnackbar("图标已更新", false);
            }
            catch (Exception ex)
            {
                Log(ex, "设置图标栏图标失败");
                _dialogs.ShowMessage("图标设置失败", "无法复制这张图片：" + Environment.NewLine + ex.Message);
            }
        }

        private void ResetRailIcon(RailItemViewModel item)
        {
            if (item == null)
            {
                return;
            }

            var setting = Settings.RailItemSettings.FirstOrDefault(x =>
                string.Equals(x.Kind, item.Kind, StringComparison.OrdinalIgnoreCase));
            if (setting == null)
            {
                return;
            }

            setting.IconPath = string.Empty;
            BuildRailItems();
            ScheduleSave();
            ShowSnackbar("已恢复默认图标", false);
        }

        public void AddQuickTimeRange()
        {
            var raw = (NewQuickTimeRange ?? string.Empty).Trim()
                .Replace('–', '-')
                .Replace('—', '-')
                .Replace('~', '-');
            var parts = raw.Split(new[] { '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2)
            {
                ShowSnackbar("请输入类似 09:00-10:00 的快速时间", false);
                return;
            }

            var start = DueDateFormatter.NormalizeTime(parts[0]);
            var end = DueDateFormatter.NormalizeTime(parts[1]);
            if (string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end))
            {
                ShowSnackbar("时间格式不正确，请使用 09:00-10:00", false);
                return;
            }

            if (string.CompareOrdinal(start, end) >= 0)
            {
                ShowSnackbar("结束时间需要晚于开始时间", false);
                return;
            }

            var value = start + "-" + end;
            if (Settings.QuickTimeRanges.Any(x =>
                    string.Equals(x, value, StringComparison.OrdinalIgnoreCase)))
            {
                ShowSnackbar("这个快速时间已经存在", false);
                return;
            }

            Settings.QuickTimeRanges.Add(value);
            NewQuickTimeRange = string.Empty;
            ScheduleSave();
            ShowSnackbar("已添加快速时间 " + start + "–" + end, false);
        }

        public void DeleteQuickTimeRange(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            Settings.QuickTimeRanges.Remove(value);
            ScheduleSave();
            ShowSnackbar("已移除快速时间", false);
        }

        public void NavigateSmart(SmartNavItem item)
        {
            if (item == null) return;
            NavigateTo(item.Kind, null);
        }

        public void NavigateList(TaskList list)
        {
            if (list == null) return;
            NavigateTo(TaskViewKind.List, list.Id);
        }

        public void NavigateTo(TaskViewKind kind, Guid? listId)
        {
            NavigateCore(kind, listId, string.Empty, null, string.Empty);
        }

        public void NavigateTag(TagNavItem tag)
        {
            if (tag == null)
            {
                return;
            }

            NavigateCore(TaskViewKind.Tag, null, tag.Name, null, string.Empty);
        }

        public void NavigateFilter(FilterNavItem filter)
        {
            if (filter == null)
            {
                return;
            }

            if (filter.CustomFilterId.HasValue)
            {
                NavigateCore(
                    TaskViewKind.Filter,
                    null,
                    string.Empty,
                    null,
                    filter.Label,
                    filter.CustomFilterId,
                    filter.Tags,
                    filter.MatchAll,
                    filter.SearchText,
                    filter.Conditions);
                return;
            }

            NavigateCore(TaskViewKind.Filter, null, string.Empty, filter.Kind, filter.Label);
        }

        public void ViewAllCompleted()
        {
            NavigateTo(TaskViewKind.Completed, null);
        }

        public void SetSortMode(SortMode sort)
        {
            if (Settings.Sort == sort)
            {
                return;
            }

            Settings.Sort = sort;
            _syncingSort = true;
            SelectedSortOption = SortOptions.FirstOrDefault(x => x.Value == sort) ?? SortOptions[0];
            _syncingSort = false;
            RefreshView();
        }

        public void SetStatusFilter(StatusFilter status)
        {
            _status = status;
            _syncingStatus = true;
            SelectedStatusOption = StatusOptions.FirstOrDefault(x => x.Value == status) ?? StatusOptions[0];
            _syncingStatus = false;
            RefreshView();
        }

        public void ToggleSection(TaskSection section)
        {
            if (section == null) return;
            section.IsExpanded = !section.IsExpanded;
        }

        public void PostponeSection(TaskSection section)
        {
            if (section == null || section.Tasks.Count == 0)
            {
                return;
            }

            PrepareUndo();
            var today = DateTime.Today;
            var changed = 0;
            foreach (var task in section.Tasks.Where(x => !x.IsCompleted && !x.IsDeleted))
            {
                if (task.DueDate.HasValue && task.DueDate.Value.Date < today)
                {
                    task.DueDate = today;
                    task.Touch();
                    changed++;
                }
            }

            ScheduleSave();
            RefreshView();
            ShowSnackbar(changed > 0 ? "已顺延 " + changed + " 个任务到今天" : "没有需要顺延的任务", changed > 0);
        }

        private void NavigateCore(
            TaskViewKind kind,
            Guid? listId,
            string tag,
            TaskFilterKind? filter,
            string filterLabel,
            Guid? customFilterId = null,
            IList<string> filterTags = null,
            bool filterMatchAll = false,
            string filterSearch = null,
            IList<TaskFilterCondition> filterConditions = null)
        {
            if (kind == TaskViewKind.List && !listId.HasValue)
            {
                kind = TaskViewKind.Inbox;
            }

            _viewKind = kind;
            _currentListId = kind == TaskViewKind.List ? listId : (Guid?)null;
            _currentTag = kind == TaskViewKind.Tag ? (tag ?? string.Empty) : string.Empty;
            _currentFilter = kind == TaskViewKind.Filter ? filter : null;
            _currentCustomFilterId = kind == TaskViewKind.Filter ? customFilterId : null;
            _currentFilterTags = kind == TaskViewKind.Filter && customFilterId.HasValue
                ? (filterTags ?? new List<string>()).ToList()
                : new List<string>();
            _currentFilterConditions = kind == TaskViewKind.Filter && customFilterId.HasValue
                ? (filterConditions ?? new List<TaskFilterCondition>()).ToList()
                : new List<TaskFilterCondition>();
            _currentFilterMatchAll = kind == TaskViewKind.Filter && filterMatchAll;
            _currentFilterSearch = kind == TaskViewKind.Filter ? (filterSearch ?? string.Empty) : string.Empty;
            _currentFilterLabel = kind == TaskViewKind.Filter ? (filterLabel ?? string.Empty) : string.Empty;
            _status = StatusFilter.All;

            _searchTimer.Stop();
            _searchText = string.Empty;
            _isSearchView = false;
            OnPropertyChanged(nameof(SearchText));
            OnPropertyChanged(nameof(IsSearchActive));
            OnPropertyChanged(nameof(IsSearchView));
            OnPropertyChanged(nameof(IsRailSearchActive));
            OnPropertyChanged(nameof(ShowSearchPage));

            _syncingStatus = true;
            SelectedStatusOption = StatusOptions.FirstOrDefault(x => x.Value == _status) ?? StatusOptions[0];
            _syncingStatus = false;

            SelectedTask = null;
            UpdateActiveNavigation();
            RefreshView();
        }

        public void OpenSearchPage()
        {
            _searchTimer.Stop();
            _searchText = string.Empty;
            _isSearchView = true;
            ClearSearchFilters();
            OnPropertyChanged(nameof(SearchText));
            OnPropertyChanged(nameof(IsSearchView));
            OnPropertyChanged(nameof(IsRailSearchActive));
            OnPropertyChanged(nameof(ShowSearchPage));
            SelectedTask = null;
            RefreshView();
        }

        public void CloseSearchPage()
        {
            if (!IsSearchView && !IsSearchActive)
            {
                return;
            }

            _searchTimer.Stop();
            _searchText = string.Empty;
            _isSearchView = false;
            OnPropertyChanged(nameof(SearchText));
            OnPropertyChanged(nameof(IsSearchView));
            OnPropertyChanged(nameof(IsRailSearchActive));
            OnPropertyChanged(nameof(ShowSearchPage));
            NavigateTo(TaskViewKind.All, null);
        }

        public void ClearSearch()
        {
            _searchTimer.Stop();
            _searchText = string.Empty;
            OnPropertyChanged(nameof(SearchText));
            OnPropertyChanged(nameof(IsSearchActive));
            RefreshView();
        }

        public string ValidateListName(string name, TaskList except = null)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                return "清单名称不能为空。";
            }

            if (trimmed.Length > 20)
            {
                return "清单名称最多 20 个字符。";
            }

            if (Lists.Any(x => x != except && string.Equals(x.Name, trimmed, StringComparison.CurrentCultureIgnoreCase)))
            {
                return "已经有同名清单了，换一个名字吧。";
            }

            return null;
        }

        public TaskList AddList(string name, string color)
        {
            var list = new TaskList
            {
                Name = (name ?? string.Empty).Trim(),
                Color = string.IsNullOrWhiteSpace(color) ? "#E8663C" : color
            };
            Lists.Add(list);
            RebuildListChoices();
            RebuildVisibleLists();
            RefreshView();
            ScheduleSave();
            NavigateList(list);
            return list;
        }

        public void UpdateList(TaskList list, string name, string color)
        {
            if (list == null) return;
            list.Name = (name ?? string.Empty).Trim();
            list.Color = string.IsNullOrWhiteSpace(color) ? list.Color : color;
            RebuildListChoices();
            RebuildVisibleLists();
            UpdateActiveNavigation();
            RefreshView();
            ScheduleSave();
        }

        public bool DeleteList(TaskList list)
        {
            if (list == null)
            {
                return false;
            }

            if (!_dialogs.Confirm(
                    "删除清单",
                    "删除「" + list.Name + "」后，清单里的任务会移动到收集箱，任务和附件都不会丢失。",
                    "删除清单",
                    true))
            {
                return false;
            }

            PrepareUndo();
            var wasCurrent = _viewKind == TaskViewKind.List && _currentListId == list.Id;
            foreach (var task in Tasks.Where(x => x.ListId == list.Id).ToList())
            {
                task.ListId = null;
                task.Touch();
            }

            Lists.Remove(list);
            RebuildListChoices();
            RebuildVisibleLists();
            if (wasCurrent)
            {
                NavigateTo(TaskViewKind.Inbox, null);
            }
            else
            {
                UpdateActiveNavigation();
                RefreshView();
            }

            ShowSnackbar("已删除清单「" + list.Name + "」", true);
            ScheduleSave();
            return true;
        }

        public void TogglePinList(TaskList list)
        {
            if (list == null)
            {
                return;
            }

            list.IsPinned = !list.IsPinned;
            RebuildVisibleLists();
            UpdateActiveNavigation();
            ScheduleSave();
            ShowSnackbar(list.IsPinned ? "已置顶「" + list.Name + "」" : "已取消置顶「" + list.Name + "」", false);
        }

        public TaskList DuplicateList(TaskList source)
        {
            if (source == null)
            {
                return null;
            }

            var baseName = source.Name + " 副本";
            var name = baseName;
            var suffix = 2;
            while (Lists.Any(x => string.Equals(x.Name, name, StringComparison.CurrentCultureIgnoreCase)))
            {
                name = baseName + " " + suffix;
                suffix++;
            }

            var copy = new TaskList
            {
                Name = name,
                Color = source.Color,
                IsPinned = false,
                IsArchived = false,
                FolderName = source.FolderName
            };
            Lists.Insert(Math.Min(Lists.IndexOf(source) + 1, Lists.Count), copy);

            var copied = 0;
            foreach (var sourceTask in Tasks.Where(x => x.ListId == source.Id && !x.IsDeleted && !x.IsCompleted).ToList())
            {
                var task = new TaskItem
                {
                    Title = sourceTask.Title,
                    Notes = sourceTask.Notes,
                    ListId = copy.Id,
                    DueDate = sourceTask.DueDate,
                    DueTime = sourceTask.DueTime,
                    DueEndDate = sourceTask.DueEndDate,
                    DueEndTime = sourceTask.DueEndTime,
                    DueAllDay = sourceTask.DueAllDay,
                    TimeZoneId = sourceTask.TimeZoneId,
                    Priority = sourceTask.Priority,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };
                foreach (var tag in sourceTask.Tags)
                {
                    task.Tags.Add(tag);
                }

                foreach (var subtask in sourceTask.Subtasks)
                {
                    task.Subtasks.Add(CloneSubtask(subtask));
                }

                Tasks.Insert(0, task);
                copied++;
            }

            RebuildListChoices();
            RebuildVisibleLists();
            UpdateActiveNavigation();
            RefreshView();
            NavigateList(copy);
            ScheduleSave();
            ShowSnackbar("已复制清单「" + source.Name + "」，包含 " + copied + " 个待办任务（附件不复制）", false);
            return copy;
        }

        public void ShareList(TaskList list)
        {
            if (list == null)
            {
                return;
            }

            try
            {
                var lines = new List<string>
                {
                    "清单：" + list.Name,
                    "任务：" + Tasks.Count(x => x.ListId == list.Id && !x.IsDeleted && !x.IsCompleted) + " 个待办"
                };
                foreach (var task in Tasks.Where(x => x.ListId == list.Id && !x.IsDeleted && !x.IsCompleted)
                             .OrderBy(x => x.DueDate ?? DateTime.MaxValue)
                             .ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase))
                {
                    var due = DueDateFormatter.Format(task, DateTime.Now);
                    lines.Add("- " + task.Title + (string.IsNullOrWhiteSpace(due) ? string.Empty : "（" + due + "）"));
                }

                Clipboard.SetText(string.Join(Environment.NewLine, lines));
                ShowSnackbar("清单摘要已复制到剪贴板", false);
            }
            catch (Exception ex)
            {
                Log(ex, "复制清单摘要失败");
                ShowSnackbar("剪贴板暂时不可用，请稍后再试", false);
            }
        }

        public void ArchiveList(TaskList list)
        {
            if (list == null || list.IsArchived)
            {
                return;
            }

            PrepareUndo();
            var wasCurrent = _viewKind == TaskViewKind.List && _currentListId == list.Id;
            list.IsArchived = true;
            if (wasCurrent)
            {
                NavigateTo(TaskViewKind.All, null);
            }
            else
            {
                RebuildVisibleLists();
                UpdateActiveNavigation();
                RefreshView();
            }

            ScheduleSave();
            ShowSnackbar("已归档「" + list.Name + "」，可在设置中恢复", true);
        }

        public void RestoreList(TaskList list)
        {
            if (list == null || !list.IsArchived)
            {
                return;
            }

            list.IsArchived = false;
            RebuildVisibleLists();
            RebuildListChoices();
            UpdateActiveNavigation();
            RefreshView();
            ScheduleSave();
            ShowSnackbar("已恢复清单「" + list.Name + "」", false);
        }

        public void MoveList(TaskList source, TaskList target, bool after = false)
        {
            if (source == null || target == null || ReferenceEquals(source, target))
            {
                return;
            }

            var oldIndex = Lists.IndexOf(source);
            var targetIndex = Lists.IndexOf(target);
            if (oldIndex < 0 || targetIndex < 0)
            {
                return;
            }

            Lists.Remove(source);
            targetIndex = Lists.IndexOf(target);
            if (targetIndex < 0)
            {
                Lists.Insert(oldIndex, source);
                return;
            }

            var insertIndex = after ? targetIndex + 1 : targetIndex;
            Lists.Insert(Math.Max(0, Math.Min(Lists.Count, insertIndex)), source);
            RebuildVisibleLists();
            ScheduleSave();
            ShowSnackbar("清单顺序已更新", false);
        }

        private void RebuildVisibleLists()
        {
            _visibleLists.Clear();
            foreach (var list in Lists.Where(x => !x.IsArchived)
                         .OrderByDescending(x => x.IsPinned)
                         .ThenBy(x => Lists.IndexOf(x)))
            {
                _visibleLists.Add(list);
            }

            _archivedLists.Clear();
            foreach (var list in Lists.Where(x => x.IsArchived))
            {
                _archivedLists.Add(list);
            }

            var view = new ListCollectionView(_visibleLists);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TaskList.FolderName)));
            view.SortDescriptions.Add(new SortDescription(nameof(TaskList.FolderName), ListSortDirection.Ascending));
            view.SortDescriptions.Add(new SortDescription(nameof(TaskList.IsPinned), ListSortDirection.Descending));
            _visibleListsView = view;
            OnPropertyChanged(nameof(VisibleListsView));
            OnPropertyChanged(nameof(HasListFolders));
        }

        public void CreateListFolder(TaskList source, TaskList target, string folderName)
        {
            if (source == null || target == null || ReferenceEquals(source, target) ||
                string.IsNullOrWhiteSpace(folderName))
            {
                return;
            }

            source.FolderName = folderName.Trim();
            target.FolderName = folderName.Trim();
            RebuildVisibleLists();
            ScheduleSave();
            RefreshView();
        }

        public void SetListFolder(TaskList list, string folderName)
        {
            if (list == null)
            {
                return;
            }

            list.FolderName = (folderName ?? string.Empty).Trim();
            RebuildVisibleLists();
            ScheduleSave();
            RefreshView();
        }

        public void RemoveListFolder(string folderName)
        {
            if (string.IsNullOrWhiteSpace(folderName))
            {
                return;
            }

            foreach (var list in Lists.Where(x =>
                         string.Equals(x.FolderName, folderName, StringComparison.OrdinalIgnoreCase)))
            {
                list.FolderName = string.Empty;
            }

            RebuildVisibleLists();
            ScheduleSave();
            RefreshView();
        }

        public void RenameListFolder(string oldName, string newName)
        {
            if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName))
            {
                return;
            }

            foreach (var list in Lists.Where(x =>
                         string.Equals(x.FolderName, oldName, StringComparison.OrdinalIgnoreCase)))
            {
                list.FolderName = newName.Trim();
            }

            RebuildVisibleLists();
            ScheduleSave();
            RefreshView();
        }

        public void RemoveListFromFolder(TaskList list)
        {
            if (list == null)
            {
                return;
            }

            list.FolderName = string.Empty;
            RebuildVisibleLists();
            ScheduleSave();
            RefreshView();
        }

        public void SaveWindowSize(double width, double height)
        {
            if (width >= 1180 && height >= 720)
            {
                Settings.WindowWidth = width;
                Settings.WindowHeight = height;
            }
        }

        public void SaveNow()
        {
            if (_isLoading)
            {
                return;
            }

            try
            {
                var data = BuildData();
                _repository.Save(data);
                HasSaveError = false;
                SaveErrorText = string.Empty;
            }
            catch (Exception ex)
            {
                HasSaveError = true;
                SaveErrorText = "保存失败：" + ex.Message + "。请重试或打开数据目录备份。";
                Log(ex, "保存任务数据失败");
            }
        }

        public Task AttachDroppedFilesAsync(TaskItem task, string[] files)
        {
            return AttachFilesCoreAsync(task, files, AttachmentMode.Copied);
        }

        public async Task PickAndAttachToTaskAsync(TaskItem task, AttachmentMode mode)
        {
            if (task == null)
            {
                return;
            }

            var files = _dialogs.PickFiles();
            if (files == null || files.Length == 0)
            {
                return;
            }

            await AttachFilesCoreAsync(task, files, mode);
        }

        public void OpenFolderFor(TaskItem task)
        {
            if (task == null)
            {
                return;
            }

            try
            {
                _attachments.OpenTaskFolder(task.Id);
            }
            catch (Exception ex)
            {
                HandleError(ex);
            }
        }

        public void ShowMessage(string title, string message)
        {
            _dialogs.ShowMessage(title, message);
        }

        public void ShowToast(string message)
        {
            ShowSnackbar(message, false);
        }

        public void Dispose()
        {
            ThemeManager.ThemeChanged -= ThemeManagerOnThemeChanged;
            _saveTimer?.Stop();
            _refreshTimer?.Stop();
            _searchTimer?.Stop();
            _snackbarTimer?.Stop();
            _clockTimer?.Stop();
            _linkedFileTimer?.Stop();
            _reminderTimer?.Stop();
            FlowEngine?.Dispose();
        }

        private void ThemeManagerOnThemeChanged(object sender, EventArgs e)
        {
            var app = Application.Current;
            if (app?.Dispatcher != null && !app.Dispatcher.CheckAccess())
            {
                app.Dispatcher.BeginInvoke(new Action(RefreshThemeSensitiveVisuals));
                return;
            }

            RefreshThemeSensitiveVisuals();
        }

        private void RefreshThemeSensitiveVisuals()
        {
            foreach (var task in Tasks)
            {
                task.NotifyTimeSensitiveChanged();
            }

            if (SelectedTask != null)
            {
                foreach (var attachment in SelectedTask.Attachments)
                {
                    attachment.NotifyThemeSensitiveChanged();
                }
            }
        }

        private void InitializeOptions()
        {
            _statusOptions.Add(new StatusOption { Value = StatusFilter.Open, Label = "待办" });
            _statusOptions.Add(new StatusOption { Value = StatusFilter.All, Label = "全部" });
            _statusOptions.Add(new StatusOption { Value = StatusFilter.Completed, Label = "已完成" });

            _sortOptions.Add(new SortOption { Value = SortMode.Manual, Label = "手动排序" });
            _sortOptions.Add(new SortOption { Value = SortMode.DueDate, Label = "按截止时间" });
            _sortOptions.Add(new SortOption { Value = SortMode.Priority, Label = "按优先级" });
            _sortOptions.Add(new SortOption { Value = SortMode.Created, Label = "按创建时间" });

            _themeOptions.Add(new ThemeOption { Value = ThemeMode.Auto, Label = "跟随系统" });
            _themeOptions.Add(new ThemeOption { Value = ThemeMode.Light, Label = "浅色" });
            _themeOptions.Add(new ThemeOption { Value = ThemeMode.Dark, Label = "深色" });

            _priorityOptions.Add(new PriorityOption { Value = TaskPriority.High, Label = "高" });
            _priorityOptions.Add(new PriorityOption { Value = TaskPriority.Normal, Label = "中" });
            _priorityOptions.Add(new PriorityOption { Value = TaskPriority.Low, Label = "低" });
            _priorityOptions.Add(new PriorityOption { Value = TaskPriority.None, Label = "无" });

            _templateDueOptions.Add(new DueOffsetOption { Value = null, Label = "不设置日期" });
            _templateDueOptions.Add(new DueOffsetOption { Value = 0, Label = "今天" });
            _templateDueOptions.Add(new DueOffsetOption { Value = 1, Label = "明天" });
            _templateDueOptions.Add(new DueOffsetOption { Value = 2, Label = "后天" });
            _templateDueOptions.Add(new DueOffsetOption { Value = 7, Label = "7 天后" });

            _templateDueEndOptions.Add(new DueOffsetOption { Value = null, Label = "不设置结束日期" });
            _templateDueEndOptions.Add(new DueOffsetOption { Value = 0, Label = "同一天" });
            _templateDueEndOptions.Add(new DueOffsetOption { Value = 1, Label = "1 天后" });
            _templateDueEndOptions.Add(new DueOffsetOption { Value = 2, Label = "2 天后" });
            _templateDueEndOptions.Add(new DueOffsetOption { Value = 7, Label = "7 天后" });
        }

        private void InitializeSmartNavigation()
        {
            _smartNavItems.Add(new SmartNavItem { Kind = TaskViewKind.All, Label = "所有", Glyph = "\uE8FD" });
            _smartNavItems.Add(new SmartNavItem { Kind = TaskViewKind.Today, Label = "今天", Glyph = "\uE787" });
            _smartNavItems.Add(new SmartNavItem { Kind = TaskViewKind.Tomorrow, Label = "明天", Glyph = "\uE823" });
            _smartNavItems.Add(new SmartNavItem { Kind = TaskViewKind.Upcoming, Label = "最近7天", Glyph = "\uE8BF" });
            _smartNavItems.Add(new SmartNavItem { Kind = TaskViewKind.Inbox, Label = "收集箱", Glyph = "\uE7B8" });
            _smartNavItems.Add(new SmartNavItem { Kind = TaskViewKind.Summary, Label = "摘要", Glyph = "\uE9D2" });
            foreach (var item in _smartNavItems)
            {
                item.Command = NavigateSmartCommand;
            }
        }

        private void InitializeTagAndFilterNavigation()
        {
            RebuildFilterNavigation();
        }

        private void RebuildFilterNavigation()
        {
            _filterNavItems.Clear();

            foreach (var definition in _taskFilters)
            {
                _filterNavItems.Add(new FilterNavItem
                {
                    Key = "custom:" + definition.Id.ToString("N"),
                    Kind = TaskFilterKind.WithAttachments,
                    CustomFilterId = definition.Id,
                    Label = definition.Name,
                    Glyph = "\uE71C",
                    Tags = definition.Tags.ToList(),
                    MatchAll = definition.MatchAll,
                    SearchText = definition.SearchText,
                    Conditions = definition.Conditions.ToList(),
                    Command = NavigateFilterCommand
                });
            }

            if (Settings.FilterOrder.Count > 0)
            {
                var ordered = _filterNavItems
                    .OrderBy(x => IndexOfOrder(Settings.FilterOrder, x.Key))
                    .ToList();
                _filterNavItems.Clear();
                foreach (var item in ordered)
                {
                    _filterNavItems.Add(item);
                }
            }
        }

        private static int IndexOfOrder(IEnumerable<string> order, string key)
        {
            var index = 0;
            foreach (var item in order)
            {
                if (string.Equals(item, key, StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }

                index++;
            }

            return int.MaxValue;
        }

        public void MoveTagBefore(string source, string target, bool after = false)
        {
            MoveOrderBefore(
                Settings.TagOrder,
                _tagNavItems.Select(x => x.Name).ToList(),
                source,
                target,
                after);
        }

        public void MoveTagToEnd(string source)
        {
            MoveOrderToEnd(
                Settings.TagOrder,
                _tagNavItems.Select(x => x.Name).ToList(),
                source);
        }

        public void MoveFilterBefore(string source, string target, bool after = false)
        {
            MoveOrderBefore(
                Settings.FilterOrder,
                _filterNavItems.Select(x => x.Key).ToList(),
                source,
                target,
                after);
            RebuildFilterNavigation();
            UpdateCounts(DateTime.Now);
            RefreshView();
        }

        public void MoveFilterToEnd(string source)
        {
            MoveOrderToEnd(
                Settings.FilterOrder,
                _filterNavItems.Select(x => x.Key).ToList(),
                source);
            RebuildFilterNavigation();
            UpdateCounts(DateTime.Now);
            RefreshView();
        }

        private void MoveOrderBefore(
            ObservableCollection<string> order,
            IList<string> current,
            string source,
            string target,
            bool after)
        {
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target) ||
                string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var list = current.ToList();
            if (!list.Contains(source) || !list.Contains(target))
            {
                return;
            }

            list.Remove(source);
            var index = list.IndexOf(target);
            if (index < 0)
            {
                list.Add(source);
            }
            else
            {
                list.Insert(after ? index + 1 : index, source);
            }

            ReplaceOrder(order, list);
        }

        private void MoveOrderToEnd(
            ObservableCollection<string> order,
            IList<string> current,
            string source)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return;
            }

            var list = current.ToList();
            if (!list.Contains(source))
            {
                return;
            }

            list.Remove(source);
            list.Add(source);
            ReplaceOrder(order, list);
        }

        private void ReplaceOrder(ObservableCollection<string> order, IList<string> list)
        {
            order.Clear();
            foreach (var item in list)
            {
                order.Add(item);
            }

            ScheduleSave();
            RefreshView();
        }

        private void InitializeCommands()
        {
            AddTaskCommand = new RelayCommand(_ => AddTask(), _ => !string.IsNullOrWhiteSpace(QuickAddText));
            RailAddTaskCommand = new RelayCommand(_ => StartNewTaskPage());
            OpenSearchCommand = new RelayCommand(_ => OpenSearchPage());
            MoveRailItemUpCommand = new RelayCommand(p => MoveRailItem(p as RailItemViewModel, -1));
            MoveRailItemDownCommand = new RelayCommand(p => MoveRailItem(p as RailItemViewModel, 1));
            ChooseRailIconCommand = new RelayCommand(p => ChooseRailIcon(p as RailItemViewModel));
            ResetRailIconCommand = new RelayCommand(p => ResetRailIcon(p as RailItemViewModel));
            ChooseReminderSoundCommand = new RelayCommand(p => ChooseReminderSound(p));
            ChooseReminderBackgroundCommand = new RelayCommand(p => ChooseReminderBackground(p));
            ClearReminderProfileCommand = new RelayCommand(p => ClearReminderProfile(p));
            AddReminderProfileCommand = new RelayCommand(_ => AddReminderProfile());
            DeleteReminderProfileCommand = new RelayCommand(DeleteReminderProfile);
            OpenTaskCommand = new RelayCommand(p => OpenTask(p as TaskItem));
            OpenNoteCommand = new RelayCommand(p => OpenNote(p as NoteItem));
            CloseDetailCommand = new RelayCommand(_ => CloseDetail());
            ToggleTaskCommand = new RelayCommand(p => ToggleTask(p as TaskItem));
            DeleteTaskCommand = new RelayCommand(p => DeleteTask(p as TaskItem));
            ClearCompletedCommand = new RelayCommand(_ => ClearCompleted(), _ => Tasks.Any(x => !x.IsDeleted && x.IsCompleted));
            UndoCommand = new RelayCommand(_ => Undo(), _ => CanUndo && _undoSnapshot != null);
            ClearSearchCommand = new RelayCommand(_ => ClearSearch());
            CloseSearchCommand = new RelayCommand(_ => CloseSearchPage());
            NavigateSmartCommand = new RelayCommand(p => NavigateSmart(p as SmartNavItem));
            NavigateListCommand = new RelayCommand(p => NavigateList(p as TaskList));
            NavigateKindCommand = new RelayCommand(p =>
            {
                if (p is TaskViewKind kind)
                {
                    NavigateTo(kind, null);
                }
            });
            NavigateTagCommand = new RelayCommand(p => NavigateTag(p as TagNavItem));
            NavigateFilterCommand = new RelayCommand(p => NavigateFilter(p as FilterNavItem));
            ToggleSectionCommand = new RelayCommand(p => ToggleSection(p as TaskSection));
            PostponeSectionCommand = new RelayCommand(p => PostponeSection(p as TaskSection), p => p is TaskSection);
            ViewAllCompletedCommand = new RelayCommand(_ => ViewAllCompleted());
            TogglePinCommand = new RelayCommand(p => TogglePin((p as TaskItem) ?? SelectedTask));
            ToggleHighPriorityCommand = new RelayCommand(p => ToggleHighPriority((p as TaskItem) ?? SelectedTask));
            DuplicateTaskCommand = new AsyncRelayCommand(
                p => DuplicateTaskAsync((p as TaskItem) ?? SelectedTask),
                p => ((p as TaskItem) ?? SelectedTask) != null,
                HandleError);
            RestoreTaskCommand = new RelayCommand(p => RestoreTask(p as TaskItem));
            PermanentlyDeleteTaskCommand = new RelayCommand(p => PermanentlyDeleteTask(p as TaskItem));
            EmptyTrashCommand = new RelayCommand(_ => EmptyTrash());
            SetDueTodayCommand = new RelayCommand(_ => SetDueToday());
            ClearReminderCommand = new RelayCommand(_ => ClearSelectedReminder());
            SetReminderSameAsDueCommand = new RelayCommand(_ => SetReminderSameAsDue(), _ => SelectedTask?.DueDate != null);
            AddNoteTemplateCommand = new RelayCommand(_ => AddNoteTemplate());
            DeleteNoteTemplateCommand = new RelayCommand(p => DeleteNoteTemplate(p as NoteTemplate));
            AddTaskTemplateCommand = new RelayCommand(_ => AddTaskTemplate());
            DeleteTaskTemplateCommand = new RelayCommand(p => DeleteTaskTemplate(p as TaskTemplate));
            SetDueTomorrowCommand = new RelayCommand(_ => SetDueTomorrow());
            ClearDueCommand = new RelayCommand(_ => ClearDue());
            ChooseBackgroundCommand = new RelayCommand(_ => ChooseBackground());
            ResetBackgroundCommand = new RelayCommand(_ => ResetBackground());
            ChooseAvatarCommand = new RelayCommand(_ => ChooseAvatar());
            ResetAvatarCommand = new RelayCommand(_ => ResetAvatar());
            AddQuickTimeRangeCommand = new RelayCommand(_ => AddQuickTimeRange());
            DeleteQuickTimeRangeCommand = new RelayCommand(p => DeleteQuickTimeRange(p as string));
            AddTagPresetCommand = new RelayCommand(_ => AddTagPreset());
            DeleteTagPresetCommand = new RelayCommand(p => DeleteTagPreset(p as TagPreset));
            ResetUiModulesCommand = new RelayCommand(_ => ResetUiModules());
            ToggleTagCommand = new RelayCommand(p => ToggleTag(p as TagChoiceItem));
            RestoreListCommand = new RelayCommand(p => RestoreList(p as TaskList));
            CalendarPreviousMonthCommand = new RelayCommand(_ => ChangeCalendarMonth(-1));
            CalendarNextMonthCommand = new RelayCommand(_ => ChangeCalendarMonth(1));
            CalendarTodayCommand = new RelayCommand(_ => CalendarToday());
            SelectCalendarDayCommand = new RelayCommand(p => SelectCalendarDay(p as CalendarDayItem));
            AddSubtaskCommand = new RelayCommand(_ => AddSubtask(), _ => SelectedTask != null && !string.IsNullOrWhiteSpace(NewSubtaskTitle));
            DeleteSubtaskCommand = new RelayCommand(p => DeleteSubtask(p as Subtask));
            MoveTaskUpCommand = new RelayCommand(_ => MoveTask(SelectedTask, -1), _ => SelectedTask != null && Settings.Sort == SortMode.Manual);
            MoveTaskDownCommand = new RelayCommand(_ => MoveTask(SelectedTask, 1), _ => SelectedTask != null && Settings.Sort == SortMode.Manual);

            AddCopiedFilesCommand = new AsyncRelayCommand(_ => PickAndAttachAsync(AttachmentMode.Copied), _ => CanAttachFiles, HandleError);
            AddLinkedFilesCommand = new AsyncRelayCommand(_ => PickAndAttachAsync(AttachmentMode.Linked), _ => CanAttachFiles, HandleError);
            OpenAttachmentCommand = new RelayCommand(p => OpenAttachment(p as Attachment));
            RevealAttachmentCommand = new RelayCommand(p => RevealAttachment(p as Attachment));
            RemoveAttachmentCommand = new RelayCommand(p => RemoveAttachment(p as Attachment));
            RelocateAttachmentCommand = new AsyncRelayCommand(p => RelocateAttachmentAsync(p as Attachment), _ => SelectedTask != null, HandleError);
            OpenTaskFolderCommand = new RelayCommand(_ => OpenTaskFolder(), _ => SelectedTask != null);
            RefreshFilesCommand = new RelayCommand(_ => RefreshFiles(), _ => SelectedTask != null);
            ExportBackupCommand = new AsyncRelayCommand(_ => ExportBackupAsync(), _ => !IsFileBusy, HandleError);
            ImportBackupCommand = new AsyncRelayCommand(_ => ImportBackupAsync(), _ => !IsFileBusy, HandleError);
            CleanupFilesCommand = new AsyncRelayCommand(_ => CleanupFilesAsync(), _ => !IsFileBusy, HandleError);
            ClearAllTasksCommand = new RelayCommand(_ => ClearAllTasks(), _ => Tasks.Count > 0);
            RestoreSampleCommand = new RelayCommand(_ => RestoreSampleData());
            OpenDataFolderCommand = new RelayCommand(_ => OpenDataFolder());
            SaveNowCommand = new RelayCommand(_ => SaveNow());
            RetrySaveCommand = new RelayCommand(_ => SaveNow());
            CloseSnackbarCommand = new RelayCommand(_ => HideSnackbar());
        }

        private bool CanAttachFiles => SelectedTask != null && !IsFileBusy;

        private void AddTask()
        {
            var draft = GetQuickAddDraft();
            if (string.IsNullOrWhiteSpace(draft.Title))
            {
                ShowSnackbar("先写点什么，再添加吧", false);
                return;
            }

            ApplyTemplateToDraft(draft);
            var task = new TaskItem
            {
                Title = draft.Title.Trim(),
                ListId = draft.ListId,
                DueDate = draft.DueDate,
                DueTime = draft.DueTime,
                Priority = draft.Priority,
                ReminderProfileId = Settings.ReminderProfiles?.FirstOrDefault()?.Id,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            foreach (var tag in draft.Tags)
            {
                task.Tags.Add(tag);
            }

            ApplyTemplateContent(task);
            Tasks.Insert(0, task);
            QuickAddText = string.Empty;
            UpdateQuickAddPreview();
            ShowSnackbar("已添加「" + ShortTitle(task.Title) + "」", false);
            ScheduleSave();
            RefreshView();
        }

        private TaskTemplate ActiveTaskTemplate =>
            SelectedTaskTemplate ?? Settings.TaskTemplates?.FirstOrDefault() ?? Settings.TaskTemplate;

        public int AddAiGeneratedTasks(IEnumerable<AiTaskDraft> drafts, Guid? listId)
        {
            var items = drafts?.Where(x => x != null && !string.IsNullOrWhiteSpace(x.Title)).ToList();
            if (items == null || items.Count == 0)
            {
                return 0;
            }

            var created = new List<TaskItem>();
            var reminderId = Settings.ReminderProfiles?.FirstOrDefault()?.Id;
            foreach (var draft in items)
            {
                var task = new TaskItem
                {
                    Title = draft.Title.Trim(),
                    ListId = listId,
                    DueDate = draft.DueDate,
                    DueTime = DueDateFormatter.NormalizeTime(draft.DueTime),
                    Priority = draft.Priority,
                    Notes = draft.Notes ?? string.Empty,
                    TaskType = ItemType.Task,
                    ReminderProfileId = reminderId,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                foreach (var tag in draft.Tags
                             .Where(x => !string.IsNullOrWhiteSpace(x))
                             .Select(x => x.Trim())
                             .Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    task.Tags.Add(tag);
                }

                foreach (var subtask in draft.Subtasks
                             .Where(x => !string.IsNullOrWhiteSpace(x))
                             .Select(x => x.Trim()))
                {
                    task.Subtasks.Add(new Subtask { Title = subtask });
                }

                created.Add(task);
            }

            // Insert in reverse so the first AI item stays at the top.
            for (var i = created.Count - 1; i >= 0; i--)
            {
                Tasks.Insert(0, created[i]);
            }

            if (listId.HasValue && Lists.Any(x => x.Id == listId.Value))
            {
                NavigateTo(TaskViewKind.List, listId);
            }
            else
            {
                NavigateTo(TaskViewKind.Inbox, null);
            }

            SelectedTask = created[0];
            ShowSnackbar("AI 已生成 " + created.Count + " 个任务", false);
            ScheduleSave();
            return created.Count;
        }

        private void ApplyTemplateToDraft(QuickAddDraft draft)
        {
            var template = ActiveTaskTemplate;
            if (draft == null || template == null || !template.Enabled)
            {
                return;
            }

            if (!draft.ListId.HasValue && template.ListId.HasValue &&
                Lists.Any(x => x.Id == template.ListId.Value && !x.IsArchived))
            {
                draft.ListId = template.ListId;
            }

            if (draft.Priority == TaskPriority.None)
            {
                draft.Priority = template.Priority;
            }

            if (!draft.DueDate.HasValue && template.DueOffsetDays.HasValue)
            {
                draft.DueDate = DateTime.Today.AddDays(template.DueOffsetDays.Value);
            }

            if (string.IsNullOrWhiteSpace(draft.DueTime) &&
                !string.IsNullOrWhiteSpace(template.DueTime))
            {
                draft.DueTime = DueDateFormatter.NormalizeTime(template.DueTime);
            }

            var templateTask = new TaskItem { TagsText = template.TagsText };
            foreach (var tag in templateTask.Tags)
            {
                if (!draft.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                {
                    draft.Tags.Add(tag);
                }
            }
        }

        private void ApplyTemplateContent(TaskItem task)
        {
            var template = ActiveTaskTemplate;
            if (task == null || template == null || !template.Enabled)
            {
                return;
            }

            task.TaskType = ItemType.Task;

            if (!string.IsNullOrWhiteSpace(template.NotesHtml))
            {
                task.NotesHtml = template.NotesHtml;
            }

            if (!string.IsNullOrWhiteSpace(template.Notes))
            {
                task.Notes = template.Notes;
            }

            if (task.DueDate.HasValue && template.DueEndOffsetDays.HasValue)
            {
                task.DueEndDate = task.DueDate.Value.Date.AddDays(template.DueEndOffsetDays.Value);
                task.DueEndTime = DueDateFormatter.NormalizeTime(template.DueEndTime);
            }

            if (task.DueDate.HasValue && template.DueAllDay)
            {
                task.DueAllDay = true;
            }

            if (!string.IsNullOrWhiteSpace(template.SubtasksText))
            {
                foreach (var line in template.SubtasksText.Split(new[] { '\r', '\n' },
                             StringSplitOptions.RemoveEmptyEntries))
                {
                    var title = line.Trim().TrimStart('-', '*', ' ');
                    if (title.Length > 0)
                    {
                        task.Subtasks.Add(new Subtask { Title = title });
                    }
                }
            }
        }

        private QuickAddDraft GetQuickAddDraft()
        {
            DateTime? defaultDue = null;
            if (_viewKind == TaskViewKind.Today)
            {
                defaultDue = DateTime.Today;
            }
            else if (_viewKind == TaskViewKind.Tomorrow || _viewKind == TaskViewKind.Upcoming)
            {
                defaultDue = DateTime.Today.AddDays(1);
            }

            Guid? defaultList = _viewKind == TaskViewKind.List ? _currentListId : null;
            return QuickAddParser.Parse(QuickAddText, Lists, DateTime.Now, defaultDue, defaultList);
        }

        private void UpdateQuickAddPreview()
        {
            _quickAddChips.Clear();
            var draft = GetQuickAddDraft();
            if (!string.IsNullOrWhiteSpace(draft.Title))
            {
                if (draft.DueDate.HasValue)
                {
                    var temp = new TaskItem { DueDate = draft.DueDate, DueTime = draft.DueTime };
                    _quickAddChips.Add(new PreviewChip { Text = Core.Services.DueDateFormatter.Format(temp, DateTime.Now), Kind = "date" });
                }
                else if (!string.IsNullOrWhiteSpace(draft.DueTime))
                {
                    _quickAddChips.Add(new PreviewChip { Text = draft.DueTime, Kind = "date" });
                }

                if (draft.Priority != TaskPriority.None)
                {
                    var priorityText = draft.Priority == TaskPriority.High
                        ? "高优先级"
                        : draft.Priority == TaskPriority.Normal
                            ? "中优先级"
                            : "低优先级";
                    _quickAddChips.Add(new PreviewChip
                    {
                        Text = priorityText,
                        Kind = "priority"
                    });
                }

                foreach (var tag in draft.Tags)
                {
                    _quickAddChips.Add(new PreviewChip { Text = "#" + tag, Kind = "tag" });
                }

                if (draft.ListId.HasValue)
                {
                    var listName = draft.ListName;
                    if (string.IsNullOrWhiteSpace(listName))
                    {
                        listName = Lists.FirstOrDefault(x => x.Id == draft.ListId)?.Name;
                    }

                    if (!string.IsNullOrWhiteSpace(listName))
                    {
                        _quickAddChips.Add(new PreviewChip { Text = "@" + listName, Kind = "list" });
                    }
                }
            }

            OnPropertyChanged(nameof(HasQuickAddPreview));
        }

        public bool HasQuickAddPreview => _quickAddChips.Count > 0;

        private void NavigateAndRefresh()
        {
            UpdateActiveNavigation();
            RefreshView();
        }

        private void RefreshView()
        {
            if (_isLoading)
            {
                return;
            }

            RefreshTaskListColors();
            RefreshVisibleNotes();
            _searchNoteResults.Clear();
            HasSearchNoteResults = false;
            _searchFileResults.Clear();
            HasSearchFileResults = false;
            OnPropertyChanged(nameof(SearchFileSummary));
            _refreshTimer.Stop();
            var now = DateTime.Now;
            var result = new TaskQueryResult();

            if (_viewKind == TaskViewKind.Summary)
            {
                IsSearchActive = false;
                _openTasks.Clear();
                _completedTasks.Clear();
                ClearSections();
                UpdateCounts(now);
                RefreshSummary(now);
                UpdateViewMeta(now, result);
                SelectedTask = null;
                UpdateActiveNavigation();
                OnPropertyChanged(nameof(HasTrashTasks));
                CommandManager.InvalidateRequerySuggested();
                return;
            }

            if (IsSearchView && string.IsNullOrWhiteSpace(_searchText) && !HasActiveSearchFilters)
            {
                IsSearchActive = false;
                _openTasks.Clear();
                _completedTasks.Clear();
                ClearSections();
                _searchResults.Clear();
                HasVisibleTasks = false;
                HasSearchResults = false;
                SearchResultText = string.Empty;
                SearchPageCountText = "输入关键词开始搜索";
                SearchEmptyTitle = "输入关键词开始搜索";
                SearchEmptyHint = "也可以使用下方的筛选条件";
                SelectedTask = null;
                UpdateCounts(now);
                UpdateViewMeta(now, new TaskQueryResult());
                CurrentViewTitle = "搜索";
                CurrentViewSubtitle = "搜索任务、笔记和收纳盒文件";
                ShowQuickAdd = false;
                IsStatusEnabled = false;
                UpdateActiveNavigation();
                OnPropertyChanged(nameof(HasSearchResults));
                CommandManager.InvalidateRequerySuggested();
                return;
            }

            if (_viewKind == TaskViewKind.Calendar)
            {
                IsSearchActive = false;
                _openTasks.Clear();
                _completedTasks.Clear();
                ClearSections();
                HasVisibleTasks = false;
                SearchResultText = string.Empty;
                UpdateCounts(now);
                RefreshCalendar(now);
                UpdateViewMeta(now, new TaskQueryResult());
                UpdateActiveNavigation();
                OnPropertyChanged(nameof(HasTrashTasks));
                CommandManager.InvalidateRequerySuggested();
                return;
            }

            if (_viewKind == TaskViewKind.Quadrant)
            {
                IsSearchActive = false;
                _openTasks.Clear();
                _completedTasks.Clear();
                ClearSections();
                HasVisibleTasks = false;
                SearchResultText = string.Empty;
                UpdateCounts(now);
                RefreshQuadrants(now);
                UpdateViewMeta(now, new TaskQueryResult());
                UpdateActiveNavigation();
                OnPropertyChanged(nameof(HasTrashTasks));
                CommandManager.InvalidateRequerySuggested();
                return;
            }

            if (_viewKind == TaskViewKind.Trash)
            {
                IsSearchActive = false;
                var trashResult = TaskQuery.FilterAndSort(Tasks, new TaskQueryOptions
                {
                    View = TaskViewKind.Trash,
                    Status = StatusFilter.All,
                    Sort = Settings.Sort
                }, now);
                _trashTasks.Clear();
                foreach (var task in trashResult.Open
                             .Concat(trashResult.Completed)
                             .OrderByDescending(x => x.DeletedAt)
                             .ThenBy(x => x.Title, StringComparer.CurrentCulture))
                {
                    _trashTasks.Add(task);
                }

                _openTasks.Clear();
                _completedTasks.Clear();
                ClearSections();
                HasVisibleTasks = false;
                SearchResultText = string.Empty;
                UpdateCounts(now);
                UpdateViewMeta(now, trashResult);
                SelectedTask = null;
                UpdateActiveNavigation();
                OnPropertyChanged(nameof(HasTrashTasks));
                CommandManager.InvalidateRequerySuggested();
                return;
            }

            var queryStatus = _viewKind == TaskViewKind.Completed ? StatusFilter.All : _status;
            var options = new TaskQueryOptions
            {
                View = _viewKind,
                ListId = _currentListId,
                Status = queryStatus,
                Search = _searchText,
                Sort = Settings.Sort,
                Tag = _currentTag,
                Filter = _currentFilter,
                FilterTags = _currentFilterTags,
                FilterMatchAll = _currentFilterMatchAll,
                FilterSearch = _currentFilterSearch,
                FilterConditions = _currentFilterConditions
            };
            result = TaskQuery.FilterAndSort(Tasks, options, now);

            _openTasks.Clear();
            foreach (var task in result.Open)
            {
                _openTasks.Add(task);
            }

            _completedTasks.Clear();
            foreach (var task in result.Completed)
            {
                _completedTasks.Add(task);
            }

            var previousSelected = SelectedTask;
            var previousVisible = _sections.SelectMany(x => x.Tasks).ToList();
            var previousIndex = previousSelected == null ? -1 : previousVisible.IndexOf(previousSelected);
            BuildSections(result, now);
            IsSearchActive = result.HasSearch;
            HasVisibleTasks = _sections.Any(x => x.Tasks.Count > 0);
            SearchResultText = result.Total + " 个结果";
            UpdateCounts(now);
            UpdateViewMeta(now, result);
            if (ShowSearchPage)
            {
                BuildSearchResults(result);
                // The search page has no editor. Do not select a result here:
                // doing so would instantiate/load the shared task editor (and
                // its WebView2 notes) behind the full-width result list, which
                // made dropdown filtering feel frozen.
                if (SelectedTask != null)
                {
                    SelectedTask = null;
                }
            }
            else
            {
                AutoSelectFirstVisibleTask(previousSelected, previousVisible, previousIndex);
                _searchResults.Clear();
                SearchPageCountText = string.Empty;
                HasSearchResults = false;
                ClearSearchFilters();
            }

            UpdateActiveNavigation();
            OnPropertyChanged(nameof(HasOpenTasks));
            OnPropertyChanged(nameof(HasCompletedTasks));
            OnPropertyChanged(nameof(ShowOpenSection));
            OnPropertyChanged(nameof(ShowCompletedSection));
            OnPropertyChanged(nameof(HasTrashTasks));
            CommandManager.InvalidateRequerySuggested();
        }

        private void ClearSections()
        {
            _sections.Clear();
            HasSections = false;
        }

        private void BuildSections(TaskQueryResult result, DateTime now)
        {
            var expandedStates = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var section in _sections)
            {
                expandedStates[SectionKey(section)] = section.IsExpanded;
            }

            _sections.Clear();
            var today = now.Date;
            var search = result.HasSearch;
            var completedOnlyView = _viewKind == TaskViewKind.Completed && !search;
            var effectiveStatus = search ? StatusFilter.All : _status;

            if (!completedOnlyView && effectiveStatus != StatusFilter.Completed)
            {
                var open = result.Open;
                if (_viewKind == TaskViewKind.Tomorrow)
                {
                    AddSection("明天", TaskSectionKind.Upcoming, open, open.Count, false, false, expandedStates);
                }
                else if (_viewKind == TaskViewKind.Upcoming)
                {
                    AddSection("明天", TaskSectionKind.Today,
                        open.Where(x => x.DueDate.HasValue && x.DueDate.Value.Date == today.AddDays(1)),
                        0, false, false, expandedStates);
                    AddSection("接下来", TaskSectionKind.Upcoming,
                        open.Where(x => x.DueDate.HasValue && x.DueDate.Value.Date > today.AddDays(1)),
                        0, false, false, expandedStates);
                }
                else
                {
                    AddSection("已过期", TaskSectionKind.Overdue,
                        open.Where(x => x.DueDate.HasValue && x.DueDate.Value.Date < today),
                        0, true, false, expandedStates);
                    AddSection("今天", TaskSectionKind.Today,
                        open.Where(x => x.DueDate.HasValue && x.DueDate.Value.Date == today),
                        0, false, false, expandedStates);
                    AddSection("接下来", TaskSectionKind.Upcoming,
                        open.Where(x => x.DueDate.HasValue && x.DueDate.Value.Date > today),
                        0, false, false, expandedStates);
                    AddSection("无日期", TaskSectionKind.NoDate,
                        open.Where(x => !x.DueDate.HasValue),
                        0, false, false, expandedStates);
                }
            }

            if ((effectiveStatus != StatusFilter.Open || completedOnlyView) &&
                (Settings.ShowCompletedGroup || completedOnlyView))
            {
                var completed = completedOnlyView ? result.Completed.ToList() : result.Completed.Take(5).ToList();
                if (result.Completed.Count > 0)
                {
                    AddSection(
                        "已完成",
                        TaskSectionKind.Completed,
                        completed,
                        result.Completed.Count,
                        false,
                        !completedOnlyView && result.Completed.Count > 5,
                        expandedStates);
                }
            }

            HasSections = _sections.Count > 0;
        }

        private static string SectionKey(TaskSection section)
        {
            return section.Kind + "|" + section.Title;
        }

        private void AddSection(
            string title,
            TaskSectionKind kind,
            IEnumerable<TaskItem> tasks,
            int totalCount,
            bool showPostpone,
            bool showViewAll,
            IDictionary<string, bool> expandedStates)
        {
            var list = (tasks ?? Enumerable.Empty<TaskItem>()).ToList();
            var section = new TaskSection
            {
                Title = title,
                Kind = kind,
                TotalCount = totalCount > 0 ? totalCount : list.Count,
                ShowPostpone = showPostpone,
                ShowViewAll = showViewAll
            };
            foreach (var task in list)
            {
                section.Tasks.Add(task);
            }

            if (section.Tasks.Count == 0)
            {
                return;
            }

            if (expandedStates.TryGetValue(SectionKey(section), out var expanded))
            {
                section.IsExpanded = expanded;
            }

            _sections.Add(section);
        }

        private void RefreshVisibleNotes()
        {
            IEnumerable<NoteItem> notes;
            if (ShowSearchPage || IsTrashView || IsCompletedView || IsCalendarView || IsQuadrantView || IsSummaryView)
            {
                notes = Enumerable.Empty<NoteItem>();
            }
            else
            {
                notes = Notes.Where(x => x != null);
                if (_viewKind == TaskViewKind.Inbox)
                {
                    notes = notes.Where(x => (x.ListId ?? Guid.Empty) == Guid.Empty);
                }
                else if (_viewKind == TaskViewKind.List && _currentListId.HasValue)
                {
                    notes = notes.Where(x => x.ListId == _currentListId);
                }
                else if (_viewKind == TaskViewKind.Tag && !string.IsNullOrWhiteSpace(_currentTag))
                {
                    notes = notes.Where(x => x.Tags.Any(t =>
                        string.Equals(t, _currentTag, StringComparison.OrdinalIgnoreCase)));
                }
                else if (_viewKind == TaskViewKind.Filter && _currentFilterTags.Count > 0)
                {
                    notes = notes.Where(x => x.Tags.Any(t =>
                        _currentFilterTags.Any(f => string.Equals(f, t, StringComparison.OrdinalIgnoreCase))));
                }

                var query = (_searchText ?? string.Empty).Trim();
                if (query.Length > 0)
                {
                    notes = notes.Where(x =>
                        x.DisplayTitle.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                        (x.ContentText ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                        x.Tags.Any(t => t.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0));
                }
            }

            var list = notes.OrderByDescending(x => x.IsPinned).ThenByDescending(x => x.UpdatedAt).ToList();
            _visibleNotes.Clear();
            foreach (var note in list)
            {
                var noteList = ListChoices.FirstOrDefault(x => x.Id == (note.ListId ?? Guid.Empty))
                               ?? ListChoices.FirstOrDefault();
                note.ListLabel = noteList?.Name ?? "收集箱";
                note.ListColor = noteList?.Color ?? "#8A94A6";
                _visibleNotes.Add(note);
            }

            HasVisibleNotes = _visibleNotes.Count > 0;
            OnPropertyChanged(nameof(VisibleNoteCountText));
            if (SelectedNote != null && !_visibleNotes.Contains(SelectedNote))
            {
                SelectedNote = null;
            }
        }

        private void AutoSelectFirstVisibleTask(
            TaskItem previousSelected = null,
            IList<TaskItem> previousVisible = null,
            int previousIndex = -1)
        {
            if (SelectedNote != null)
            {
                return;
            }

            var visible = _sections.SelectMany(x => x.Tasks).ToList();
            if (visible.Count == 0)
            {
                SelectedTask = null;
                return;
            }

            if (SelectedTask != null && visible.Contains(SelectedTask) && !SelectedTask.IsDeleted)
            {
                return;
            }

            if (previousSelected != null && previousIndex >= 0)
            {
                var next = previousIndex < visible.Count
                    ? visible[previousIndex]
                    : visible[visible.Count - 1];
                if (next != null && !next.IsDeleted)
                {
                    SelectedTask = next;
                    return;
                }
            }

            var candidate = _sections
                                .Where(x => x.Kind != TaskSectionKind.Completed)
                                .SelectMany(x => x.Tasks)
                                .FirstOrDefault()
                            ?? visible[0];
            SelectedTask = candidate;
        }

        private void ChangeCalendarMonth(int delta)
        {
            _calendarMonth = new DateTime(_calendarMonth.Year, _calendarMonth.Month, 1).AddMonths(delta);
            if (_calendarSelectedDate.Year != _calendarMonth.Year ||
                _calendarSelectedDate.Month != _calendarMonth.Month)
            {
                _calendarSelectedDate = _calendarMonth;
            }

            RefreshView();
        }

        private void CalendarToday()
        {
            _calendarSelectedDate = DateTime.Today;
            _calendarMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            RefreshView();
        }

        private void SelectCalendarDay(CalendarDayItem day)
        {
            if (day == null)
            {
                return;
            }

            _calendarSelectedDate = day.Date.Date;
            _calendarMonth = new DateTime(_calendarSelectedDate.Year, _calendarSelectedDate.Month, 1);
            RefreshView();
        }

        private void RefreshCalendar(DateTime now)
        {
            var today = now.Date;
            _calendarMonth = new DateTime(_calendarMonth.Year, _calendarMonth.Month, 1);
            CalendarMonthLabel = _calendarMonth.ToString("yyyy年M月");
            _calendarDays.Clear();

            var first = _calendarMonth;
            var offset = ((int)first.DayOfWeek - DateTimePreferences.WeekStartDay + 7) % 7;
            var start = first.AddDays(-offset);
            CalendarWeekdayHeaders.Clear();
            foreach (var header in DateTimePreferences.WeekdayHeaders())
            {
                CalendarWeekdayHeaders.Add(header);
            }

            CalendarWeekNumbers.Clear();
            for (var week = 0; week < 6; week++)
            {
                CalendarWeekNumbers.Add(DateTimePreferences.GetWeekNumber(start.AddDays(week * 7)).ToString("00"));
            }

            for (var i = 0; i < 42; i++)
            {
                var date = start.AddDays(i);
                var count = Tasks.Count(x => !x.IsDeleted && x.DueDate.HasValue &&
                                             x.DueDate.Value.Date == date.Date);
                var holiday = DateTimePreferences.ShowHolidayAdjustments
                    ? HolidayHelper.GetMarker(date)
                    : string.Empty;
                var lunar = DateTimePreferences.ShowLunarCalendar
                    ? LunarDateHelper.GetLabel(date)
                    : string.Empty;
                _calendarDays.Add(new CalendarDayItem
                {
                    Date = date,
                    DayNumber = date.Day.ToString(),
                    LunarLabel = lunar,
                    HolidayLabel = holiday,
                    AutomationName = date.ToString("yyyy年M月d日") +
                                     (string.IsNullOrEmpty(lunar) ? string.Empty : "，" + lunar) +
                                     (string.IsNullOrEmpty(holiday) ? string.Empty : "，" + holiday) +
                                     "，" + count + " 项任务",
                    TaskCount = count,
                    IsCurrentMonth = date.Month == _calendarMonth.Month && date.Year == _calendarMonth.Year,
                    IsToday = date == today,
                    IsSelected = date == _calendarSelectedDate.Date
                });
            }

            _calendarTasks.Clear();
            foreach (var task in Tasks
                         .Where(x => !x.IsDeleted && x.DueDate.HasValue &&
                                     x.DueDate.Value.Date == _calendarSelectedDate.Date)
                         .OrderBy(x => x.IsCompleted)
                         .ThenByDescending(x => x.IsPinned)
                         .ThenBy(x => x.DueTime, StringComparer.Ordinal)
                         .ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase))
            {
                _calendarTasks.Add(task);
            }

            CalendarSelectedTitle = _calendarSelectedDate.ToString("M月d日") + " · " +
                                    _calendarTasks.Count + " 项任务";
            if (SelectedTask == null || !_calendarTasks.Contains(SelectedTask))
            {
                SelectedTask = _calendarTasks.FirstOrDefault();
            }

            OnPropertyChanged(nameof(CalendarDays));
            OnPropertyChanged(nameof(CalendarTasks));
        }

        private void RefreshQuadrants(DateTime now)
        {
            var today = now.Date;
            var groups = new[]
            {
                new QuadrantGroup { Title = "重要且紧急", Subtitle = "高优先级 · 今天/明天/已过期，也可手动指定" },
                new QuadrantGroup { Title = "重要不紧急", Subtitle = "高优先级 · 以后，也可手动指定" },
                new QuadrantGroup { Title = "紧急不重要", Subtitle = "普通优先级 · 今天/明天/已过期，也可手动指定" },
                new QuadrantGroup { Title = "不重要不紧急", Subtitle = "普通优先级 · 以后或无日期，也可手动指定" }
            };

            foreach (var task in Tasks.Where(x => !x.IsDeleted && !x.IsCompleted)
                         .OrderByDescending(x => x.IsPinned)
                         .ThenBy(x => x.DueDate ?? DateTime.MaxValue)
                         .ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase))
            {
                var important = task.Priority == TaskPriority.High;
                var urgent = task.DueDate.HasValue &&
                             task.DueDate.Value.Date <= today.AddDays(1);
                var index = task.Quadrant == TaskQuadrant.Automatic
                    ? (important ? (urgent ? 0 : 1) : (urgent ? 2 : 3))
                    : (int)task.Quadrant - 1;
                groups[index].Tasks.Add(task);
            }

            _quadrantGroups.Clear();
            foreach (var group in groups)
            {
                _quadrantGroups.Add(group);
            }

            var visible = groups.SelectMany(x => x.Tasks).ToList();
            if (SelectedTask == null || !visible.Contains(SelectedTask))
            {
                SelectedTask = visible.FirstOrDefault();
            }

            OnPropertyChanged(nameof(QuadrantGroups));
        }

        private void InitializeSearchFilters()
        {
            _syncingSearchFilters = true;
            _searchDateOptions.Clear();
            _searchDateOptions.Add(new SearchFilterOption { Value = "all", Label = "所有日期" });
            _searchDateOptions.Add(new SearchFilterOption { Value = "today", Label = "今天" });
            _searchDateOptions.Add(new SearchFilterOption { Value = "tomorrow", Label = "明天" });
            _searchDateOptions.Add(new SearchFilterOption { Value = "week", Label = "最近7天" });
            _searchDateOptions.Add(new SearchFilterOption { Value = "overdue", Label = "已过期" });

            _searchStatusOptions.Clear();
            _searchStatusOptions.Add(new SearchFilterOption { Value = "all", Label = "所有状态" });
            _searchStatusOptions.Add(new SearchFilterOption { Value = "open", Label = "未完成" });
            _searchStatusOptions.Add(new SearchFilterOption { Value = "completed", Label = "已完成" });

            RebuildSearchListOptions();
            RebuildSearchTagOptions();
            _selectedSearchDate = "all";
            _selectedSearchList = "all";
            _selectedSearchTag = "all";
            _selectedSearchStatus = "all";
            OnPropertyChanged(nameof(SelectedSearchDate));
            OnPropertyChanged(nameof(SelectedSearchList));
            OnPropertyChanged(nameof(SelectedSearchTag));
            OnPropertyChanged(nameof(SelectedSearchStatus));
            OnPropertyChanged(nameof(SelectedSearchType));
            OnPropertyChanged(nameof(SearchListLabel));
            OnPropertyChanged(nameof(SearchTagLabel));
            OnPropertyChanged(nameof(SearchTypeLabel));
            OnPropertyChanged(nameof(SearchStatusLabel));
            _syncingSearchFilters = false;
        }

        private void RebuildSearchListOptions()
        {
            var current = _selectedSearchList;
            _searchListOptions.Clear();
            _searchListOptions.Add(new SearchFilterOption { Value = "all", Label = "所有清单" });
            foreach (var choice in _listChoices)
            {
                _searchListOptions.Add(new SearchFilterOption
                {
                    Value = choice.Id == Guid.Empty ? "inbox" : choice.Id.ToString("D"),
                    Label = choice.Name
                });
            }

            if (_searchListOptions.All(x => x.Value != current))
            {
                _selectedSearchList = "all";
            }
        }

        private void RebuildSearchTagOptions()
        {
            var current = _selectedSearchTag;
            _searchTagOptions.Clear();
            _searchTagOptions.Add(new SearchFilterOption { Value = "all", Label = "所有标签" });
            var tags = Tasks.Where(x => !x.IsDeleted)
                .SelectMany(x => x.Tags)
                .Concat(Notes.SelectMany(x => x.Tags))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase);
            foreach (var tag in tags)
            {
                _searchTagOptions.Add(new SearchFilterOption { Value = tag, Label = tag });
            }

            if (_searchTagOptions.All(x => x.Value != current))
            {
                _selectedSearchTag = "all";
            }
        }

        public void SetSearchDateRange(DateTime? start, DateTime? end, bool allDay)
        {
            _searchDateStart = start?.Date;
            _searchDateEnd = (end ?? start)?.Date;
            _searchDateAllDay = allDay;
            if (!_searchDateStart.HasValue)
            {
                SearchDateLabel = "所有日期";
            }
            else if (!_searchDateEnd.HasValue || _searchDateEnd.Value.Date == _searchDateStart.Value.Date)
            {
                SearchDateLabel = _searchDateStart.Value.ToString("yyyy年M月d日") +
                                  (allDay ? " · 全天" : string.Empty);
            }
            else
            {
                SearchDateLabel = _searchDateStart.Value.ToString("M月d日") + "–" +
                                  _searchDateEnd.Value.ToString("M月d日") +
                                  (allDay ? " · 全天" : string.Empty);
            }

            RefreshView();
        }

        public void ClearSearchDate()
        {
            _searchDateStart = null;
            _searchDateEnd = null;
            _searchDateAllDay = false;
            SearchDateLabel = "所有日期";
            RefreshView();
        }

        private void BuildSearchResults(TaskQueryResult result)
        {
            var today = DateTime.Today;
            var fileTypeActive = !string.Equals(_selectedSearchFileType, "all", StringComparison.Ordinal);
            var filesOnly = fileTypeActive && string.IsNullOrWhiteSpace(_searchText);
            var showTasks = !filesOnly &&
                            _selectedSearchType != ItemType.Note &&
                            !string.Equals(_selectedSearchType, "files", StringComparison.Ordinal);
            var showNotes = !filesOnly &&
                            _selectedSearchType != ItemType.Task &&
                            !string.Equals(_selectedSearchType, "files", StringComparison.Ordinal);
            var showFiles = string.Equals(_selectedSearchType, "all", StringComparison.Ordinal) ||
                            string.Equals(_selectedSearchType, "files", StringComparison.Ordinal);

            IEnumerable<TaskItem> items = showTasks
                ? result.Open.Concat(result.Completed)
                : Enumerable.Empty<TaskItem>();
            if (_searchDateStart.HasValue)
            {
                var start = _searchDateStart.Value.Date;
                var end = (_searchDateEnd ?? _searchDateStart).Value.Date;
                items = items.Where(x => x.DueDate.HasValue &&
                                         x.DueDate.Value.Date >= start &&
                                         x.DueDate.Value.Date <= end);
            }

            switch (_selectedSearchDate)
            {
                case "today":
                    items = items.Where(x => x.DueDate.HasValue && x.DueDate.Value.Date == today);
                    break;
                case "tomorrow":
                    items = items.Where(x => x.DueDate.HasValue &&
                                             x.DueDate.Value.Date == today.AddDays(1));
                    break;
                case "week":
                    items = items.Where(x => x.DueDate.HasValue &&
                                             x.DueDate.Value.Date >= today &&
                                             x.DueDate.Value.Date <= today.AddDays(7));
                    break;
                case "overdue":
                    items = items.Where(x => x.DueDate.HasValue &&
                                             x.DueDate.Value.Date < today && !x.IsCompleted);
                    break;
            }

            if (_selectedSearchList != "all")
            {
                if (_selectedSearchList == "inbox")
                {
                    items = items.Where(x => !x.ListId.HasValue);
                }
                else if (Guid.TryParse(_selectedSearchList, out var taskListId))
                {
                    items = items.Where(x => x.ListId == taskListId);
                }
            }

            if (_selectedSearchTag != "all")
            {
                items = items.Where(x => x.Tags.Any(tag =>
                    string.Equals(tag, _selectedSearchTag, StringComparison.OrdinalIgnoreCase)));
            }

            if (_selectedSearchStatus == "open")
            {
                items = items.Where(x => !x.IsCompleted);
            }
            else if (_selectedSearchStatus == "completed")
            {
                items = items.Where(x => x.IsCompleted);
            }

            _searchResults.Clear();
            foreach (var task in items)
            {
                _searchResults.Add(task);
            }

            // Notes have no completion state or due date, so they are only shown
            // when the date/status filters do not exclude them. Title, body and
            // tags are matched here because the task query only covers tasks.
            IEnumerable<NoteItem> notes = Enumerable.Empty<NoteItem>();
            var notesAllowed = showNotes &&
                               !_searchDateStart.HasValue &&
                               string.Equals(_selectedSearchDate, "all", StringComparison.OrdinalIgnoreCase) &&
                               string.Equals(_selectedSearchStatus, "all", StringComparison.OrdinalIgnoreCase);
            if (notesAllowed)
            {
                notes = Notes.Where(x => x != null);
                if (_selectedSearchList != "all")
                {
                    if (_selectedSearchList == "inbox")
                    {
                        notes = notes.Where(x => (x.ListId ?? Guid.Empty) == Guid.Empty);
                    }
                    else if (Guid.TryParse(_selectedSearchList, out var noteListId))
                    {
                        notes = notes.Where(x => x.ListId == noteListId);
                    }
                }

                if (_selectedSearchTag != "all")
                {
                    notes = notes.Where(x => x.Tags.Any(tag =>
                        string.Equals(tag, _selectedSearchTag, StringComparison.OrdinalIgnoreCase)));
                }

                var query = (_searchText ?? string.Empty).Trim();
                if (query.Length > 0)
                {
                    notes = notes.Where(x =>
                        (x.DisplayTitle ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                        (x.ContentText ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                        x.Tags.Any(tag => tag.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0));
                }
            }

            _searchNoteResults.Clear();
            foreach (var note in notes.OrderByDescending(x => x.IsPinned).ThenByDescending(x => x.UpdatedAt))
            {
                var noteList = ListChoices.FirstOrDefault(x => x.Id == (note.ListId ?? Guid.Empty))
                               ?? ListChoices.FirstOrDefault();
                note.ListLabel = noteList?.Name ?? "收集箱";
                note.ListColor = noteList?.Color ?? "#8A94A6";
                _searchNoteResults.Add(note);
            }

            _searchFileResults.Clear();
            var fileQuery = (_searchText ?? string.Empty).Trim();
            if (showFiles && (fileQuery.Length > 0 || fileTypeActive))
            {
                foreach (var box in FileBoxes.Where(x => x != null).OrderBy(x => x.Name))
                {
                    foreach (var item in box.Items.Where(x => x != null))
                    {
                        if (fileTypeActive &&
                            !string.Equals(item.CategoryKey, _selectedSearchFileType,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (fileQuery.Length > 0 && !MatchesFileSearch(box, item, fileQuery)) continue;
                        _searchFileResults.Add(new FileBoxSearchResult
                        {
                            Box = box,
                            Item = item
                        });
                    }
                }
            }

            var total = _searchResults.Count + _searchNoteResults.Count + _searchFileResults.Count;
            OnPropertyChanged(nameof(HasSearchTaskResults));
            OnPropertyChanged(nameof(SearchFileSummary));
            HasSearchNoteResults = _searchNoteResults.Count > 0;
            HasSearchFileResults = _searchFileResults.Count > 0;
            SearchResultText = total + " 个结果";
            SearchPageCountText = total + " 个结果";
            HasSearchResults = total > 0;
            if (!HasSearchResults)
            {
                SearchEmptyTitle = string.IsNullOrWhiteSpace(_searchText)
                    ? (fileTypeActive
                        ? "这个类型下还没有文件"
                        : "没有匹配的任务、笔记或收纳盒文件")
                    : "没有找到你想要的";
                SearchEmptyHint = string.IsNullOrWhiteSpace(_searchText)
                    ? (fileTypeActive
                        ? "换个文件类型，或输入文件名搜索"
                        : "调整一下筛选条件试试")
                    : "试试换个关键词或文件类型";
            }
        }

        private static bool MatchesFileSearch(FileBox box, FileBoxItem item, string query)
        {
            return (item.DisplayName ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.OriginalName ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.Extension ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.TypeLabel ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.CategoryLabel ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.CategoryKey ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.ModeLabel ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (box.Name ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.LinkedPath ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.RelativePath ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private bool HasActiveSearchFilters =>
            _searchDateStart.HasValue ||
            _selectedSearchList != "all" ||
            _selectedSearchTag != "all" ||
            _selectedSearchStatus != "all" ||
            _selectedSearchType != "all" ||
            _selectedSearchFileType != "all";

        private void ClearSearchFilters()
        {
            _syncingSearchFilters = true;
            _selectedSearchDate = "all";
            _selectedSearchList = "all";
            _selectedSearchTag = "all";
            _selectedSearchStatus = "all";
            _selectedSearchType = "all";
            _selectedSearchFileType = "all";
            _searchDateStart = null;
            _searchDateEnd = null;
            _searchDateAllDay = false;
            SearchDateLabel = "所有日期";
            OnPropertyChanged(nameof(SelectedSearchDate));
            OnPropertyChanged(nameof(SelectedSearchList));
            OnPropertyChanged(nameof(SelectedSearchTag));
            OnPropertyChanged(nameof(SelectedSearchStatus));
            OnPropertyChanged(nameof(SelectedSearchType));
            OnPropertyChanged(nameof(SelectedSearchFileType));
            OnPropertyChanged(nameof(SearchListLabel));
            OnPropertyChanged(nameof(SearchTagLabel));
            OnPropertyChanged(nameof(SearchTypeLabel));
            OnPropertyChanged(nameof(SearchFileTypeLabel));
            OnPropertyChanged(nameof(SearchFileTypeButtonLabel));
            OnPropertyChanged(nameof(SearchStatusLabel));
            OnPropertyChanged(nameof(ShowSearchFileTypeFilter));
            OnPropertyChanged(nameof(SearchFileSummary));
            _syncingSearchFilters = false;
        }

        private void RefreshSummary(DateTime now)
        {
            var today = now.Date;
            var live = Tasks.Where(x => !x.IsDeleted).ToList();
            var open = live.Where(x => !x.IsCompleted).ToList();
            var completed = live.Where(x => x.IsCompleted).ToList();
            var weekStart = today.AddDays(-6);

            SummaryOpen = open.Count;
            SummaryToday = open.Count(x => x.DueDate.HasValue && x.DueDate.Value.Date == today);
            SummaryOverdue = open.Count(x => x.DueDate.HasValue && x.DueDate.Value.Date < today);
            SummaryCompleted = completed.Count;
            SummaryWeekCompleted = completed.Count(x =>
                x.CompletedAt.HasValue && x.CompletedAt.Value.Date >= weekStart && x.CompletedAt.Value.Date <= today);
            SummaryTrash = Tasks.Count(x => x.IsDeleted);
            SummaryAttachmentCount = live.Sum(x => x.Attachments.Count);
            SummaryAttachmentBytes = live.SelectMany(x => x.Attachments).Sum(x => x.SizeBytes);
            var total = open.Count + completed.Count;
            SummaryCompletionPercent = total == 0 ? 0 : (int)Math.Round(completed.Count * 100d / total);
            SummaryWeekRange = weekStart.ToString("M月d日") + " - " + today.ToString("M月d日");

            _weeklyCompletions.Clear();
            for (var i = 6; i >= 0; i--)
            {
                var day = today.AddDays(-i);
                var count = completed.Count(x => x.CompletedAt.HasValue && x.CompletedAt.Value.Date == day);
                _weeklyCompletions.Add(new DailyCompletion
                {
                    Date = day,
                    DayLabel = day == today ? "今天" : day.ToString("M/d"),
                    Count = count,
                    IsToday = day == today
                });
            }

            var max = _weeklyCompletions.Count == 0 ? 0 : _weeklyCompletions.Max(x => x.Count);
            foreach (var item in _weeklyCompletions)
            {
                item.BarHeight = max <= 0 || item.Count == 0 ? 3 : 8 + 54d * item.Count / max;
            }

            SelectedTask = null;
            OnPropertyChanged(nameof(SummaryAttachmentSizeLabel));
        }

        private void UpdateCounts(DateTime now)
        {
            var counts = TaskQuery.GetCounts(Tasks, Lists, now);
            foreach (var item in _smartNavItems)
            {
                switch (item.Kind)
                {
                    case TaskViewKind.All:
                        item.Count = counts.All;
                        break;
                    case TaskViewKind.Today:
                        item.Count = counts.Today;
                        break;
                    case TaskViewKind.Tomorrow:
                        item.Count = counts.Tomorrow;
                        break;
                    case TaskViewKind.Upcoming:
                        item.Count = counts.Upcoming;
                        break;
                    case TaskViewKind.Inbox:
                        item.Count = counts.Inbox;
                        break;
                    case TaskViewKind.Summary:
                        item.Count = 0;
                        break;
                }
            }

            CompletedCount = counts.Completed;
            TrashCount = counts.Trash;

            foreach (var list in Lists)
            {
                counts.Lists.TryGetValue(list.Id, out var count);
                list.OpenCount = count;
            }

            foreach (var filter in _filterNavItems)
            {
                if (filter.IsCustom)
                {
                    filter.Count = Tasks.Count(task =>
                        !task.IsDeleted && !task.IsCompleted &&
                        (filter.Conditions.Count > 0
                            ? TaskQuery.MatchesFilterConditions(task, filter.Conditions, filter.MatchAll)
                            : (filter.Tags.Count == 0 ||
                               TaskQuery.MatchesFilterTags(task, filter.Tags, filter.MatchAll))) &&
                        (string.IsNullOrWhiteSpace(filter.SearchText) ||
                         TaskQuery.MatchesSearch(task, filter.SearchText)));
                    filter.IsActive = !IsSearchActive && _viewKind == TaskViewKind.Filter &&
                                      _currentCustomFilterId == filter.CustomFilterId;
                }
                else
                {
                    counts.Filters.TryGetValue(filter.Kind, out var count);
                    filter.Count = count;
                    filter.IsActive = !IsSearchActive && _viewKind == TaskViewKind.Filter &&
                                      !_currentCustomFilterId.HasValue && _currentFilter == filter.Kind;
                }
            }

            RebuildTagNavigation(counts);

            var progress = TaskQuery.GetTodayProgress(Tasks, now);
            TodayPercent = progress.Percent;
            TodayProgressLabel = progress.Done + " / " + progress.Total;
            TodayAllDone = progress.Total > 0 && progress.Done >= progress.Total;
            TodayEncouragement = progress.Total == 0
                ? "今天还没有任务，从一件小事开始。"
                : TodayAllDone
                    ? "今天的事情都吃掉啦，休息一下。"
                    : "慢慢来，一件一件吃掉。";
        }

        private void RebuildTagNavigation(TaskCounts counts)
        {
            var tagCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var task in Tasks.Where(x => !x.IsDeleted))
            {
                foreach (var tag in task.Tags.Where(x => !string.IsNullOrWhiteSpace(x)))
                {
                    if (!tagCounts.ContainsKey(tag))
                    {
                        tagCounts[tag] = 0;
                    }
                }
            }

            foreach (var note in Notes.Where(x => x != null))
            {
                foreach (var tag in note.Tags.Where(x => !string.IsNullOrWhiteSpace(x)))
                {
                    if (!tagCounts.ContainsKey(tag))
                    {
                        tagCounts[tag] = 0;
                    }

                    tagCounts[tag]++;
                }
            }

            // Common tags are a persistent user setting. Keep them in the
            // sidebar even when no current task uses them.
            foreach (var preset in _tagPresets)
            {
                if (!string.IsNullOrWhiteSpace(preset.Name) && !tagCounts.ContainsKey(preset.Name))
                {
                    tagCounts[preset.Name] = 0;
                }
            }

            foreach (var pair in counts.Tags)
            {
                tagCounts[pair.Key] = pair.Value;
            }

            if (_viewKind == TaskViewKind.Tag &&
                !string.IsNullOrWhiteSpace(_currentTag) &&
                !tagCounts.ContainsKey(_currentTag))
            {
                tagCounts[_currentTag] = 0;
            }

            var sorted = tagCounts
                .OrderBy(x => IndexOfOrder(Settings.TagOrder, x.Key))
                .ThenByDescending(x => x.Value)
                .ThenBy(x => x.Key, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            _tagNavItems.Clear();
            foreach (var pair in sorted)
            {
                _tagNavItems.Add(new TagNavItem
                {
                    Name = pair.Key,
                    Count = pair.Value,
                    IsActive = !IsSearchActive && _viewKind == TaskViewKind.Tag &&
                               string.Equals(_currentTag, pair.Key, StringComparison.OrdinalIgnoreCase),
                    Command = NavigateTagCommand
                });
            }
        }

        private void UpdateViewMeta(DateTime now, TaskQueryResult result)
        {
            var currentList = _viewKind == TaskViewKind.List
                ? Lists.FirstOrDefault(x => x.Id == _currentListId)
                : null;
            if (_viewKind == TaskViewKind.List && currentList == null)
            {
                _viewKind = TaskViewKind.Inbox;
                _currentListId = null;
            }

            if (result.HasSearch)
            {
                CurrentViewTitle = "搜索结果";
            }
            else
            {
                switch (_viewKind)
                {
                    case TaskViewKind.All:
                        CurrentViewTitle = "所有";
                        break;
                    case TaskViewKind.Today:
                        CurrentViewTitle = "今天";
                        break;
                    case TaskViewKind.Tomorrow:
                        CurrentViewTitle = "明天";
                        break;
                    case TaskViewKind.Upcoming:
                        CurrentViewTitle = "最近7天";
                        break;
                    case TaskViewKind.Inbox:
                        CurrentViewTitle = "收集箱";
                        break;
                    case TaskViewKind.Summary:
                        CurrentViewTitle = "摘要";
                        break;
                    case TaskViewKind.Calendar:
                        CurrentViewTitle = "任务日历";
                        break;
                    case TaskViewKind.Quadrant:
                        CurrentViewTitle = "四象限";
                        break;
                    case TaskViewKind.Completed:
                        CurrentViewTitle = "已完成";
                        break;
                    case TaskViewKind.Trash:
                        CurrentViewTitle = "垃圾桶";
                        break;
                    case TaskViewKind.Tag:
                        CurrentViewTitle = "#" + _currentTag;
                        break;
                    case TaskViewKind.Filter:
                        CurrentViewTitle = string.IsNullOrWhiteSpace(_currentFilterLabel) ? "过滤器" : _currentFilterLabel;
                        break;
                    default:
                        CurrentViewTitle = currentList?.Name ?? "清单";
                        break;
                }
            }

            var visibleCount = _sections.Sum(x => x.TotalCount);
            CurrentViewSubtitle = result.HasSearch
                ? result.Total + " 个结果"
                : IsSummaryView
                    ? "任务概览"
                    : IsTrashView
                        ? "删除的任务会保留在这里"
                        : IsCalendarView
                            ? CalendarMonthLabel
                            : IsQuadrantView
                                ? "按重要和紧急分组"
                                : _viewKind == TaskViewKind.Completed
                                    ? "共 " + visibleCount + " 个任务"
                                    : visibleCount + " 项";

            if (ShowSearchPage)
            {
                CurrentViewTitle = "搜索";
                CurrentViewSubtitle = "搜索任务、笔记和收纳盒文件";
            }

            ShowTodayCard = false;
            ShowQuickAdd = Settings.ShowQuickAddModule &&
                           !result.HasSearch && !IsSummaryView && !IsTrashView &&
                           !IsCompletedView && !IsCalendarView && !IsQuadrantView &&
                           !ShowSearchPage;
            IsStatusEnabled = !result.HasSearch && !IsSummaryView && !IsTrashView &&
                              !IsCompletedView && !IsCalendarView && !IsQuadrantView &&
                              !ShowSearchPage;
            CanReorder = Settings.Sort == SortMode.Manual;
            QuickAddPlaceholder = "添加任务";
            OpenSectionTitle = "待办";
            CompletedSectionTitle = "已完成";

            if (result.HasSearch)
            {
                EmptyTitle = "没有找到相关任务";
                EmptyDescription = "换个关键词试试，或者清空搜索回到原来的视图。";
            }
            else if (_viewKind == TaskViewKind.Completed)
            {
                EmptyTitle = "还没有完成的任务";
                EmptyDescription = "勾掉一件小事，也会很有成就感。";
            }
            else if (_viewKind == TaskViewKind.Today)
            {
                EmptyTitle = "今天还没有安排";
                EmptyDescription = "从一件小事开始，噗噗帮你记着。";
            }
            else if (_viewKind == TaskViewKind.Tomorrow)
            {
                EmptyTitle = "明天还很清静";
                EmptyDescription = "提前安排一件小事，明天会轻松一点。";
            }
            else if (_viewKind == TaskViewKind.Upcoming)
            {
                EmptyTitle = "接下来很清静";
                EmptyDescription = "最近 7 天没有到期任务，可以先享受空白。";
            }
            else if (_viewKind == TaskViewKind.Trash)
            {
                EmptyTitle = "垃圾桶是空的";
                EmptyDescription = "删除的任务会暂时保留在这里。";
            }
            else if (_viewKind == TaskViewKind.Summary)
            {
                EmptyTitle = "摘要";
                EmptyDescription = string.Empty;
            }
            else
            {
                EmptyTitle = "这里还空着";
                EmptyDescription = "在下方添加第一个任务，或者按 N 快速添加。";
            }

            NotifyViewFlags();
        }

        private void UpdateActiveNavigation()
        {
            foreach (var item in _smartNavItems)
            {
                item.IsActive = !IsSearchActive && _viewKind == item.Kind;
            }

            foreach (var list in Lists)
            {
                list.IsActive = !IsSearchActive && _viewKind == TaskViewKind.List && _currentListId == list.Id;
            }

            foreach (var tag in _tagNavItems)
            {
                tag.IsActive = !IsSearchActive && _viewKind == TaskViewKind.Tag &&
                               string.Equals(_currentTag, tag.Name, StringComparison.OrdinalIgnoreCase);
            }

            foreach (var filter in _filterNavItems)
            {
                filter.IsActive = !IsSearchActive && _viewKind == TaskViewKind.Filter &&
                                  (filter.IsCustom
                                      ? _currentCustomFilterId == filter.CustomFilterId
                                      : !_currentCustomFilterId.HasValue && _currentFilter == filter.Kind);
            }

            UpdateRailItemStates();
            NotifyViewFlags();
        }

        private void NotifyViewFlags()
        {
            OnPropertyChanged(nameof(IsSummaryView));
            OnPropertyChanged(nameof(IsTrashView));
            OnPropertyChanged(nameof(IsCalendarView));
            OnPropertyChanged(nameof(IsQuadrantView));
            OnPropertyChanged(nameof(IsAllView));
            OnPropertyChanged(nameof(IsTodayView));
            OnPropertyChanged(nameof(IsRailAllActive));
            OnPropertyChanged(nameof(IsRailTodayActive));
            OnPropertyChanged(nameof(IsRailSummaryActive));
            OnPropertyChanged(nameof(IsRailCalendarActive));
            OnPropertyChanged(nameof(IsRailQuadrantActive));
            OnPropertyChanged(nameof(IsCompletedView));
            OnPropertyChanged(nameof(IsCompletedActive));
            OnPropertyChanged(nameof(ShowCalendarContent));
            OnPropertyChanged(nameof(ShowQuadrantContent));
            OnPropertyChanged(nameof(IsTrashActive));
            OnPropertyChanged(nameof(CanShowTaskSections));
            OnPropertyChanged(nameof(ShowSummaryContent));
            OnPropertyChanged(nameof(ShowTrashContent));
            OnPropertyChanged(nameof(ShowSearchPage));
            OnPropertyChanged(nameof(IsSearchView));
            OnPropertyChanged(nameof(IsRailSearchActive));
            OnPropertyChanged(nameof(HasSearchResults));
            OnPropertyChanged(nameof(ShowTaskSections));
            OnPropertyChanged(nameof(ShowSearchBox));
            OnPropertyChanged(nameof(CurrentTag));
            OnPropertyChanged(nameof(CurrentFilter));
            OnPropertyChanged(nameof(CurrentFilterLabel));
        }

        private void RebuildListChoices()
        {
            _listChoices.Clear();
            _listChoices.Add(new ListChoice { Id = Guid.Empty, Name = "收集箱", Color = "#8A8178" });
            foreach (var list in Lists)
            {
                _listChoices.Add(new ListChoice { Id = list.Id, Name = list.Name, Color = list.Color });
            }

            RebuildSearchListOptions();
        }

        private void AttachCollectionTracking()
        {
            Tasks.CollectionChanged += TasksOnCollectionChanged;
            Lists.CollectionChanged += ListsOnCollectionChanged;
            Notes.CollectionChanged += NotesOnCollectionChanged;
            foreach (var note in Notes)
            {
                note.PropertyChanged += NoteOnPropertyChanged;
            }
        }

        private void TasksOnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null)
            {
                foreach (TaskItem task in e.NewItems)
                {
                    AttachTask(task);
                }
            }

            if (_isLoading)
            {
                return;
            }

            OnPropertyChanged(nameof(HasVisibleTasks));
            CommandManager.InvalidateRequerySuggested();
            ScheduleSave();
            ScheduleRefresh();
        }

        private void NotesOnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (NoteItem note in e.OldItems)
                {
                    note.PropertyChanged -= NoteOnPropertyChanged;
                }
            }

            if (e.NewItems != null)
            {
                foreach (NoteItem note in e.NewItems)
                {
                    note.PropertyChanged += NoteOnPropertyChanged;
                }
            }

            if (!_isLoading)
            {
                RebuildSearchTagOptions();
                ScheduleSave();
                ScheduleRefresh();
            }
        }

        private void NoteOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!_isLoading)
            {
                ScheduleSave();
                var note = sender as NoteItem;
                if (note != null && e.PropertyName == nameof(NoteItem.ListId))
                {
                    var listName = ListChoices.FirstOrDefault(x => x.Id == (note.ListId ?? Guid.Empty))?.Name
                                   ?? "收集箱";
                    RecordNoteActivity(note, "修改清单", "清单：" + listName);
                }
                else if (note != null && e.PropertyName == nameof(NoteItem.Priority))
                {
                    RecordNoteActivity(note, "修改优先级",
                        string.IsNullOrWhiteSpace(note.PriorityLabel) ? "无" : note.PriorityLabel);
                }
                else if (note != null && e.PropertyName == nameof(NoteItem.IsPinned))
                {
                    RecordNoteActivity(note, note.IsPinned ? "置顶笔记" : "取消置顶");
                }

                if (e.PropertyName == nameof(NoteItem.ListId) ||
                    e.PropertyName == nameof(NoteItem.Tags) ||
                    e.PropertyName == nameof(NoteItem.HasTags) ||
                    e.PropertyName == nameof(NoteItem.IsPinned))
                {
                    if (e.PropertyName == nameof(NoteItem.HasTags))
                    {
                        RebuildSearchTagOptions();
                        RefreshKnownTags();
                    }

                    ScheduleRefresh();
                }
            }
        }

        private void ListsOnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null)
            {
                foreach (TaskList list in e.NewItems)
                {
                    AttachList(list);
                }
            }

            if (_isLoading)
            {
                return;
            }

            RebuildListChoices();
            RebuildVisibleLists();
            UpdateActiveNavigation();
            ScheduleSave();
            RefreshView();
        }

        private void RefreshTaskListColors()
        {
            foreach (var task in Tasks)
            {
                var color = Lists.FirstOrDefault(x => x.Id == task.ListId)?.Color;
                task.ListColor = string.IsNullOrWhiteSpace(color) ? "#8A94A6" : color;
            }
        }

        private void AttachTask(TaskItem task)
        {
            if (task == null) return;
            task.PropertyChanged -= TaskOnPropertyChanged;
            task.PropertyChanged += TaskOnPropertyChanged;
        }

        private void AttachList(TaskList list)
        {
            if (list == null) return;
            list.PropertyChanged -= ListOnPropertyChanged;
            list.PropertyChanged += ListOnPropertyChanged;
        }

        private static bool CompleteLinkedSubtasks(IEnumerable<Subtask> subtasks, Guid taskId)
        {
            var changed = false;
            foreach (var subtask in subtasks)
            {
                if (subtask.LinkedTaskId == taskId && !subtask.IsDone)
                {
                    subtask.IsDone = true;
                    changed = true;
                }

                if (CompleteLinkedSubtasks(subtask.Children, taskId))
                {
                    changed = true;
                }
            }

            return changed;
        }

        private void TaskOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (_isLoading || e.PropertyName == nameof(TaskItem.IsSelected))
            {
                return;
            }

            ScheduleSave();
            var task = sender as TaskItem;
            if (task == null) return;

            if (e.PropertyName == nameof(TaskItem.IsCompleted) && task.IsCompleted)
            {
                foreach (var owner in Tasks)
                {
                    if (CompleteLinkedSubtasks(owner.Subtasks, task.Id))
                    {
                        owner.Touch();
                    }
                }
            }

            var affectsView = e.PropertyName == nameof(TaskItem.IsCompleted) ||
                              e.PropertyName == nameof(TaskItem.DueDate) ||
                              e.PropertyName == nameof(TaskItem.DueTime) ||
                              e.PropertyName == nameof(TaskItem.ListId) ||
                              e.PropertyName == nameof(TaskItem.Priority) ||
                              e.PropertyName == nameof(TaskItem.CreatedAt) ||
                              e.PropertyName == nameof(TaskItem.IsPinned) ||
                              e.PropertyName == nameof(TaskItem.DeletedAt) ||
                              e.PropertyName == "Title";
            if (IsSearchActive)
            {
                affectsView = true;
            }

            if (e.PropertyName == nameof(TaskItem.Title) && !IsSearchActive)
            {
                affectsView = false;
            }

            var tagChanged = e.PropertyName == nameof(TaskItem.HasTags);
            if (tagChanged)
            {
                // A tag edit only changes list membership in the tag view,
                // search results, or a custom filter. Avoid a full list refresh
                // for ordinary tasks (large note tasks used to stall here).
                affectsView = IsSearchActive ||
                              _viewKind == TaskViewKind.Tag ||
                              (_viewKind == TaskViewKind.Filter && _currentCustomFilterId.HasValue);
            }

            if (e.PropertyName == nameof(TaskItem.HasAttachments) &&
                ((_viewKind == TaskViewKind.Filter && _currentFilter == TaskFilterKind.WithAttachments) || IsSearchActive))
            {
                affectsView = true;
            }

            if (e.PropertyName == nameof(TaskItem.HasTags) &&
                _viewKind == TaskViewKind.Filter && _currentCustomFilterId.HasValue)
            {
                affectsView = true;
            }

            if (tagChanged && task == SelectedTask)
            {
                RefreshTagChoices();
            }

            if (e.PropertyName == nameof(TaskItem.HasMissingAttachments))
            {
                affectsView = false;
            }

            if (affectsView)
            {
                ScheduleRefresh();
            }
            else if (tagChanged)
            {
                // Keep sidebar tag counts and the active highlight in sync
                // without rebuilding the whole task list.
                UpdateCounts(DateTime.Now);
                UpdateActiveNavigation();
            }

            if (e.PropertyName == nameof(TaskItem.IsCompleted) ||
                e.PropertyName == nameof(TaskItem.DeletedAt) ||
                e.PropertyName == nameof(TaskItem.IsPinned))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }

        private void ListOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (_isLoading) return;
            if (e.PropertyName == nameof(TaskList.Name) || e.PropertyName == nameof(TaskList.Color) ||
                e.PropertyName == nameof(TaskList.FolderName))
            {
                RebuildListChoices();
                RebuildVisibleLists();
                UpdateActiveNavigation();
                RefreshView();
            }
            else if (e.PropertyName == nameof(TaskList.IsPinned) ||
                     e.PropertyName == nameof(TaskList.IsArchived))
            {
                RebuildVisibleLists();
                UpdateActiveNavigation();
            }

            ScheduleSave();
        }

        private void SettingsOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (_isLoading) return;
            if (e.PropertyName == nameof(AppSettings.Theme))
            {
                if (!_syncingTheme)
                {
                    ThemeManager.Apply(Settings.Theme);
                    _syncingTheme = true;
                    SelectedThemeOption = ThemeOptions.FirstOrDefault(x => x.Value == Settings.Theme) ?? ThemeOptions[0];
                    _syncingTheme = false;
                }
            }
            else if (e.PropertyName == nameof(AppSettings.Sort))
            {
                if (!_syncingSort)
                {
                    _syncingSort = true;
                    SelectedSortOption = SortOptions.FirstOrDefault(x => x.Value == Settings.Sort) ?? SortOptions[0];
                    _syncingSort = false;
                }

                CanReorder = Settings.Sort == SortMode.Manual;
                RefreshView();
            }
            else if (e.PropertyName == nameof(AppSettings.BackgroundImagePath))
            {
                RefreshBackground();
            }
            else if (e.PropertyName == nameof(AppSettings.AvatarImagePath))
            {
                RefreshAvatar();
            }
            else if (e.PropertyName == nameof(AppSettings.UserName))
            {
                OnPropertyChanged(nameof(UserGreeting));
                OnPropertyChanged(nameof(CurrentUserName));
            }
            else if (e.PropertyName == nameof(AppSettings.ShowQuickAddModule) ||
                     e.PropertyName == nameof(AppSettings.ShowCompletedGroup))
            {
                RefreshView();
            }
            else if (e.PropertyName == nameof(AppSettings.Use12HourTime) ||
                     e.PropertyName == nameof(AppSettings.WeekStartDay) ||
                     e.PropertyName == nameof(AppSettings.ShowLunarCalendar) ||
                     e.PropertyName == nameof(AppSettings.ShowWeekNumbers) ||
                     e.PropertyName == nameof(AppSettings.ShowHolidayAdjustments) ||
                     e.PropertyName == nameof(AppSettings.TimeZoneEnabled) ||
                     e.PropertyName == nameof(AppSettings.TimeZoneId))
            {
                DateTimePreferences.Update(Settings);
                RefreshView();
            }

            ScheduleSave();
        }

        private void ScheduleSave()
        {
            if (_isLoading) return;
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void ScheduleRefresh()
        {
            if (_isLoading) return;
            _refreshTimer.Stop();
            _refreshTimer.Start();
        }

        private AppData BuildData()
        {
            return new AppData
            {
                Version = 1,
                Lists = Lists,
                Tasks = Tasks,
                Settings = Settings,
                SeededAt = _seededAt,
                TagPresets = _tagPresets,
                TaskFilters = _taskFilters,
                Notes = _notes,
                FileBoxes = _fileBoxes,
                Flows = _flows,
                MergedHosts = _mergedHosts,
                FocusSessions = _focusSessions
            };
        }

        private void PrepareUndo()
        {
            try
            {
                _undoSnapshot = _repository.Clone(BuildData());
            }
            catch (Exception ex)
            {
                _undoSnapshot = null;
                Log(ex, "创建撤销快照失败");
            }
        }

        private void Undo()
        {
            if (_undoSnapshot == null)
            {
                return;
            }

            var snapshot = _undoSnapshot;
            _undoSnapshot = null;
            CanUndo = false;
            ApplyData(snapshot);
            ShowSnackbar("已撤销", false);
            SaveNow();
        }

        private void ApplyData(AppData data)
        {
            if (data == null) return;
            _isLoading = true;
            try
            {
                if (IsDetailOpen)
                {
                    CloseDetail();
                }

                Lists.Clear();
                foreach (var list in data.Lists ?? new ObservableCollection<TaskList>())
                {
                    Lists.Add(list);
                }

                Tasks.Clear();
                foreach (var task in data.Tasks ?? new ObservableCollection<TaskItem>())
                {
                    Tasks.Add(task);
                }

                Notes.Clear();
                foreach (var note in data.Notes ?? new ObservableCollection<NoteItem>())
                {
                    Notes.Add(note);
                }

                _tagPresets.Clear();
                foreach (var preset in data.TagPresets ?? new ObservableCollection<TagPreset>())
                {
                    if (preset != null && !string.IsNullOrWhiteSpace(preset.Name))
                    {
                        _tagPresets.Add(preset);
                    }
                }

                _taskFilters.Clear();
                foreach (var filter in data.TaskFilters ?? new ObservableCollection<TaskFilterDefinition>())
                {
                    if (filter != null && !string.IsNullOrWhiteSpace(filter.Name))
                    {
                        _taskFilters.Add(filter);
                    }
                }

                _fileBoxes.Clear();
                foreach (var box in data.FileBoxes ?? new ObservableCollection<FileBox>())
                {
                    if (box != null && !_fileBoxes.Any(x => x.Id == box.Id))
                    {
                        _fileBoxes.Add(box);
                    }
                }

                _flows.Clear();
                foreach (var flow in data.Flows ?? new ObservableCollection<FlowDefinition>())
                {
                    if (flow != null && !_flows.Any(x => x.Id == flow.Id))
                    {
                        _flows.Add(flow);
                    }
                }

                _mergedHosts.Clear();
                foreach (var host in data.MergedHosts ?? new ObservableCollection<MergedHost>())
                {
                    if (host != null && !_mergedHosts.Any(x => x.Id == host.Id))
                    {
                        _mergedHosts.Add(host);
                    }
                }

                _focusSessions.Clear();
                foreach (var session in data.FocusSessions ?? new ObservableCollection<FocusSession>())
                {
                    if (session != null && !_focusSessions.Any(x => x.Id == session.Id))
                    {
                        _focusSessions.Add(session);
                    }
                }

                _seededAt = data.SeededAt ?? _seededAt;
                RebuildFilterNavigation();
                RebuildListChoices();
                RebuildVisibleLists();
                if (_viewKind == TaskViewKind.List && Lists.All(x => x.Id != _currentListId))
                {
                    _viewKind = TaskViewKind.Inbox;
                    _currentListId = null;
                }
            }
            finally
            {
                _isLoading = false;
            }

            RefreshView();
            ScheduleSave();
        }

        private void ShowSnackbar(string message, bool allowUndo)
        {
            if (!allowUndo)
            {
                _undoSnapshot = null;
            }

            SnackbarMessage = message ?? string.Empty;
            CanUndo = allowUndo && _undoSnapshot != null;
            IsSnackbarVisible = !string.IsNullOrWhiteSpace(message);
            _snackbarTimer.Stop();
            if (IsSnackbarVisible)
            {
                _snackbarTimer.Start();
            }
        }

        private void HideSnackbar()
        {
            _snackbarTimer.Stop();
            IsSnackbarVisible = false;
            CanUndo = false;
            _undoSnapshot = null;
        }

        private void SnackbarTimerOnTick(object sender, EventArgs e)
        {
            HideSnackbar();
        }

        private void SaveTimerOnTick(object sender, EventArgs e)
        {
            _saveTimer.Stop();
            SaveNow();
        }

        private void RefreshTimerOnTick(object sender, EventArgs e)
        {
            _refreshTimer.Stop();
            RefreshView();
        }

        private void SearchTimerOnTick(object sender, EventArgs e)
        {
            _searchTimer.Stop();
            RefreshView();
        }

        private void ReminderTimerOnTick(object sender, EventArgs e)
        {
            if (_isLoading || Settings == null || !Settings.RemindersEnabled)
            {
                return;
            }

            var now = DateTime.Now;
            var task = Tasks
                .Where(x => !x.IsDeleted && !x.IsCompleted && x.ReminderAt.HasValue &&
                            x.ReminderAt.Value <= now &&
                            (!x.ReminderShownAt.HasValue || x.ReminderShownAt.Value < x.ReminderAt.Value))
                .OrderBy(x => x.ReminderAt)
                .FirstOrDefault();
            if (task == null)
            {
                return;
            }

            task.ReminderShownAt = now;
            task.Touch();
            ScheduleSave();
            var profile = GetReminderProfile(task);
            ReminderDue?.Invoke(this, new TaskReminderEventArgs
            {
                Task = task,
                Profile = profile,
                BackgroundPath = ResolveDataPath(profile?.BackgroundPath),
                SoundPath = ResolveDataPath(profile?.SoundPath)
            });
        }

        public void SnoozeReminder(TaskItem task)
        {
            if (task == null)
            {
                return;
            }

            task.ReminderAt = DateTime.Now.AddMinutes(10);
            task.ReminderShownAt = null;
            task.Touch();
            ScheduleSave();
        }

        private string ResolveDataPath(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return null;
            }

            var full = Path.IsPathRooted(relativePath)
                ? relativePath
                : Path.Combine(DataRoot, relativePath);
            return File.Exists(full) ? full : null;
        }

        private void LinkedFileTimerOnTick(object sender, EventArgs e)
        {
            if (_isLoading || Settings == null || !Settings.MonitorLinkedFiles)
            {
                return;
            }

            var changed = 0;
            var missing = 0;
            foreach (var task in Tasks.Where(x => !x.IsDeleted))
            {
                foreach (var attachment in task.Attachments.Where(x => x.IsLinked))
                {
                    var wasMissing = attachment.IsMissing;
                    var wasChanged = attachment.IsChanged;
                    try
                    {
                        _attachments.UpdateAttachmentStatus(task, attachment);
                    }
                    catch (Exception ex)
                    {
                        Log(ex, "检查链接文件状态失败：" + attachment.LinkedPath);
                        continue;
                    }

                    if (attachment.IsMissing && !wasMissing)
                    {
                        missing++;
                        task.Touch();
                    }

                    if (attachment.IsChanged && !wasChanged)
                    {
                        changed++;
                        task.Touch();
                    }
                }
            }

            if (missing == 0 && changed == 0)
            {
                return;
            }

            ScheduleSave();
            if (missing > 0)
            {
                ShowSnackbar("有 " + missing + " 个链接文件已缺失", false);
            }
            else if (changed > 0)
            {
                ShowSnackbar("检测到 " + changed + " 个链接文件发生变化", false);
            }
        }

        private void ClockTimerOnTick(object sender, EventArgs e)
        {
            if (DateTime.Today == _lastDay)
            {
                return;
            }

            _lastDay = DateTime.Today;
            foreach (var task in Tasks)
            {
                task.NotifyTimeSensitiveChanged();
            }

            RefreshView();
        }

        private DispatcherTimer CreateTimer(TimeSpan interval, EventHandler handler)
        {
            var timer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = interval
            };
            timer.Tick += handler;
            return timer;
        }

        private void OpenAttachment(Attachment attachment)
        {
            if (SelectedTask == null || attachment == null) return;
            try
            {
                _attachments.OpenAttachment(SelectedTask, attachment);
                if (attachment.IsChanged)
                {
                    attachment.IsChanged = false;
                    SelectedTask.Touch();
                    ScheduleSave();
                }
            }
            catch (Exception ex)
            {
                HandleError(ex);
            }
        }

        private void RevealAttachment(Attachment attachment)
        {
            if (SelectedTask == null || attachment == null) return;
            try
            {
                _attachments.RevealAttachment(SelectedTask, attachment);
            }
            catch (Exception ex)
            {
                HandleError(ex);
            }
        }

        private void RemoveAttachment(Attachment attachment)
        {
            if (SelectedTask == null || attachment == null) return;
            PrepareUndo();
            _attachments.RemoveReference(SelectedTask, attachment);
            ScheduleSave();
            RefreshView();
            ShowSnackbar("已从任务移除「" + attachment.OriginalName + "」，文件仍保留", true);
        }

        private async Task RelocateAttachmentAsync(Attachment attachment)
        {
            if (SelectedTask == null || attachment == null) return;
            var path = _dialogs.PickRelocateFile(attachment.OriginalName);
            if (string.IsNullOrWhiteSpace(path)) return;
            await _attachments.RelocateAsync(SelectedTask, attachment, path);
            SelectedTask.Touch();
            ScheduleSave();
            RefreshView();
            ShowSnackbar("附件已重新定位", false);
        }

        private void OpenTaskFolder()
        {
            if (SelectedTask == null) return;
            try
            {
                _attachments.OpenTaskFolder(SelectedTask.Id);
            }
            catch (Exception ex)
            {
                HandleError(ex);
            }
        }

        private void RefreshFiles()
        {
            if (SelectedTask == null) return;
            var before = SelectedTask.Attachments.Count;
            _attachments.RefreshTaskFiles(SelectedTask, true);
            var added = SelectedTask.Attachments.Count - before;
            ScheduleSave();
            RefreshView();
            ShowSnackbar(added > 0 ? "已从任务文件夹收录 " + added + " 个文件" : "文件列表已刷新", false);
        }

        private async Task PickAndAttachAsync(AttachmentMode mode)
        {
            if (SelectedTask == null) return;
            var files = _dialogs.PickFiles();
            if (files == null || files.Length == 0) return;
            await AttachFilesCoreAsync(SelectedTask, files, mode);
        }

        private async Task AttachFilesCoreAsync(TaskItem task, string[] files, AttachmentMode mode)
        {
            if (task == null || files == null || files.Length == 0) return;
            if (IsFileBusy)
            {
                ShowSnackbar("另一个文件操作还在进行，请稍等", false);
                return;
            }

            IsFileBusy = true;
            FileOperationPercent = 0;
            FileOperationText = mode == AttachmentMode.Copied ? "正在复制文件…" : "正在添加链接…";
            try
            {
                var progress = new Progress<FileCopyProgress>(p =>
                {
                    FileOperationPercent = p.Percent;
                    FileOperationText = p.FileCount > 0
                        ? p.FileIndex + " / " + p.FileCount + " · " + p.FileName + " · " + p.Percent + "%"
                        : p.Message;
                });
                var result = await _attachments.AddFilesAsync(task, files, mode, progress);
                _attachments.RefreshTaskFiles(task, false);
                ScheduleSave();
                RefreshView();
                if (result.HasErrors || result.Skipped.Count > 0)
                {
                    var details = string.Join(Environment.NewLine,
                        result.Errors.Concat(result.Skipped).Take(12));
                    _dialogs.ShowMessage("文件添加完成，但有部分未处理", details);
                }

                if (result.Added.Count > 0)
                {
                    ShowSnackbar(
                        (mode == AttachmentMode.Copied ? "已添加 " : "已链接 ") + result.Added.Count + " 个文件",
                        false);
                }
                else if (!result.HasErrors && result.Skipped.Count == 0)
                {
                    ShowSnackbar("没有添加文件", false);
                }
            }
            finally
            {
                IsFileBusy = false;
                FileOperationPercent = 0;
                FileOperationText = string.Empty;
            }
        }

        private async Task ExportBackupAsync()
        {
            var suggested = "任务噗噗-备份-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".zip";
            var path = _dialogs.PickBackupToSave(suggested);
            if (string.IsNullOrWhiteSpace(path)) return;

            IsFileBusy = true;
            FileOperationText = "正在导出完整备份…";
            try
            {
                var data = BuildData();
                var result = await _backups.ExportAsync(path, data);
                var message = "已备份 " + result.TaskCount + " 个任务、" + result.FileCount + " 个资料库文件。";
                if (result.Warnings.Count > 0)
                {
                    message += Environment.NewLine + Environment.NewLine + "以下缺失文件未打包：" +
                               Environment.NewLine + string.Join(Environment.NewLine, result.Warnings.Take(8));
                }

                _dialogs.ShowMessage("备份完成", message);
            }
            finally
            {
                IsFileBusy = false;
                FileOperationText = string.Empty;
            }
        }

        private async Task ImportBackupAsync()
        {
            var path = _dialogs.PickBackupToOpen();
            if (string.IsNullOrWhiteSpace(path)) return;

            IsFileBusy = true;
            FileOperationText = "正在检查备份…";
            try
            {
                using (var plan = await _backups.InspectAsync(path))
                {
                    var warningText = plan.Warnings.Count > 0
                        ? Environment.NewLine + Environment.NewLine + "注意：" + plan.Warnings.Count + " 个文件缺失，恢复后会标记为缺失。"
                        : string.Empty;
                    var message = "备份包含 " + plan.Data.Tasks.Count + " 个任务、" +
                                  plan.FileCount + " 个资料库文件、 " + plan.LinkedFileCount + " 个链接文件。" +
                                  Environment.NewLine + Environment.NewLine +
                                  "恢复会覆盖当前任务和清单数据，当前数据将自动备份，操作可以撤销。" +
                                  warningText;
                    if (!_dialogs.Confirm("从备份恢复", message, "恢复并覆盖", true))
                    {
                        return;
                    }

                    PrepareUndo();
                    _repository.CreateAutoBackup();
                    FileOperationText = "正在恢复文件…";
                    var errors = await _backups.ApplyImportAsync(plan);
                    ApplyData(plan.Data);
                    SaveNow();
                    var resultMessage = "已恢复 " + plan.Data.Tasks.Count + " 个任务。";
                    if (errors.Count > 0)
                    {
                        resultMessage += Environment.NewLine + Environment.NewLine +
                                         "部分文件恢复失败：" + Environment.NewLine +
                                         string.Join(Environment.NewLine, errors.Take(10));
                    }

                    _dialogs.ShowMessage("恢复完成", resultMessage);
                    ShowSnackbar("已从备份恢复，可撤销", true);
                }
            }
            finally
            {
                IsFileBusy = false;
                FileOperationText = string.Empty;
            }
        }

        private async Task CleanupFilesAsync()
        {
            var orphans = _attachments.FindOrphans(Tasks);
            if (orphans.Count == 0)
            {
                _dialogs.ShowMessage("清理未使用文件", "资料库中没有发现未引用的文件。");
                return;
            }

            var size = FileSizeFormatter.Format(_attachments.GetOrphanSize(orphans));
            var message = "发现 " + orphans.Count + " 个没有被任何任务引用的资料库文件，共 " + size + "。" +
                          Environment.NewLine + Environment.NewLine +
                          "确认后会将这些文件移入 Windows 回收站。链接的原文件永远不会被删除。";
            if (!_dialogs.Confirm("清理未使用文件", message, "移入回收站", true))
            {
                return;
            }

            IsFileBusy = true;
            FileOperationText = "正在清理未使用文件…";
            try
            {
                var result = await _attachments.CleanupOrphansAsync(orphans);
                var resultText = "已移入回收站 " + result.Deleted + " 个文件，释放 " +
                                 FileSizeFormatter.Format(result.BytesFreed) + "。";
                if (result.Failed > 0)
                {
                    resultText += Environment.NewLine + "有 " + result.Failed + " 个文件未能清理：" +
                                  Environment.NewLine + string.Join(Environment.NewLine, result.Errors.Take(8));
                }

                _dialogs.ShowMessage("清理完成", resultText);
                RefreshView();
            }
            finally
            {
                IsFileBusy = false;
                FileOperationText = string.Empty;
            }
        }

        private void ClearAllTasks()
        {
            if (!_dialogs.Confirm(
                    "清空全部任务",
                    "将删除所有任务和清单，应用里的文件副本会保留在资料库中。此操作可以撤销。",
                    "清空任务",
                    true))
            {
                return;
            }

            PrepareUndo();
            CloseDetail();
            Tasks.Clear();
            RefreshView();
            ShowSnackbar("已清空全部任务", true);
            ScheduleSave();
        }

        private void RestoreSampleData()
        {
            if (!_dialogs.Confirm(
                    "恢复示例数据",
                    "当前任务和清单将被示例数据替换。当前数据会先记录为可撤销状态，资料库文件不会删除。",
                    "恢复示例",
                    true))
            {
                return;
            }

            PrepareUndo();
            var seed = SeedDataFactory.Create();
            ApplyData(new AppData
            {
                Version = 1,
                Lists = seed.Lists,
                Tasks = seed.Tasks,
                Settings = Settings,
                SeededAt = seed.SeededAt,
                TagPresets = new ObservableCollection<TagPreset>(_tagPresets),
                TaskFilters = new ObservableCollection<TaskFilterDefinition>(_taskFilters),
                FileBoxes = new ObservableCollection<FileBox>(_fileBoxes),
                Flows = new ObservableCollection<FlowDefinition>(_flows),
                MergedHosts = new ObservableCollection<MergedHost>(_mergedHosts),
                FocusSessions = new ObservableCollection<FocusSession>(_focusSessions)
            });
            NavigateTo(TaskViewKind.Today, null);
            ShowSnackbar("已恢复示例数据", true);
            SaveNow();
        }

        private void OpenDataFolder()
        {
            try
            {
                _repository.Paths.EnsureDirectories();
                AttachmentService.OpenFolder(_repository.Paths.DataRoot);
            }
            catch (Exception ex)
            {
                HandleError(ex);
            }
        }

        private void HandleError(Exception exception)
        {
            Log(exception, "操作失败");
            _dialogs.ShowMessage("出了点小问题", exception?.Message ?? "未知错误。");
        }

        private void Log(Exception exception, string context)
        {
            _logger?.Error(context, exception);
        }

        private static string ShortTitle(string title)
        {
            var value = string.IsNullOrWhiteSpace(title) ? "未命名任务" : title.Trim();
            return value.Length > 18 ? value.Substring(0, 18) + "…" : value;
        }
    }
}
