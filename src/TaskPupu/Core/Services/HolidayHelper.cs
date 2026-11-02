using System;
using System.Collections.Generic;

namespace TaskPupu.Core.Services
{
    public enum HolidayKind
    {
        None,
        Holiday,
        MakeupWorkday
    }

    /// <summary>
    /// A small built-in holiday table for the current Chinese statutory
    /// calendar. Weekend days are shown as rest days, and the listed make-up
    /// workdays are shown as workdays. The dates follow the State Council
    /// 2026 holiday arrangement.
    /// </summary>
    public static class HolidayHelper
    {
        private static readonly Dictionary<DateTime, string> Holidays = BuildHolidays();
        private static readonly HashSet<DateTime> MakeupWorkdays = new HashSet<DateTime>
        {
            new DateTime(2026, 1, 4),
            new DateTime(2026, 2, 14),
            new DateTime(2026, 2, 28),
            new DateTime(2026, 5, 9),
            new DateTime(2026, 9, 20),
            new DateTime(2026, 10, 10)
        };

        public static HolidayKind GetKind(DateTime date, out string holidayName)
        {
            date = date.Date;
            holidayName = string.Empty;
            if (MakeupWorkdays.Contains(date))
            {
                holidayName = "调休上班";
                return HolidayKind.MakeupWorkday;
            }

            if (Holidays.TryGetValue(date, out holidayName))
            {
                return HolidayKind.Holiday;
            }

            if (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday)
            {
                holidayName = "周末";
                return HolidayKind.Holiday;
            }

            return HolidayKind.None;
        }

        public static string GetMarker(DateTime date)
        {
            switch (GetKind(date, out _))
            {
                case HolidayKind.Holiday:
                    return "休";
                case HolidayKind.MakeupWorkday:
                    return "班";
                default:
                    return string.Empty;
            }
        }

        public static bool IsHoliday(DateTime date)
        {
            return GetKind(date, out _) == HolidayKind.Holiday;
        }

        private static Dictionary<DateTime, string> BuildHolidays()
        {
            var result = new Dictionary<DateTime, string>();
            AddRange(result, new DateTime(2026, 1, 1), new DateTime(2026, 1, 3), "元旦");
            AddRange(result, new DateTime(2026, 2, 15), new DateTime(2026, 2, 23), "春节");
            AddRange(result, new DateTime(2026, 4, 4), new DateTime(2026, 4, 6), "清明节");
            AddRange(result, new DateTime(2026, 5, 1), new DateTime(2026, 5, 5), "劳动节");
            AddRange(result, new DateTime(2026, 6, 19), new DateTime(2026, 6, 21), "端午节");
            AddRange(result, new DateTime(2026, 9, 25), new DateTime(2026, 9, 27), "中秋节");
            AddRange(result, new DateTime(2026, 10, 1), new DateTime(2026, 10, 7), "国庆节");
            return result;
        }

        private static void AddRange(Dictionary<DateTime, string> target, DateTime start, DateTime end, string name)
        {
            for (var date = start.Date; date <= end.Date; date = date.AddDays(1))
            {
                target[date] = name;
            }
        }
    }
}
