using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using TaskPupu.Core.Models;
using TaskPupu.Core.Utilities;

namespace TaskPupu.ViewModels
{
    public enum TaskSectionKind
    {
        Overdue,
        Today,
        Upcoming,
        NoDate,
        Completed
    }

    public sealed class TaskSection : ObservableObject
    {
        private bool _isExpanded = true;

        public string Title { get; set; }
        public TaskSectionKind Kind { get; set; }
        public ObservableCollection<TaskItem> Tasks { get; } = new ObservableCollection<TaskItem>();
        public int TotalCount { get; set; }
        public bool ShowPostpone { get; set; }
        public bool ShowViewAll { get; set; }

        public bool IsExpanded
        {
            get => _isExpanded;
            set => SetField(ref _isExpanded, value);
        }
    }

    public sealed class TagNavItem : ObservableObject
    {
        private int _count;
        private bool _isActive;

        public string Name { get; set; }
        public string DisplayName => "#" + Name;
        public ICommand Command { get; set; }

        public int Count
        {
            get => _count;
            set => SetField(ref _count, value);
        }

        public bool IsActive
        {
            get => _isActive;
            set => SetField(ref _isActive, value);
        }

        public override string ToString() => Name;
    }

    public sealed class FilterNavItem : ObservableObject
    {
        private int _count;
        private bool _isActive;

        public string Key { get; set; }
        public TaskFilterKind Kind { get; set; }
        public Guid? CustomFilterId { get; set; }
        public bool IsCustom => CustomFilterId.HasValue;
        public string Label { get; set; }
        public string Glyph { get; set; }
        public IList<string> Tags { get; set; } = new List<string>();
        public bool MatchAll { get; set; }
        public string SearchText { get; set; } = string.Empty;
        public IList<TaskFilterCondition> Conditions { get; set; } = new List<TaskFilterCondition>();
        public ICommand Command { get; set; }

        public int Count
        {
            get => _count;
            set => SetField(ref _count, value);
        }

        public bool IsActive
        {
            get => _isActive;
            set => SetField(ref _isActive, value);
        }

        public override string ToString() => Label;
    }

    public sealed class TaskReminderEventArgs : EventArgs
    {
        public TaskItem Task { get; set; }
        public TaskReminderProfile Profile { get; set; }
        public string BackgroundPath { get; set; }
        public string SoundPath { get; set; }
    }

    public sealed class TaskTypeOption
    {
        public string Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class RailItemViewModel : ObservableObject
    {
        private bool _isActive;

        public string Kind { get; set; }
        public string Label { get; set; }
        public string Glyph { get; set; }
        public string ToolTip { get; set; }
        public ICommand Command { get; set; }
        public object CommandParameter { get; set; }
        public ImageSource ImageSource { get; set; }
        public bool HasCustomIcon => ImageSource != null;
        public bool IsVisible { get; set; } = true;

        public bool IsActive
        {
            get => _isActive;
            set => SetField(ref _isActive, value);
        }

        public override string ToString() => Label;
    }

    public sealed class CalendarDayItem
    {
        public DateTime Date { get; set; }
        public string DayNumber { get; set; }
        public string LunarLabel { get; set; }
        public string HolidayLabel { get; set; }
        public string AutomationName { get; set; }
        public int TaskCount { get; set; }
        public bool IsCurrentMonth { get; set; }
        public bool IsToday { get; set; }
        public bool IsSelected { get; set; }
    }

    public sealed class QuadrantGroup
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public ObservableCollection<TaskItem> Tasks { get; } = new ObservableCollection<TaskItem>();
        public int Count => Tasks.Count;
    }

    public sealed class WeekStartOption
    {
        public int Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class TimeFormatOption
    {
        public bool Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class DueOffsetOption
    {
        public int? Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class TagChoiceItem : ObservableObject
    {
        private bool _isSelected;

        public string Name { get; set; }

        public bool IsSelected
        {
            get => _isSelected;
            set => SetField(ref _isSelected, value);
        }
    }

    public sealed class DailyCompletion
    {
        public DateTime Date { get; set; }
        public string DayLabel { get; set; }
        public int Count { get; set; }
        public double BarHeight { get; set; }
        public bool IsToday { get; set; }
    }
}
