using System;
using System.Collections.ObjectModel;
using System.Runtime.Serialization;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class AppData
    {
        [DataMember(Order = 1)]
        public int Version { get; set; } = 1;

        [DataMember(Order = 2)]
        public ObservableCollection<TaskList> Lists { get; set; } = new ObservableCollection<TaskList>();

        [DataMember(Order = 3)]
        public ObservableCollection<TaskItem> Tasks { get; set; } = new ObservableCollection<TaskItem>();

        [DataMember(Order = 4)]
        public AppSettings Settings { get; set; } = new AppSettings();

        [DataMember(Order = 5)]
        public DateTime? SeededAt { get; set; }

        [DataMember(Order = 6)]
        public ObservableCollection<TagPreset> TagPresets { get; set; } = new ObservableCollection<TagPreset>();

        [DataMember(Order = 7)]
        public ObservableCollection<TaskFilterDefinition> TaskFilters { get; set; } =
            new ObservableCollection<TaskFilterDefinition>();

        [DataMember(Order = 8)]
        public ObservableCollection<NoteItem> Notes { get; set; } =
            new ObservableCollection<NoteItem>();

        [DataMember(Order = 9)]
        public ObservableCollection<FileBox> FileBoxes { get; set; } =
            new ObservableCollection<FileBox>();

        [DataMember(Order = 10)]
        public ObservableCollection<FlowDefinition> Flows { get; set; } =
            new ObservableCollection<FlowDefinition>();

        [DataMember(Order = 11)]
        public ObservableCollection<MergedHost> MergedHosts { get; set; } =
            new ObservableCollection<MergedHost>();

        [DataMember(Order = 12)]
        public ObservableCollection<FocusSession> FocusSessions { get; set; } =
            new ObservableCollection<FocusSession>();

        public AppData()
        {
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Lists = Lists ?? new ObservableCollection<TaskList>();
            Tasks = Tasks ?? new ObservableCollection<TaskItem>();
            Settings = Settings ?? new AppSettings();
            TagPresets = TagPresets ?? new ObservableCollection<TagPreset>();
            TaskFilters = TaskFilters ?? new ObservableCollection<TaskFilterDefinition>();
            Notes = Notes ?? new ObservableCollection<NoteItem>();
            FileBoxes = FileBoxes ?? new ObservableCollection<FileBox>();
            Flows = Flows ?? new ObservableCollection<FlowDefinition>();
            MergedHosts = MergedHosts ?? new ObservableCollection<MergedHost>();
            FocusSessions = FocusSessions ?? new ObservableCollection<FocusSession>();
        }
    }
}
