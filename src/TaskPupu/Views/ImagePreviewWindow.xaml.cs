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

        public ImagePreviewWindow(string path, string title)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _path = path ?? string.Empty;
            var name = string.IsNullOrWhiteSpace(title) ? Path.GetFileName(_path) : title;
            Title = "图片预览 · " + name;
            HeaderTitle.Text = name;
            HeaderHint.Text = _path;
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
                    HeaderHint.Text = "无法加载图片：" + ex.Message;
                }
            };
        }

        public static void Show(string path, string title, Window owner)
        {
            var window = new ImagePreviewWindow(path, title) { Owner = owner };
            window.Show();
        }

        private void OpenFileOnClick(object sender, RoutedEventArgs e)
        {
            try
            {
                ShellFileHelper.OpenFile(_path);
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
