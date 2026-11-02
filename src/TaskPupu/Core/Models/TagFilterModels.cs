using System;
using System.Collections.ObjectModel;
using System.Runtime.Serialization;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class TagPreset
    {
        [DataMember(Order = 1)]
        public string Name { get; set; } = string.Empty;
    }

    public enum TaskFilterField
    {
        List,
        Tag,
        Date,
        Priority,
        Content,
        Type
    }

    public enum TaskFilterOperator
    {
        Is,
        IsNot,
        Contains,
        NotContains,
        Has,
        NotHas,
        On,
        Before,
        After,
        Between
    }

    [DataContract]
    public sealed class TaskFilterCondition
    {
        [DataMember(Order = 1)]
        public TaskFilterField Field { get; set; }

        [DataMember(Order = 2)]
        public TaskFilterOperator Operator { get; set; }

        [DataMember(Order = 3)]
        public string Value { get; set; } = string.Empty;

        [DataMember(Order = 4)]
        public string Value2 { get; set; } = string.Empty;
    }

    [DataContract]
    public sealed class TaskFilterDefinition
    {
        [DataMember(Order = 1)]
        public Guid Id { get; set; } = Guid.NewGuid();

        [DataMember(Order = 2)]
        public string Name { get; set; } = string.Empty;

        [DataMember(Order = 3)]
        public ObservableCollection<string> Tags { get; set; } = new ObservableCollection<string>();

        [DataMember(Order = 4)]
        public bool MatchAll { get; set; }

        [DataMember(Order = 5)]
        public string SearchText { get; set; } = string.Empty;

        [DataMember(Order = 6)]
        public ObservableCollection<TaskFilterCondition> Conditions { get; set; } =
            new ObservableCollection<TaskFilterCondition>();

        [DataMember(Order = 7)]
        public bool UseAdvanced { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Tags = Tags ?? new ObservableCollection<string>();
            Conditions = Conditions ?? new ObservableCollection<TaskFilterCondition>();
            if (Id == Guid.Empty)
            {
                Id = Guid.NewGuid();
            }
        }
    }
}
