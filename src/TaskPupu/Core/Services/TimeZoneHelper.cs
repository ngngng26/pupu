using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace TaskPupu.Core.Services
{
    public sealed class TimeZoneOption
    {
        public string Id { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string OffsetLabel { get; set; } = string.Empty;

        public override string ToString() => Label;
    }

    public static class TimeZoneHelper
    {
        private static readonly Lazy<ObservableCollection<TimeZoneOption>> OptionList =
            new Lazy<ObservableCollection<TimeZoneOption>>(BuildOptions);

        public static ObservableCollection<TimeZoneOption> Options => OptionList.Value;

        public static string GetLabel(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return "本地时间";
            }

            var option = Options.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            return option?.Label ?? id;
        }

        public static string GetOffsetLabel(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return LocalOffsetLabel();
            }

            var option = Options.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            return option?.OffsetLabel ?? string.Empty;
        }

        public static string LocalOffsetLabel()
        {
            var offset = TimeZoneInfo.Local.GetUtcOffset(DateTime.Now);
            return "UTC" + (offset < TimeSpan.Zero ? "-" : "+") + offset.ToString(@"hh\:mm");
        }

        private static ObservableCollection<TimeZoneOption> BuildOptions()
        {
            var result = new ObservableCollection<TimeZoneOption>
            {
                new TimeZoneOption
                {
                    Id = string.Empty,
                    Label = "本地时间（" + LocalOffsetLabel() + "）",
                    OffsetLabel = LocalOffsetLabel()
                }
            };

            foreach (var zone in TimeZoneInfo.GetSystemTimeZones()
                         .OrderBy(x => x.BaseUtcOffset)
                         .ThenBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            {
                var offset = zone.GetUtcOffset(DateTime.Now);
                var offsetLabel = "UTC" + (offset < TimeSpan.Zero ? "-" : "+") + offset.ToString(@"hh\:mm");
                result.Add(new TimeZoneOption
                {
                    Id = zone.Id,
                    Label = zone.DisplayName + "（" + offsetLabel + "）",
                    OffsetLabel = offsetLabel
                });
            }

            return result;
        }
    }
}
