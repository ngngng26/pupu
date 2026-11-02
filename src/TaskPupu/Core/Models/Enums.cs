namespace TaskPupu.Core.Models
{
    public enum TaskPriority
    {
        Low = 0,
        Normal = 1,
        High = 2,
        // Added later without renumbering existing values. None is deliberately last
        // so old files keep their meaning; sorting uses an explicit rank instead of
        // the numeric value.
        None = 3
    }

    public enum TaskViewKind
    {
        Today,
        Tomorrow,
        Upcoming,
        Inbox,
        All,
        Completed,
        Summary,
        Trash,
        Calendar,
        Quadrant,
        List,
        Tag,
        Filter
    }

    public enum TaskFilterKind
    {
        WithAttachments,
        HighPriority
    }

    public enum StatusFilter
    {
        Open,
        All,
        Completed
    }

    public enum SortMode
    {
        Manual,
        DueDate,
        Priority,
        Created
    }

    public enum ThemeMode
    {
        Auto,
        Light,
        Dark
    }

    public enum AttachmentMode
    {
        Copied,
        Linked
    }

    public enum DueTone
    {
        None,
        Normal,
        Soon,
        Today,
        Overdue
    }
}
