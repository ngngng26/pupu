using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TaskPupu.Core.Models;
using TaskPupu.ViewModels;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Views
{
    public partial class NotesWindow : Window
    {
        private readonly MainViewModel _main;
        private readonly NoteModuleViewModel _module;

        public NotesWindow(MainViewModel main)
        {
            InitializeComponent();
            TaskPupu.Services.FramelessWindowHelper.Attach(this);
            _main = main;
            _module = new NoteModuleViewModel(main);
            DataContext = _module;
            Loaded += (s, e) =>
            {
                if (_module.SelectedNote == null && _module.VisibleNotes.Count > 0)
                {
                    _module.SelectedNote = _module.VisibleNotes[0];
                }
            };
        }

        private void NotesList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
        }

        private void NotesList_OnMouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (NotesList.SelectedItem is NoteItem note && _main != null)
            {
                EditorWindows.ShowNote(_main, note);
                e.Handled = true;
            }
        }

        private void NewNoteOnClick(object sender, RoutedEventArgs e)
        {
            var note = _main.CreateNote(null);
            _module.Refresh();
            _module.SelectedNote = note;
        }

        private void TemplatesOnClick(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button))
            {
                return;
            }

            var menu = new ContextMenu();
            foreach (var template in _main.NoteTemplates)
            {
                var item = new MenuItem { Header = template.Name };
                var captured = template;
                item.Click += (s, args) =>
                {
                    var note = _main.CreateNote(captured);
                    _module.Refresh();
                    _module.SelectedNote = note;
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new Separator());
            var empty = new MenuItem { Header = "新建空白笔记" };
            empty.Click += (s, args) =>
            {
                var note = _main.CreateNote(null);
                _module.Refresh();
                _module.SelectedNote = note;
            };
            menu.Items.Add(empty);
            button.ContextMenu = menu;
            menu.IsOpen = true;
        }

    }

    public sealed class NoteModuleViewModel : ObservableObject
    {
        private readonly MainViewModel _main;
        private readonly ObservableCollection<NoteItem> _visibleNotes = new ObservableCollection<NoteItem>();
        private NoteItem _selectedNote;
        private string _searchText = string.Empty;

        public NoteModuleViewModel(MainViewModel main)
        {
            _main = main;
            _main.Notes.CollectionChanged += (s, e) => Refresh();
            Refresh();
        }

        public MainViewModel Main => _main;
        public ObservableCollection<NoteItem> VisibleNotes => _visibleNotes;
        public System.Collections.IEnumerable ListChoices => _main.ListChoices;
        public System.Collections.IEnumerable PriorityOptions => _main.PriorityOptions;
        public System.Collections.IEnumerable TaskTypeOptions => _main.TaskTypeOptions;

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetField(ref _searchText, value ?? string.Empty))
                {
                    Refresh();
                }
            }
        }

        public NoteItem SelectedNote
        {
            get => _selectedNote;
            set
            {
                if (SetField(ref _selectedNote, value))
                {
                    OnPropertyChanged(nameof(HasSelection));
                }
            }
        }

        public bool HasSelection => SelectedNote != null;

        public string NoteCountText => _main.Notes.Count + " 条笔记";

        public void Refresh()
        {
            var query = (SearchText ?? string.Empty).Trim();
            var selected = SelectedNote;
            var items = _main.Notes
                .Where(x => x != null)
                .Where(x => query.Length == 0 ||
                            (x.DisplayTitle ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                            (x.ContentText ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                            x.Tags.Any(tag => tag.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0))
                .OrderByDescending(x => x.IsPinned)
                .ThenByDescending(x => x.UpdatedAt)
                .ToList();

            _visibleNotes.Clear();
            foreach (var note in items)
            {
                var list = _main.ListChoices.FirstOrDefault(x => x.Id == (note.ListId ?? Guid.Empty))
                           ?? _main.ListChoices.FirstOrDefault();
                note.ListLabel = list?.Name ?? "收集箱";
                note.ListColor = list?.Color ?? "#8A94A6";
                _visibleNotes.Add(note);
            }

            if (selected != null && _visibleNotes.Contains(selected))
            {
                SelectedNote = selected;
            }
            else
            {
                SelectedNote = _visibleNotes.FirstOrDefault();
            }

            OnPropertyChanged(nameof(NoteCountText));
            OnPropertyChanged(nameof(HasSelection));
        }
    }
}
