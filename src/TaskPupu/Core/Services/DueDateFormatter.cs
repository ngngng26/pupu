using System;
using System.Globalization;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    public static class DueDateFormatter
    {
        public static string Format(TaskItem task, DateTime now)
        {
            if (task == null)
            {
                return string.Empty;
            }

            var time = NormalizeTime(task.DueTime);
            if (!task.DueDate.HasValue)
            {
                return string.Empty;
            }

            var due = task.DueDate.Value.Date;
            var today = now.Date;
            var days = (due - today).Days;
            string dateText;

            if (days < 0)
            {
                dateText = "逾期 " + Math.Abs(days) + " 天";
            }
            else if (days == 0)
            {
                dateText = "今天";
            }
            else if (days == 1)
            {
                dateText = "明天";
            }
            else if (days == 2)
            {
                dateText = "后天";
            }
            else if (due.Year == today.Year)
            {
                dateText = due.ToString("M月d日", CultureInfo.GetCultureInfo("zh-CN")) + " " + WeekdayName(due.DayOfWeek);
            }
            else
            {
                dateText = due.ToString("yyyy年M月d日", CultureInfo.GetCultureInfo("zh-CN"));
            }

            if (HasRange(task))
            {
                return FormatRange(task, today, dateText, false);
            }

            return string.IsNullOrEmpty(time) ? dateText : dateText + " " + DateTimePreferences.FormatTime(time);
        }

        public static string FormatRow(TaskItem task, DateTime now)
        {
            if (task == null || !task.DueDate.HasValue)
            {
                return string.Empty;
            }

            var due = task.DueDate.Value.Date;
            var today = now.Date;
            var days = (due - today).Days;
            if (days == 0)
            {
                return "今天";
            }

            if (days == 1)
            {
                return "明天";
            }

            return due.Year == today.Year
                ? due.ToString("M月d日", CultureInfo.GetCultureInfo("zh-CN"))
                : due.ToString("yyyy年M月d日", CultureInfo.GetCultureInfo("zh-CN"));
        }

        public static string FormatDetail(TaskItem task, DateTime now)
        {
            if (task == null || !task.DueDate.HasValue)
            {
                return "添加日期";
            }

            var due = task.DueDate.Value.Date;
            var today = now.Date;
            var days = (due - today).Days;
            var time = NormalizeTime(task.DueTime);
            string dateText;
            if (days < 0)
            {
                dateText = due.ToString("M月d日", CultureInfo.GetCultureInfo("zh-CN")) + "，延期" + Math.Abs(days) + "天";
            }
            else if (days == 0)
            {
                dateText = "今天";
            }
            else if (days == 1)
            {
                dateText = "明天";
            }
            else if (due.Year == today.Year)
            {
                dateText = due.ToString("M月d日", CultureInfo.GetCultureInfo("zh-CN"));
            }
            else
            {
                dateText = due.ToString("yyyy年M月d日", CultureInfo.GetCultureInfo("zh-CN"));
            }

            if (HasRange(task))
            {
                return FormatRange(task, today, dateText, true);
            }

            return string.IsNullOrEmpty(time) ? dateText : dateText + " " + DateTimePreferences.FormatTime(time);
        }

        public static DueTone GetTone(TaskItem task, DateTime now)
        {
            if (task == null || !task.DueDate.HasValue)
            {
                return DueTone.None;
            }

            var due = task.DueDate.Value.Date;
            var today = now.Date;
            if (due < today)
            {
                return DueTone.Overdue;
            }

            if (due == today)
            {
                var time = NormalizeTime(task.DueTime);
                if (!string.IsNullOrEmpty(time))
                {
                    var parts = time.Split(':');
                    if (parts.Length == 2 &&
                        int.TryParse(parts[0], out var hour) &&
                        int.TryParse(parts[1], out var minute))
                    {
                        var deadline = today.AddHours(hour).AddMinutes(minute);
                        if (now > deadline)
                        {
                            return DueTone.Overdue;
                        }
                    }
                }

                return DueTone.Today;
            }

            if ((due - today).Days <= 3)
            {
                return DueTone.Soon;
            }

            return DueTone.Normal;
        }

        private static bool HasRange(TaskItem task)
        {
            return task != null && task.DueDate.HasValue && task.DueEndDate.HasValue &&
                   (task.DueAllDay ||
                    task.DueEndDate.Value.Date > task.DueDate.Value.Date ||
                    !string.IsNullOrWhiteSpace(task.DueEndTime));
        }

        private static string FormatRange(TaskItem task, DateTime today, string startText, bool detail)
        {
            var start = task.DueDate.Value.Date;
            var end = task.DueEndDate.Value.Date;
            var startTime = NormalizeTime(task.DueTime);
            var endTime = NormalizeTime(task.DueEndTime);
            var startDisplay = DateTimePreferences.FormatTime(startTime);
            var endDisplay = DateTimePreferences.FormatTime(endTime);
            if (task.DueAllDay)
            {
                return start == end
                    ? startText + " 全天"
                    : DateText(start, today, detail) + " – " + DateText(end, today, detail) + " 全天";
            }

            if (start == end)
            {
                if (!string.IsNullOrEmpty(startDisplay) && !string.IsNullOrEmpty(endDisplay))
                {
                    return startText + " " + startDisplay + "–" + endDisplay;
                }

                if (!string.IsNullOrEmpty(startDisplay))
                {
                    return startText + " " + startDisplay;
                }

                if (!string.IsNullOrEmpty(endDisplay))
                {
                    return startText + " – " + endDisplay;
                }

                return startText;
            }

            var left = DateText(start, today, detail);
            if (!string.IsNullOrEmpty(startDisplay))
            {
                left += " " + startDisplay;
            }

            var right = DateText(end, today, detail);
            if (!string.IsNullOrEmpty(endDisplay))
            {
                right += " " + endDisplay;
            }

            return left + " – " + right;
        }

        private static string DateText(DateTime date, DateTime today, bool detail)
        {
            var days = (date.Date - today.Date).Days;
            if (!detail && days == 0)
            {
                return "今天";
            }

            if (!detail && days == 1)
            {
                return "明天";
            }

            return date.Year == today.Year
                ? date.ToString("M月d日", CultureInfo.GetCultureInfo("zh-CN"))
                : date.ToString("yyyy年M月d日", CultureInfo.GetCultureInfo("zh-CN"));
        }

        public static string NormalizeTime(string value)
        {
            return DateTimePreferences.NormalizeTime(value);
        }

        public static string WeekdayName(DayOfWeek day)
        {
            switch (day)
            {
                case DayOfWeek.Monday:
                    return "周一";
                case DayOfWeek.Tuesday:
                    return "周二";
                case DayOfWeek.Wednesday:
                    return "周三";
                case DayOfWeek.Thursday:
                    return "周四";
                case DayOfWeek.Friday:
                    return "周五";
                case DayOfWeek.Saturday:
                    return "周六";
                default:
                    return "周日";
            }
        }
    }
}
