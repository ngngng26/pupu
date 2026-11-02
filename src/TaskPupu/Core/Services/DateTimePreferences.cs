using System;
using System.Globalization;
using System.Text.RegularExpressions;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    /// <summary>
    /// Global date/time presentation preferences. Values are pushed from the
    /// saved settings so controls created from XAML can stay in sync without
    /// passing the whole settings object around.
    /// </summary>
    public static class DateTimePreferences
    {
        public static bool Use12HourTime { get; private set; }
        public static int WeekStartDay { get; private set; } = 1;
        public static bool ShowLunarCalendar { get; private set; } = true;
        public static bool ShowWeekNumbers { get; private set; }
        public static bool ShowHolidayAdjustments { get; private set; }
        public static bool TimeZoneEnabled { get; private set; }
        public static string TimeZoneId { get; private set; } = string.Empty;

        public static event EventHandler Changed;

        public static void Update(AppSettings settings)
        {
            if (settings == null)
            {
                return;
            }

            var weekStart = settings.WeekStartDay < 0 || settings.WeekStartDay > 6
                ? 1
                : settings.WeekStartDay;
            var changed = Use12HourTime != settings.Use12HourTime ||
                          WeekStartDay != weekStart ||
                          ShowLunarCalendar != settings.ShowLunarCalendar ||
                          ShowWeekNumbers != settings.ShowWeekNumbers ||
                          ShowHolidayAdjustments != settings.ShowHolidayAdjustments ||
                          TimeZoneEnabled != settings.TimeZoneEnabled ||
                          !string.Equals(TimeZoneId, settings.TimeZoneId ?? string.Empty,
                              StringComparison.OrdinalIgnoreCase);
            Use12HourTime = settings.Use12HourTime;
            WeekStartDay = weekStart;
            ShowLunarCalendar = settings.ShowLunarCalendar;
            ShowWeekNumbers = settings.ShowWeekNumbers;
            ShowHolidayAdjustments = settings.ShowHolidayAdjustments;
            TimeZoneEnabled = settings.TimeZoneEnabled;
            TimeZoneId = settings.TimeZoneId ?? string.Empty;
            if (changed)
            {
                Changed?.Invoke(null, EventArgs.Empty);
            }
        }

        public static string FormatTime(string value)
        {
            var normalized = NormalizeTime(value);
            if (!Use12HourTime || normalized.Length == 0 ||
                !TimeSpan.TryParseExact(normalized, @"hh\:mm", CultureInfo.InvariantCulture, out var time))
            {
                return normalized;
            }

            var hour = time.Hours;
            var period = hour >= 12 ? "下午" : "上午";
            var display = hour % 12;
            if (display == 0)
            {
                display = 12;
            }

            return period + " " + display.ToString("00") + ":" + time.Minutes.ToString("00");
        }

        public static string FormatDateTime(DateTime value)
        {
            return value.ToString("yyyy-MM-dd") + " " +
                   FormatTime(value.ToString("HH:mm", CultureInfo.InvariantCulture));
        }

        public static bool TryParseDateTime(string value, out DateTime result)
        {
            result = default;
            var text = (value ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return false;
            }

            if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out result))
            {
                return true;
            }

            var match = Regex.Match(text,
                @"^(?<date>.+?)\s*(?<period>上午|下午|AM|PM)?\s*(?<time>\d{1,2}:\d{2})$",
                RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                return false;
            }

            if (!DateTime.TryParse(match.Groups["date"].Value.Trim(), CultureInfo.CurrentCulture,
                    DateTimeStyles.None, out var date))
            {
                return false;
            }

            var normalized = NormalizeTime(match.Groups["period"].Value + " " + match.Groups["time"].Value);
            if (normalized.Length == 0 ||
                !TimeSpan.TryParseExact(normalized, @"hh\:mm", CultureInfo.InvariantCulture, out var time))
            {
                return false;
            }

            result = date.Date.Add(time);
            return true;
        }

        public static string NormalizeTime(string value)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return string.Empty;
            }

            var match = Regex.Match(text,
                @"^(?<period>上午|下午|AM|PM)?\s*(?<hour>\d{1,2})[:：](?<minute>\d{2})\s*(?<trailing>上午|下午|AM|PM)?$",
                RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                return string.Empty;
            }

            if (!int.TryParse(match.Groups["hour"].Value, out var hour) ||
                !int.TryParse(match.Groups["minute"].Value, out var minute) ||
                hour < 0 || hour > 23 || minute < 0 || minute > 59)
            {
                return string.Empty;
            }

            var period = (match.Groups["period"].Value + match.Groups["trailing"].Value).Trim();
            if (period.Length > 0)
            {
                var isPm = string.Equals(period, "下午", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(period, "PM", StringComparison.OrdinalIgnoreCase);
                if (isPm && hour < 12)
                {
                    hour += 12;
                }
                else if (!isPm && hour == 12)
                {
                    hour = 0;
                }
            }

            return hour.ToString("00") + ":" + minute.ToString("00");
        }

        public static string WeekdayName(int value)
        {
            switch ((value % 7 + 7) % 7)
            {
                case 0: return "周日";
                case 1: return "周一";
                case 2: return "周二";
                case 3: return "周三";
                case 4: return "周四";
                case 5: return "周五";
                default: return "周六";
            }
        }

        public static string WeekdayShortName(int value)
        {
            return WeekdayName(value).Substring(1);
        }

        public static string[] WeekdayHeaders()
        {
            var headers = new string[7];
            for (var i = 0; i < 7; i++)
            {
                headers[i] = WeekdayShortName(WeekStartDay + i);
            }

            return headers;
        }

        public static int GetWeekNumber(DateTime date)
        {
            try
            {
                return CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(
                    date,
                    CalendarWeekRule.FirstFourDayWeek,
                    (DayOfWeek)WeekStartDay);
            }
            catch
            {
                return 0;
            }
        }
    }
}
