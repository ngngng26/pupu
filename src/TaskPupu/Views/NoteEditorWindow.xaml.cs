using System.ComponentModel;
using System.Windows;
using TaskPupu.Core.Models;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class NoteEditorWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly NoteItem _note;
        private bool _fullscreen;
        private double _restoreWidth = 820;
        private double _restoreHeight = 760;

        public NoteEditorWindow(MainViewModel viewModel, NoteItem note, bool fullscreen = false)
        {
            InitializeComponent();
            FramelessWindowHelper.Attach(this);
            _viewModel = viewModel;
            _note = note;
            Panel.Note = note;
            Panel.ViewModel = viewModel;
            UpdateTitle();
            if (note != null)
            {
                note.PropertyChanged += NoteOnPropertyChanged;
            }

            Loaded += (s, e) =>
            {
                Panel.FocusTitle();
                if (fullscreen)
                {
                    SetFullscreen(true);
                }
            };
        }

        private void NoteOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(NoteItem.Title))
            {
                UpdateTitle();
            }
        }

        private void UpdateTitle()
        {
            var title = _note == null ? "编辑笔记" : _note.DisplayTitle;
            Title = "编辑笔记 · " + title;
            HeaderTitle.Text = title;
        }

        private void CloseOnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void ToggleFullscreenOnClick(object sender, RoutedEventArgs e)
        {
            SetFullscreen(!_fullscreen);
        }

        public void SetFullscreen(bool fullscreen)
        {
            if (_fullscreen == fullscreen)
            {
                return;
            }

            _fullscreen = fullscreen;
            if (fullscreen)
            {
                if (WindowState == WindowState.Normal)
                {
                    _restoreWidth = Width;
                    _restoreHeight = Height;
                }

                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Maximized;
                FramelessWindowHelper.SetTitleBarVisible(this, false);
                FullscreenButton.Content = "\uE73F";
                FullscreenButton.ToolTip = "退出全屏";
            }
            else
            {
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.CanResize;
                WindowState = WindowState.Normal;
                Width = _restoreWidth > 600 ? _restoreWidth : 820;
                Height = _restoreHeight > 520 ? _restoreHeight : 760;
                FramelessWindowHelper.SetTitleBarVisible(this, true);
                FullscreenButton.Content = "\uE740";
                FullscreenButton.ToolTip = "全屏编辑";
            }
        }

        private void Window_OnClosing(object sender, CancelEventArgs e)
        {
            try
            {
                Panel.FlushHistory();
                if (_note != null)
                {
                    _note.PropertyChanged -= NoteOnPropertyChanged;
                    _note.Touch();
                }

                _viewModel?.NotifyNotesChanged();
                _viewModel?.SaveNowCommand?.Execute(null);
            }
            catch
            {
            }
        }
    }
}
