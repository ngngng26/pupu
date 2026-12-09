using System;
using System.Collections.Specialized;
using System.Windows;
using TaskPupu.Core.Models;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class NoteActivityWindow : Window
    {
        private readonly NoteItem _note;

        public NoteActivityWindow(MainViewModel viewModel, NoteItem note)
        {
            InitializeComponent();
            TaskPupu.Services.FramelessWindowHelper.Attach(this);
            _note = note;
            if (note == null)
            {
                return;
            }

            Title = "笔记动态 · " + note.DisplayTitle;
            NoteTitleText.Text = note.DisplayTitle;
            ActivityList.ItemsSource = note.Activities;
            note.Activities.CollectionChanged += ActivitiesOnCollectionChanged;
            Closed += (s, e) => note.Activities.CollectionChanged -= ActivitiesOnCollectionChanged;
            UpdateState();
        }

        public NoteActivityWindow(NoteItem note)
            : this(null, note)
        {
        }

        private void ActivitiesOnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            UpdateState();
        }

        private void UpdateState()
        {
            var count = _note?.Activities.Count ?? 0;
            CountText.Text = "共 " + count + " 条动态";
            EmptyPanel.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ActivityList.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private void CloseOnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
