using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using TaskPupu.Core.Services;
using TaskPupu.Services;

namespace TaskPupu.Views
{
    public partial class ImagePreviewWindow : Window
    {
        private readonly string _path;
        private readonly string _openPath;

        public ImagePreviewWindow(string path, string title)
            : this(path, title, path, "图片预览", "打开原文件", null)
        {
        }

        private ImagePreviewWindow(string path, string title, string openPath,
            string windowKind, string openLabel, string hint)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _path = path ?? string.Empty;
            _openPath = string.IsNullOrWhiteSpace(openPath) ? _path : openPath;
            var name = string.IsNullOrWhiteSpace(title) ? Path.GetFileName(_openPath) : title;
            Title = windowKind + " · " + name;
            HeaderTitle.Text = name;
            HeaderHint.Text = string.IsNullOrWhiteSpace(hint) ? _openPath : hint;
            OpenFileButton.Content = openLabel;
            Loaded += (s, e) =>
            {
                try
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                    image.UriSource = new Uri(Path.GetFullPath(_path), UriKind.Absolute);
                    image.EndInit();
                    image.Freeze();
                    PreviewImage.Source = image;
                }
                catch (Exception ex)
                {
                    HeaderHint.Text = "无法加载缩略图：" + ex.Message;
                }
            };
        }

        public static void Show(string path, string title, Window owner)
        {
            var window = new ImagePreviewWindow(path, title) { Owner = owner };
            window.Show();
        }

        public static void ShowScore(string thumbnailPath, string title, string scorePath,
            string hint, Window owner)
        {
            var window = new ImagePreviewWindow(thumbnailPath, title, scorePath,
                "乐谱预览", "用 MuseScore 打开", hint)
            {
                Owner = owner
            };
            window.Show();
        }

        private void OpenFileOnClick(object sender, RoutedEventArgs e)
        {
            try
            {
                if (ShellFileHelper.OpenFile(_openPath) || !ScorePreviewService.IsScorePath(_openPath))
                {
                    return;
                }

                MuseScoreHelper.TryOpen(_openPath, out _);
            }
            catch
            {
                // The shell may reject a missing or protected file; the preview stays open.
            }
        }

        private void CloseOnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
