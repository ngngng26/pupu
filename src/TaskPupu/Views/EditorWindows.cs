using System;
using System.Collections.Generic;
using System.Windows;
using TaskPupu.Core.Models;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    /// <summary>
    /// Central place for the independent task/note editor windows. Reusing an
    /// existing window for the same item keeps double-click from stacking
    /// duplicate editors.
    /// </summary>
    public static class EditorWindows
    {
        private static readonly Dictionary<Guid, Window> TaskWindows = new Dictionary<Guid, Window>();
        private static readonly Dictionary<Guid, Window> NoteWindows = new Dictionary<Guid, Window>();

        public static void ShowTask(MainViewModel viewModel, TaskItem task)
        {
            if (viewModel == null || task == null)
            {
                return;
            }

            if (TaskWindows.TryGetValue(task.Id, out var existing) && existing != null)
            {
                existing.Activate();
                return;
            }

            var window = new TaskEditorWindow(viewModel, task);
            TaskWindows[task.Id] = window;
            window.Closed += (s, e) =>
            {
                if (TaskWindows.TryGetValue(task.Id, out var current) && ReferenceEquals(current, window))
                {
                    TaskWindows.Remove(task.Id);
                }
            };
            window.Show();
            window.Activate();
        }

        public static void ShowNote(MainViewModel viewModel, NoteItem note)
        {
            if (viewModel == null || note == null)
            {
                return;
            }

            if (NoteWindows.TryGetValue(note.Id, out var existing) && existing != null)
            {
                if (existing is NoteEditorWindow noteWindow)
                {
                    noteWindow.SetFullscreen(false);
                }

                existing.Activate();
                return;
            }

            TrackNoteWindow(new NoteEditorWindow(viewModel, note), note.Id);
        }

        public static void ShowNoteFullscreen(MainViewModel viewModel, NoteItem note)
        {
            if (viewModel == null || note == null)
            {
                return;
            }

            if (NoteWindows.TryGetValue(note.Id, out var existing) && existing != null)
            {
                if (existing is NoteEditorWindow noteWindow)
                {
                    noteWindow.SetFullscreen(true);
                }

                existing.Activate();
                return;
            }

            TrackNoteWindow(new NoteEditorWindow(viewModel, note, true), note.Id);
        }

        private static void TrackNoteWindow(NoteEditorWindow window, Guid noteId)
        {
            NoteWindows[noteId] = window;
            window.Closed += (s, e) =>
            {
                if (NoteWindows.TryGetValue(noteId, out var current) && ReferenceEquals(current, window))
                {
                    NoteWindows.Remove(noteId);
                }
            };
            window.Show();
            window.Activate();
        }
    }
}
