using System;
using System.Globalization;

namespace TaskPupu.Core.Services
{
    public static class LunarDateHelper
    {
        private static readonly ChineseLunisolarCalendar Calendar = new ChineseLunisolarCalendar();

        public static string GetLabel(DateTime date)
        {
            try
            {
                if (date < Calendar.MinSupportedDateTime || date > Calendar.MaxSupportedDateTime)
                {
                    return string.Empty;
                }

                var day = Calendar.GetDayOfMonth(date);
                if (day == 1)
                {
                    var year = Calendar.GetYear(date);
                    var month = Calendar.GetMonth(date);
                    var leap = Calendar.IsLeapMonth(year, month);
                    return (leap ? "闰" : string.Empty) + MonthName(month);
                }

                return DayName(day);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string MonthName(int month)
        {
            switch (month)
            {
                case 1: return "正月";
                case 2: return "二月";
                case 3: return "三月";
                case 4: return "四月";
                case 5: return "五月";
                case 6: return "六月";
                case 7: return "七月";
                case 8: return "八月";
                case 9: return "九月";
                case 10: return "十月";
                case 11: return "冬月";
                case 12: return "腊月";
                default: return "腊月";
            }
        }

        private static string DayName(int day)
        {
            if (day <= 10)
            {
                return "初" + ChineseNumber(day);
            }

            if (day < 20)
            {
                return "十" + ChineseNumber(day - 10);
            }

            if (day == 20)
            {
                return "二十";
            }

            if (day < 30)
            {
                return "廿" + ChineseNumber(day - 20);
            }

            return "三十";
        }

        private static string ChineseNumber(int value)
        {
            switch (value)
            {
                case 1: return "一";
                case 2: return "二";
                case 3: return "三";
                case 4: return "四";
                case 5: return "五";
                case 6: return "六";
                case 7: return "七";
                case 8: return "八";
                case 9: return "九";
                case 10: return "十";
                default: return string.Empty;
            }
        }
    }
}
