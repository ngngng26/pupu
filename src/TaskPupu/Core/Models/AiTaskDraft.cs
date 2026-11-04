using System;
using System.Collections.Generic;

namespace TaskPupu.Core.Models
{
    public sealed class AiTaskDraft
    {
        public string Title { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public DateTime? DueDate { get; set; }
        public string DueTime { get; set; } = string.Empty;
        public TaskPriority Priority { get; set; } = TaskPriority.None;
        public List<string> Tags { get; } = new List<string>();
        public List<string> Subtasks { get; } = new List<string>();
    }

    public sealed class AiTaskGenerationResult
    {
        public List<AiTaskDraft> Tasks { get; } = new List<AiTaskDraft>();
        public string Error { get; set; } = string.Empty;
        public bool Success => Tasks.Count > 0 && string.IsNullOrWhiteSpace(Error);
    }
}
