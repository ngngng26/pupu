using System;
using System.Collections.ObjectModel;
using System.Runtime.Serialization;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class MergedHost : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _name = "合并视图";
        private string _color = "#7C6CF0";
        private int _layoutMode;

        [DataMember(Order = 1)]
        public Guid Id
        {
            get => _id;
            set => SetField(ref _id, value == Guid.Empty ? Guid.NewGuid() : value);
        }

        [DataMember(Order = 2)]
        public string Name
        {
            get => _name;
            set => SetField(ref _name, string.IsNullOrWhiteSpace(value) ? "合并视图" : value.Trim());
        }

        [DataMember(Order = 3)]
        public string Color
        {
            get => _color;
            set => SetField(ref _color, string.IsNullOrWhiteSpace(value) ? "#7C6CF0" : value.Trim());
        }

        /// <summary>0: vertical sections, 1: top tabs.</summary>
        [DataMember(Order = 4)]
        public int LayoutMode
        {
            get => _layoutMode;
            set => SetField(ref _layoutMode, value == 1 ? 1 : 0);
        }

        [DataMember(Order = 5)]
        public ObservableCollection<Guid> MemberBoxIds { get; set; } = new ObservableCollection<Guid>();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            _name = string.IsNullOrWhiteSpace(_name) ? "合并视图" : _name.Trim();
            _color = string.IsNullOrWhiteSpace(_color) ? "#7C6CF0" : _color.Trim();
            MemberBoxIds = MemberBoxIds ?? new ObservableCollection<Guid>();
        }
    }
}
