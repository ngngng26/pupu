using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    public sealed class QuickAddDraft
    {
        public string Title { get; set; } = string.Empty;
        public DateTime? DueDate { get; set; }
        public string DueTime { get; set; } = string.Empty;
        public TaskPriority Priority { get; set; } = TaskPriority.None;
        public List<string> Tags { get; } = new List<string>();
        public Guid? ListId { get; set; }
        public string ListName { get; set; } = string.Empty;
        public bool HasMetadata =>
            DueDate.HasValue ||
            !string.IsNullOrWhiteSpace(DueTime) ||
            Priority != TaskPriority.None ||
            Tags.Count > 0 ||
            ListId.HasValue;

        public QuickAddDraft Clone()
        {
            var clone = new QuickAddDraft
            {
                Title = Title,
                DueDate = DueDate,
                DueTime = DueTime,
                Priority = Priority,
                ListId = ListId,
                ListName = ListName
            };
            clone.Tags.AddRange(Tags);
            return clone;
        }
    }

    public static class QuickAddParser
    {
        private static readonly Regex TagRegex = new Regex(@"(?<prefix>^|\s)#(?<tag>[^\s#]+)", RegexOptions.Compiled);
        private static readonly Regex PriorityRegex = new Regex(@"(?<prefix>^|\s)!(?<priority>高|中|低|无)(?=\s|$)", RegexOptions.Compiled);
        private static readonly Regex ListRegex = new Regex(@"(?<prefix>^|\s)@(?<name>[^\s@]+)", RegexOptions.Compiled);
        private static readonly Regex DateRegex = new Regex(
            @"(?<nextweek>下周[一二三四五六日天])|(?<weekday>周[一二三四五六日天])|(?<today>今天)|(?<tomorrow>明天)|(?<aftertomorrow>后天)|(?<iso>\d{4}-\d{1,2}-\d{1,2})|(?<monthday>\d{1,2}月\d{1,2}[日号])",
            RegexOptions.Compiled);
        private static readonly Regex TimeRegex = new Regex(@"(?<!\d)(?<hour>[01]?\d|2[0-3]):(?<minute>[0-5]\d)(?!\d)", RegexOptions.Compiled);

        public static QuickAddDraft Parse(
            string text,
            IEnumerable<TaskList> lists,
            DateTime now,
            DateTime? defaultDueDate = null,
            Guid? defaultListId = null)
        {
            var working = (text ?? string.Empty).Trim();
            var draft = new QuickAddDraft();
            var knownLists = (lists ?? Enumerable.Empty<TaskList>()).Where(x => x != null).ToList();

            working = TagRegex.Replace(working, match =>
            {
                var tag = match.Groups["tag"].Value.Trim();
                if (tag.Length > 0 && !draft.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase) && draft.Tags.Count < 20)
                {
                    draft.Tags.Add(tag.Length > 24 ? tag.Substring(0, 24) : tag);
                }

                return match.Groups["prefix"].Value;
            });

            working = PriorityRegex.Replace(working, match =>
            {
                switch (match.Groups["priority"].Value)
                {
                    case "高":
                        draft.Priority = TaskPriority.High;
                        break;
                    case "低":
                        draft.Priority = TaskPriority.Low;
                        break;
                    case "无":
                        draft.Priority = TaskPriority.None;
                        break;
                    default:
                        draft.Priority = TaskPriority.Normal;
                        break;
                }

                return match.Groups["prefix"].Value;
            });

            working = ListRegex.Replace(working, match =>
            {
                var name = match.Groups["name"].Value;
                var list = knownLists.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                if (list == null)
                {
                    return match.Value;
                }

                draft.ListId = list.Id;
                draft.ListName = list.Name;
                return match.Groups["prefix"].Value;
            });

            var dateMatch = DateRegex.Match(working);
            if (dateMatch.Success)
            {
                var parsedDate = TryParseDate(dateMatch, now.Date);
                if (parsedDate.HasValue)
                {
                    draft.DueDate = parsedDate;
                    working = working.Remove(dateMatch.Index, dateMatch.Length);
                }
            }

            var timeMatch = TimeRegex.Match(working);
            var effectiveDue = draft.DueDate ?? (defaultDueDate.HasValue ? defaultDueDate.Value.Date : (DateTime?)null);
            if (timeMatch.Success && effectiveDue.HasValue)
            {
                draft.DueTime = timeMatch.Groups["hour"].Value.PadLeft(2, '0') + ":" + timeMatch.Groups["minute"].Value;
                working = working.Remove(timeMatch.Index, timeMatch.Length);
            }

            draft.DueDate = effectiveDue;
            draft.ListId = draft.ListId ?? defaultListId;
            if (!draft.ListId.HasValue)
            {
                draft.ListName = string.Empty;
            }

            working = Regex.Replace(working, @"\s+", " ").Trim();
            working = working.Trim('-', '—', '·', '|', ',', '，', ';', '；');
            draft.Title = working.Trim();

            return draft;
        }

        private static DateTime? TryParseDate(Match match, DateTime today)
        {
            try
            {
                if (match.Groups["today"].Success)
                {
                    return today;
                }

                if (match.Groups["tomorrow"].Success)
                {
                    return today.AddDays(1);
                }

                if (match.Groups["aftertomorrow"].Success)
                {
                    return today.AddDays(2);
                }

                if (match.Groups["nextweek"].Success || match.Groups["weekday"].Success)
                {
                    var token = match.Groups["nextweek"].Success
                        ? match.Groups["nextweek"].Value
                        : match.Groups["weekday"].Value;
                    var dayChar = token[token.Length - 1];
                    var target = DayOfWeekFromChinese(dayChar);
                    if (!target.HasValue)
                    {
                        return null;
                    }

                    var days = ((int)target.Value - (int)today.DayOfWeek + 7) % 7;
                    if (match.Groups["nextweek"].Success)
                    {
                        days += 7;
                    }

                    return today.AddDays(days);
                }

                if (match.Groups["iso"].Success)
                {
                    if (DateTime.TryParseExact(
                        match.Groups["iso"].Value,
                        new[] { "yyyy-M-d", "yyyy-MM-dd" },
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var iso))
                    {
                        return iso.Date;
                    }

                    return null;
                }

                if (match.Groups["monthday"].Success)
                {
                    var raw = match.Groups["monthday"].Value
                        .Replace("月", "-")
                        .Replace("日", string.Empty)
                        .Replace("号", string.Empty);
                    var parts = raw.Split('-');
                    if (parts.Length == 2 &&
                        int.TryParse(parts[0], out var month) &&
                        int.TryParse(parts[1], out var day) &&
                        month >= 1 && month <= 12 && day >= 1 && day <= 31)
                    {
                        var candidate = new DateTime(today.Year, month, day);
                        return candidate;
                    }
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                // Ignore impossible calendar dates such as 2 月 30 日.
            }

            return null;
        }

        private static DayOfWeek? DayOfWeekFromChinese(char value)
        {
            switch (value)
            {
                case '一':
                    return DayOfWeek.Monday;
                case '二':
                    return DayOfWeek.Tuesday;
                case '三':
                    return DayOfWeek.Wednesday;
                case '四':
                    return DayOfWeek.Thursday;
                case '五':
                    return DayOfWeek.Friday;
                case '六':
                    return DayOfWeek.Saturday;
                case '日':
                case '天':
                    return DayOfWeek.Sunday;
                default:
                    return null;
            }
        }
    }
}
