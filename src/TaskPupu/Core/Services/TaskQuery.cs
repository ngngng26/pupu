using System;
using System.Collections.Generic;
using System.Linq;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    public sealed class TaskQueryOptions
    {
        public TaskViewKind View { get; set; } = TaskViewKind.Today;
        public Guid? ListId { get; set; }
        public StatusFilter Status { get; set; } = StatusFilter.Open;
        public string Search { get; set; } = string.Empty;
        public SortMode Sort { get; set; } = SortMode.Manual;
        public string Tag { get; set; } = string.Empty;
        public TaskFilterKind? Filter { get; set; }
        public IList<string> FilterTags { get; set; } = new List<string>();
        public bool FilterMatchAll { get; set; }
        public string FilterSearch { get; set; } = string.Empty;
        public IList<TaskFilterCondition> FilterConditions { get; set; } = new List<TaskFilterCondition>();
    }

    public sealed class TaskQueryResult
    {
        public List<TaskItem> Open { get; } = new List<TaskItem>();
        public List<TaskItem> Completed { get; } = new List<TaskItem>();
        public int Total => Open.Count + Completed.Count;
        public bool HasSearch { get; set; }
    }

    public sealed class TaskCounts
    {
        public int Today { get; set; }
        public int Tomorrow { get; set; }
        public int Upcoming { get; set; }
        public int Inbox { get; set; }
        public int All { get; set; }
        public int Completed { get; set; }
        public int Trash { get; set; }
        public Dictionary<Guid, int> Lists { get; } = new Dictionary<Guid, int>();
        public Dictionary<string, int> Tags { get; } =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<TaskFilterKind, int> Filters { get; } = new Dictionary<TaskFilterKind, int>();
    }

    public sealed class TodayProgress
    {
        public int Done { get; set; }
        public int Total { get; set; }
        public int Percent => Total == 0 ? 0 : (int)Math.Round(Done * 100d / Total);
    }

    public static class TaskQuery
    {
        public static TaskQueryResult FilterAndSort(
            IEnumerable<TaskItem> source,
            TaskQueryOptions options,
            DateTime now)
        {
            var result = new TaskQueryResult();
            var all = (source ?? Enumerable.Empty<TaskItem>()).Where(x => x != null).ToList();
            var today = now.Date;
            var search = (options?.Search ?? string.Empty).Trim();
            result.HasSearch = search.Length > 0;

            var visible = options?.View == TaskViewKind.Trash
                ? all.Where(x => x.IsDeleted)
                : all.Where(x => !x.IsDeleted);

            IEnumerable<TaskItem> matching;
            if (search.Length > 0)
            {
                // Search spans the current area and both completion states. Deleted tasks
                // only appear when the trash view is selected.
                matching = visible.Where(x => MatchesSearch(x, search));
            }
            else if (options?.View == TaskViewKind.Trash)
            {
                matching = visible;
            }
            else if (options?.View == TaskViewKind.Summary)
            {
                matching = Enumerable.Empty<TaskItem>();
            }
            else
            {
                var filterSearch = (options?.FilterSearch ?? string.Empty).Trim();
                IEnumerable<TaskItem> filtered;
                if (options.View == TaskViewKind.Filter &&
                    !options.Filter.HasValue &&
                    options.FilterConditions != null &&
                    options.FilterConditions.Count > 0)
                {
                    filtered = visible.Where(x =>
                        MatchesFilterConditions(x, options.FilterConditions, options.FilterMatchAll));
                }
                else
                {
                    filtered = visible
                        .Where(x => MatchesView(
                            x,
                            options.View,
                            options.ListId,
                            today,
                            options.Tag,
                            options.Filter,
                            options.FilterTags,
                            options.FilterMatchAll));
                }

                matching = filtered.Where(x => MatchesStatus(x, options.Status));
                if (filterSearch.Length > 0)
                {
                    matching = matching.Where(x => MatchesSearch(x, filterSearch));
                }
            }

            foreach (var task in matching)
            {
                if (task.IsCompleted)
                {
                    result.Completed.Add(task);
                }
                else
                {
                    result.Open.Add(task);
                }
            }

            SortOpen(result.Open, options?.Sort ?? SortMode.Manual, all);
            result.Completed.Sort((a, b) =>
            {
                var aTime = a.CompletedAt ?? DateTime.MinValue;
                var bTime = b.CompletedAt ?? DateTime.MinValue;
                var byTime = bTime.CompareTo(aTime);
                return byTime != 0 ? byTime : string.Compare(a.Title, b.Title, StringComparison.CurrentCulture);
            });

            return result;
        }

        public static bool MatchesView(
            TaskItem task,
            TaskViewKind view,
            Guid? listId,
            DateTime today,
            string tag = null,
            TaskFilterKind? filter = null,
            IList<string> filterTags = null,
            bool filterMatchAll = false)
        {
            if (task == null)
            {
                return false;
            }

            switch (view)
            {
                case TaskViewKind.Today:
                    if (task.IsCompleted)
                    {
                        return task.CompletedAt.HasValue && task.CompletedAt.Value.Date == today;
                    }

                    return task.DueDate.HasValue && task.DueDate.Value.Date <= today;
                case TaskViewKind.Tomorrow:
                    return task.DueDate.HasValue && task.DueDate.Value.Date == today.AddDays(1);
                case TaskViewKind.Upcoming:
                    return task.DueDate.HasValue &&
                           task.DueDate.Value.Date > today &&
                           task.DueDate.Value.Date <= today.AddDays(7);
                case TaskViewKind.Inbox:
                    return !task.ListId.HasValue;
                case TaskViewKind.Completed:
                    return task.IsCompleted;
                case TaskViewKind.List:
                    return listId.HasValue && task.ListId == listId;
                case TaskViewKind.Tag:
                    return !string.IsNullOrWhiteSpace(tag) &&
                           task.Tags.Any(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase));
                case TaskViewKind.Filter:
                    if (filter.HasValue)
                    {
                        return filter.Value == TaskFilterKind.WithAttachments
                            ? task.Attachments.Count > 0
                            : task.Priority == TaskPriority.High;
                    }

                    if (filterTags == null || !filterTags.Any(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        return true;
                    }

                    return MatchesFilterTags(task, filterTags, filterMatchAll);
                case TaskViewKind.Trash:
                    return task.IsDeleted;
                case TaskViewKind.Summary:
                    return false;
                default:
                    return true;
            }
        }

        public static bool MatchesFilterConditions(
            TaskItem task,
            IEnumerable<TaskFilterCondition> conditions,
            bool matchAll)
        {
            if (task == null)
            {
                return false;
            }

            var list = (conditions ?? Enumerable.Empty<TaskFilterCondition>())
                .Where(x => x != null)
                .ToList();
            if (list.Count == 0)
            {
                return true;
            }

            return matchAll
                ? list.All(x => MatchesFilterCondition(task, x))
                : list.Any(x => MatchesFilterCondition(task, x));
        }

        public static bool MatchesFilterCondition(TaskItem task, TaskFilterCondition condition)
        {
            if (task == null || condition == null)
            {
                return false;
            }

            var value = (condition.Value ?? string.Empty).Trim();
            switch (condition.Field)
            {
                case TaskFilterField.List:
                    var isInbox = string.Equals(value, "inbox", StringComparison.OrdinalIgnoreCase);
                    var hasList = Guid.TryParse(value, out var listId);
                    var matchesList = isInbox ? !task.ListId.HasValue :
                        hasList && task.ListId == listId;
                    return condition.Operator == TaskFilterOperator.IsNot ? !matchesList : matchesList;
                case TaskFilterField.Tag:
                    var hasTag = task.Tags.Any(x =>
                        string.Equals(x, value, StringComparison.OrdinalIgnoreCase));
                    return condition.Operator == TaskFilterOperator.NotHas ? !hasTag : hasTag;
                case TaskFilterField.Date:
                    if (!task.DueDate.HasValue)
                    {
                        return condition.Operator == TaskFilterOperator.IsNot;
                    }

                    if (!DateTime.TryParse(value, out var date))
                    {
                        return false;
                    }

                    var due = task.DueDate.Value.Date;
                    switch (condition.Operator)
                    {
                        case TaskFilterOperator.Before:
                            return due < date.Date;
                        case TaskFilterOperator.After:
                            return due > date.Date;
                        case TaskFilterOperator.Between:
                            if (!DateTime.TryParse(condition.Value2, out var end))
                            {
                                end = date;
                            }

                            var lower = date.Date;
                            var upper = end.Date < lower ? lower : end.Date;
                            return due >= lower && due <= upper;
                        case TaskFilterOperator.IsNot:
                            return due != date.Date;
                        default:
                            return due == date.Date;
                    }
                case TaskFilterField.Priority:
                    if (!Enum.TryParse(value, true, out TaskPriority priority))
                    {
                        return false;
                    }

                    return condition.Operator == TaskFilterOperator.IsNot
                        ? task.Priority != priority
                        : task.Priority == priority;
                case TaskFilterField.Content:
                    var text = ((task.Title ?? string.Empty) + " " + (task.Notes ?? string.Empty) +
                                " " + task.TagsText);
                    var contains = text.IndexOf(value, StringComparison.CurrentCultureIgnoreCase) >= 0;
                    return condition.Operator == TaskFilterOperator.NotContains ? !contains : contains;
                case TaskFilterField.Type:
                    if (string.Equals(value, "note", StringComparison.OrdinalIgnoreCase))
                    {
                        return !string.IsNullOrWhiteSpace(task.Notes);
                    }

                    if (string.Equals(value, "task", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    return string.Equals(task.TaskType, value, StringComparison.OrdinalIgnoreCase);
                default:
                    return true;
            }
        }

        public static bool MatchesFilterTags(TaskItem task, IEnumerable<string> tags, bool matchAll)
        {
            if (task == null)
            {
                return false;
            }

            var selected = (tags ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (selected.Count == 0)
            {
                return false;
            }

            if (matchAll)
            {
                return selected.All(tag =>
                    task.Tags.Any(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase)));
            }

            return selected.Any(tag =>
                task.Tags.Any(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase)));
        }

        public static bool MatchesStatus(TaskItem task, StatusFilter status)
        {
            switch (status)
            {
                case StatusFilter.Open:
                    return !task.IsCompleted;
                case StatusFilter.Completed:
                    return task.IsCompleted;
                default:
                    return true;
            }
        }

        public static bool MatchesSearch(TaskItem task, string search)
        {
            if (task == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            if (Contains(task.Title, search) || Contains(task.Notes, search))
            {
                return true;
            }

            if (task.Tags.Any(x => Contains(x, search)))
            {
                return true;
            }

            if (task.Subtasks.Any(x => Contains(x.Title, search)))
            {
                return true;
            }

            if (task.Attachments.Any(x => Contains(x.OriginalName, search)))
            {
                return true;
            }

            return false;
        }

        private static int PriorityRank(TaskPriority priority)
        {
            switch (priority)
            {
                case TaskPriority.High:
                    return 3;
                case TaskPriority.Normal:
                    return 2;
                case TaskPriority.Low:
                    return 1;
                default:
                    return 0;
            }
        }

        private static bool Contains(string value, string search)
        {
            return !string.IsNullOrEmpty(value) && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void SortOpen(List<TaskItem> tasks, SortMode sort, List<TaskItem> originalOrder)
        {
            var order = new Dictionary<Guid, int>();
            for (var i = 0; i < originalOrder.Count; i++)
            {
                order[originalOrder[i].Id] = i;
            }

            Comparison<TaskItem> comparison;
            switch (sort)
            {
                case SortMode.DueDate:
                    comparison = (a, b) =>
                    {
                        var byPin = b.IsPinned.CompareTo(a.IsPinned);
                        if (byPin != 0) return byPin;
                        var byDue = CompareDue(a, b);
                        if (byDue != 0) return byDue;
                        var byPriority = PriorityRank(b.Priority).CompareTo(PriorityRank(a.Priority));
                        return byPriority != 0 ? byPriority : b.CreatedAt.CompareTo(a.CreatedAt);
                    };
                    break;
                case SortMode.Priority:
                    comparison = (a, b) =>
                    {
                        var byPin = b.IsPinned.CompareTo(a.IsPinned);
                        if (byPin != 0) return byPin;
                        var byPriority = PriorityRank(b.Priority).CompareTo(PriorityRank(a.Priority));
                        if (byPriority != 0) return byPriority;
                        var byDue = CompareDue(a, b);
                        return byDue != 0 ? byDue : b.CreatedAt.CompareTo(a.CreatedAt);
                    };
                    break;
                case SortMode.Created:
                    comparison = (a, b) =>
                    {
                        var byPin = b.IsPinned.CompareTo(a.IsPinned);
                        if (byPin != 0) return byPin;
                        var byCreated = b.CreatedAt.CompareTo(a.CreatedAt);
                        return byCreated != 0 ? byCreated : CompareDue(a, b);
                    };
                    break;
                default:
                    comparison = (a, b) =>
                    {
                        var byPin = b.IsPinned.CompareTo(a.IsPinned);
                        if (byPin != 0) return byPin;
                        order.TryGetValue(a.Id, out var ai);
                        order.TryGetValue(b.Id, out var bi);
                        return ai.CompareTo(bi);
                    };
                    break;
            }

            tasks.Sort(comparison);
        }

        private static int CompareDue(TaskItem a, TaskItem b)
        {
            if (!a.DueDate.HasValue && !b.DueDate.HasValue)
            {
                return 0;
            }

            if (!a.DueDate.HasValue)
            {
                return 1;
            }

            if (!b.DueDate.HasValue)
            {
                return -1;
            }

            var byDate = a.DueDate.Value.Date.CompareTo(b.DueDate.Value.Date);
            if (byDate != 0)
            {
                return byDate;
            }

            var aTime = DueDateFormatter.NormalizeTime(a.DueTime);
            var bTime = DueDateFormatter.NormalizeTime(b.DueTime);
            if (aTime.Length == 0 && bTime.Length == 0)
            {
                return 0;
            }

            if (aTime.Length == 0)
            {
                return 1;
            }

            if (bTime.Length == 0)
            {
                return -1;
            }

            return string.Compare(aTime, bTime, StringComparison.Ordinal);
        }

        public static TaskCounts GetCounts(IEnumerable<TaskItem> source, IEnumerable<TaskList> lists, DateTime now)
        {
            var counts = new TaskCounts();
            var today = now.Date;
            var tasks = (source ?? Enumerable.Empty<TaskItem>()).Where(x => x != null).ToList();
            var listsList = (lists ?? Enumerable.Empty<TaskList>()).Where(x => x != null).ToList();

            counts.Filters[TaskFilterKind.WithAttachments] = 0;
            counts.Filters[TaskFilterKind.HighPriority] = 0;

            foreach (var task in tasks)
            {
                if (task.IsDeleted)
                {
                    counts.Trash++;
                    continue;
                }

                if (task.IsCompleted)
                {
                    counts.Completed++;
                    continue;
                }

                counts.All++;
                if (task.DueDate.HasValue && task.DueDate.Value.Date <= today)
                {
                    counts.Today++;
                }

                if (task.DueDate.HasValue && task.DueDate.Value.Date == today.AddDays(1))
                {
                    counts.Tomorrow++;
                }

                if (task.DueDate.HasValue &&
                    task.DueDate.Value.Date > today &&
                    task.DueDate.Value.Date <= today.AddDays(7))
                {
                    counts.Upcoming++;
                }

                if (!task.ListId.HasValue)
                {
                    counts.Inbox++;
                }
                else
                {
                    counts.Lists.TryGetValue(task.ListId.Value, out var existing);
                    counts.Lists[task.ListId.Value] = existing + 1;
                }

                foreach (var tag in task.Tags.Where(x => !string.IsNullOrWhiteSpace(x)))
                {
                    counts.Tags.TryGetValue(tag, out var tagCount);
                    counts.Tags[tag] = tagCount + 1;
                }

                if (task.Attachments.Count > 0)
                {
                    counts.Filters[TaskFilterKind.WithAttachments]++;
                }

                if (task.Priority == TaskPriority.High)
                {
                    counts.Filters[TaskFilterKind.HighPriority]++;
                }
            }

            foreach (var list in listsList)
            {
                if (!counts.Lists.ContainsKey(list.Id))
                {
                    counts.Lists[list.Id] = 0;
                }
            }

            return counts;
        }

        public static TodayProgress GetTodayProgress(IEnumerable<TaskItem> source, DateTime now)
        {
            var today = now.Date;
            var tasks = (source ?? Enumerable.Empty<TaskItem>())
                .Where(x => x != null && !x.IsDeleted)
                .ToList();
            var done = tasks.Count(x => x.IsCompleted && x.CompletedAt.HasValue && x.CompletedAt.Value.Date == today);
            var pending = tasks.Count(x => !x.IsCompleted && x.DueDate.HasValue && x.DueDate.Value.Date <= today);
            return new TodayProgress { Done = done, Total = done + pending };
        }

        public static TaskItem FindById(IEnumerable<TaskItem> source, Guid id)
        {
            return (source ?? Enumerable.Empty<TaskItem>()).FirstOrDefault(x => x != null && x.Id == id);
        }
    }
}
