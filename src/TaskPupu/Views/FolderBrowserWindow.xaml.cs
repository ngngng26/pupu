using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using TaskPupu.Core.Services;
using TaskPupu.Services;

namespace TaskPupu.Views
{
    public partial class FolderBrowserWindow : Window
    {
        private static FolderBrowserWindow _instance;
        private string _currentFolder;

        public FolderBrowserWindow(string folder)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _currentFolder = folder ?? string.Empty;
            LoadFolder();
        }

        public static void Show(string folder, Window owner)
        {
            if (_instance != null)
            {
                _instance._currentFolder = folder;
                _instance.LoadFolder();
                _instance.Activate();
                return;
            }

            _instance = new FolderBrowserWindow(folder) { Owner = owner };
            _instance.Closed += (s, e) => _instance = null;
            _instance.Show();
        }

        private void LoadFolder()
        {
            var entries = new List<FolderEntry>();
            try
            {
                if (string.IsNullOrWhiteSpace(_currentFolder) || !Directory.Exists(_currentFolder))
                {
                    StatusText.Text = "文件夹不存在：" + _currentFolder;
                    FileList.ItemsSource = entries;
                    PathText.Text = _currentFolder;
                    return;
                }

                var dir = new DirectoryInfo(_currentFolder);
                PathText.Text = dir.FullName;
                foreach (var child in dir.EnumerateDirectories().OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    entries.Add(new FolderEntry
                    {
                        Name = child.Name,
                        FullPath = child.FullName,
                        IsDirectory = true,
                        KindLabel = "文件夹",
                        SizeLabel = "",
                        ModifiedLabel = child.LastWriteTime.ToString("yyyy-MM-dd HH:mm")
                    });
                }
                foreach (var child in dir.EnumerateFiles().OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    entries.Add(new FolderEntry
                    {
                        Name = child.Name,
                        FullPath = child.FullName,
                        IsDirectory = false,
                        KindLabel = child.Extension.TrimStart('.').ToUpperInvariant(),
                        SizeLabel = FormatSize(child.Length),
                        ModifiedLabel = child.LastWriteTime.ToString("yyyy-MM-dd HH:mm")
                    });
                }
                StatusText.Text = "共 " + entries.Count + " 项";
            }
            catch (Exception ex)
            {
                StatusText.Text = "读取文件夹失败：" + ex.Message;
            }

            FileList.ItemsSource = entries;
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " KB";
            if (bytes < 1024L * 1024 * 1024) return (bytes / (1024.0 * 1024)).ToString("0.#") + " MB";
            return (bytes / (1024.0 * 1024 * 1024)).ToString("0.#") + " GB";
        }

        private void UpOnClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var parent = Directory.GetParent(_currentFolder);
                if (parent == null) return;
                _currentFolder = parent.FullName;
                LoadFolder();
            }
            catch (Exception ex)
            {
                StatusText.Text = "无法返回上一级：" + ex.Message;
            }
        }

        private void RefreshOnClick(object sender, RoutedEventArgs e)
        {
            LoadFolder();
        }

        private void CopyPathOnClick(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(_currentFolder);
                StatusText.Text = "已复制路径：" + _currentFolder;
            }
            catch
            {
                StatusText.Text = "复制路径失败。";
            }
        }

        private async void OpenExplorerOnClick(object sender, RoutedEventArgs e)
        {
            StatusText.Text = "正在尝试打开资源管理器…";
            var task = Task.Run(() => ShellFileHelper.OpenFolderByShell(_currentFolder));
            var completed = await Task.WhenAny(task, Task.Delay(1800));
            if (completed == task && task.Result)
            {
                StatusText.Text = "已交给资源管理器打开。";
            }
            else
            {
                StatusText.Text = "资源管理器没有响应，当前仍在内置文件夹视图中。";
            }
        }

        private void FileList_OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (FileList.SelectedItem is not FolderEntry entry) return;
            if (entry.IsDirectory)
            {
                _currentFolder = entry.FullPath;
                LoadFolder();
                return;
            }

            if (!ShellFileHelper.OpenFile(entry.FullPath))
            {
                StatusText.Text = "无法打开文件：" + entry.Name;
            }
        }
    }

    public sealed class FolderEntry
    {
        public string Name { get; set; }
        public string FullPath { get; set; }
        public bool IsDirectory { get; set; }
        public string KindLabel { get; set; }
        public string SizeLabel { get; set; }
        public string ModifiedLabel { get; set; }
    }
}
