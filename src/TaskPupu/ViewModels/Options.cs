using System.Windows.Input;
using TaskPupu.Core.Models;
using TaskPupu.Core.Utilities;

namespace TaskPupu.ViewModels
{
    public sealed class SmartNavItem : ObservableObject
    {
        private int _count;
        private bool _isActive;

        public TaskViewKind Kind { get; set; }
        public string Label { get; set; }
        public string Glyph { get; set; }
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

    public sealed class StatusOption
    {
        public StatusFilter Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class SortOption
    {
        public SortMode Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class ThemeOption
    {
        public ThemeMode Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class ListChoice
    {
        public System.Guid Id { get; set; }
        public string Name { get; set; }
        public string Color { get; set; }
        public override string ToString() => Name;
    }

    public sealed class PreviewChip
    {
        public string Text { get; set; }
        public string Kind { get; set; }
        public override string ToString() => Text;
    }

    public sealed class SearchFilterOption
    {
        public string Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class PriorityOption
    {
        public TaskPriority Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }
}
