using System;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TaskPupu.Core.Models;

namespace TaskPupu.Views
{
    public partial class ReminderWindow : Window
    {
        private readonly TaskItem _task;
        private readonly Action<TaskItem> _snooze;
        private readonly Action<TaskItem> _complete;
        private MediaPlayer _player;

        public ReminderWindow(
            TaskItem task,
            TaskReminderProfile profile,
            string backgroundPath,
            string soundPath,
            Action<TaskItem> snooze,
            Action<TaskItem> complete)
        {
            InitializeComponent();
            _task = task;
            _snooze = snooze;
            _complete = complete;

            var text = profile?.PopupText;
            if (string.IsNullOrWhiteSpace(text))
            {
                text = "该做这件事了";
            }

            PopupTextBlock.Text = text.Replace("{title}", task?.Title ?? string.Empty);
            TaskTitleBlock.Text = task?.Title ?? string.Empty;
            BackgroundImage.Source = LoadImage(backgroundPath);

            Loaded += (s, e) => PlaySound(soundPath);
            Closed += (s, e) =>
            {
                try
                {
                    _player?.Close();
                }
                catch
                {
                }
            };
        }

        private static ImageSource LoadImage(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }

            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null;
            }
        }

        private void PlaySound(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                SystemSounds.Exclamation.Play();
                return;
            }

            try
            {
                _player = new MediaPlayer();
                _player.Open(new Uri(path, UriKind.Absolute));
                _player.Play();
            }
            catch
            {
                SystemSounds.Exclamation.Play();
            }
        }

        private void SnoozeOnClick(object sender, RoutedEventArgs e)
        {
            _snooze?.Invoke(_task);
            Close();
        }

        private void CompleteOnClick(object sender, RoutedEventArgs e)
        {
            _complete?.Invoke(_task);
            Close();
        }

        private void CloseOnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
