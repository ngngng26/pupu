using System;
using System.Runtime.Serialization;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class NoteActivity
    {
        [DataMember(Order = 1)]
        public DateTime At { get; set; } = DateTime.Now;

        [DataMember(Order = 2)]
        public string UserName { get; set; } = string.Empty;

        [DataMember(Order = 3)]
        public string Action { get; set; } = string.Empty;

        [DataMember(Order = 4)]
        public string Detail { get; set; } = string.Empty;

        [IgnoreDataMember]
        public string TimeLabel => At.ToString("M月d日 HH:mm");

        [IgnoreDataMember]
        public string UserLabel => string.IsNullOrWhiteSpace(UserName) ? "我" : UserName.Trim();

        [IgnoreDataMember]
        public string ActionLabel
        {
            get
            {
                var action = (Action ?? string.Empty).Trim();
                var detail = (Detail ?? string.Empty).Trim();
                if (detail.Length == 0)
                {
                    return action;
                }

                return action.Length == 0 ? detail : action + " · " + detail;
            }
        }

        public override string ToString() => TimeLabel + " " + UserLabel + " " + ActionLabel;
    }
}
