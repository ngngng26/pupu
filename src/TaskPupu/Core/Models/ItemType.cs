using System;
using System.Text.RegularExpressions;

namespace TaskPupu.Core.Models
{
    /// <summary>
    /// The two fixed item kinds. The former customizable task types have been
    /// replaced by these two types, so a task is always "任务" and a note is
    /// always "笔记" regardless of its list, tags or priority.
    /// </summary>
    public static class ItemType
    {
        public const string Task = "任务";
        public const string Note = "笔记";
    }

    public enum InternalLinkKind
    {
        Note,
        Task
    }

    /// <summary>
    /// Creates and parses internal links for notes and tasks. Links look like
    /// taskpupu://note/{guid} or taskpupu://task/{guid}; they can be pasted
    /// into any rich text editor in the app and open the matching editor.
    /// </summary>
    public static class InternalLinkHelper
    {
        public const string NotePrefix = "taskpupu://note/";
        public const string TaskPrefix = "taskpupu://task/";

        private static readonly Regex Pattern = new Regex(
            @"^taskpupu://(?<kind>note|task)/(?<id>[0-9a-fA-F\-]{32,36})/?$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static string CreateNote(Guid noteId)
        {
            return NotePrefix + noteId.ToString("N");
        }

        public static string CreateTask(Guid taskId)
        {
            return TaskPrefix + taskId.ToString("N");
        }

        public static bool TryParse(string value, out InternalLinkKind kind, out Guid itemId)
        {
            kind = InternalLinkKind.Note;
            itemId = Guid.Empty;
            var text = (value ?? string.Empty).Trim();
            var match = Pattern.Match(text);
            if (!match.Success || !Guid.TryParse(match.Groups["id"].Value, out itemId))
            {
                return false;
            }

            kind = string.Equals(match.Groups["kind"].Value, "task", StringComparison.OrdinalIgnoreCase)
                ? InternalLinkKind.Task
                : InternalLinkKind.Note;
            return true;
        }
    }

    /// <summary>Backward-compatible note-only wrapper.</summary>
    public static class NoteLinkHelper
    {
        public const string Prefix = InternalLinkHelper.NotePrefix;

        public static string Create(Guid noteId) => InternalLinkHelper.CreateNote(noteId);

        public static bool TryParse(string value, out Guid noteId)
        {
            noteId = Guid.Empty;
            if (!InternalLinkHelper.TryParse(value, out var kind, out var id) ||
                kind != InternalLinkKind.Note)
            {
                return false;
            }

            noteId = id;
            return true;
        }
    }
}
