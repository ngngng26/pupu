using System.Runtime.Serialization;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class RailItemSetting
    {
        [DataMember(Order = 1)]
        public string Kind { get; set; } = string.Empty;

        [DataMember(Order = 2)]
        public int Order { get; set; }

        [DataMember(Order = 3)]
        public string IconPath { get; set; } = string.Empty;

        [DataMember(Order = 4)]
        public bool IsVisible { get; set; } = true;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            IsVisible = true;
        }
    }
}
