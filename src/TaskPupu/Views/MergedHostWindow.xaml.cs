using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using TaskPupu.Core.Models;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class MergedHostWindow : Window, INotifyPropertyChanged
    {
        private readonly MainViewModel _viewModel;
        private string _statusText = "合并视图把多个收纳盒的文件放在一个窗口中查看。";

        public MergedHostWindow(MainViewModel viewModel, MergedHost host)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            Host = host ?? throw new ArgumentNullException(nameof(host));
            Title = "合并视图 · " + Host.Name;
            DataContext = this;
            RefreshGroups();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public MergedHost Host { get; }
        public ObservableCollection<MergedHostGroup> Groups { get; } =
            new ObservableCollection<MergedHostGroup>();
        public bool IsTabLayout => Host.LayoutMode == 1;
        public bool IsSectionLayout => Host.LayoutMode != 1;
        public string Subtitle => Groups.Count + " 个收纳盒 · " +
                                  Groups.Sum(x => x.Items.Count) + " 个文件";
        public string StatusText
        {
            get => _statusText;
            set
            {
                if (string.Equals(_statusText, value, StringComparison.Ordinal)) return;
                _statusText = value;
                OnPropertyChanged(nameof(StatusText));
            }
        }

        public static void Show(MainViewModel viewModel, MergedHost host, Window owner)
        {
            var window = new MergedHostWindow(viewModel, host) { Owner = owner };
            window.Show();
        }

        private void RefreshGroups()
        {
            Groups.Clear();
            foreach (var id in Host.MemberBoxIds)
            {
                var box = _viewModel.FileBoxes.FirstOrDefault(x => x.Id == id);
                if (box == null) continue;
                var group = new MergedHostGroup { Box = box };
                foreach (var item in _viewModel.FileBoxService.SortItems(box))
                {
                    group.Items.Add(new MergedHostItem { Box = box, Item = item });
                }
                Groups.Add(group);
            }
            OnPropertyChanged(nameof(Groups));
            OnPropertyChanged(nameof(Subtitle));
        }

        private void SectionLayoutOnClick(object sender, RoutedEventArgs e)
        {
            SetLayout(0);
        }

        private void TabLayoutOnClick(object sender, RoutedEventArgs e)
        {
            SetLayout(1);
        }

        private void SetLayout(int mode)
        {
            Host.LayoutMode = mode;
            OnPropertyChanged(nameof(IsTabLayout));
            OnPropertyChanged(nameof(IsSectionLayout));
            _viewModel.SaveFileBoxes();
        }

        private void RefreshOnClick(object sender, RoutedEventArgs e)
        {
            RefreshGroups();
            StatusText = "已刷新合并视图。";
        }

        private void Item_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount < 2 || !((sender as FrameworkElement)?.DataContext is MergedHostItem row))
            {
                return;
            }

            if (!_viewModel.FileBoxService.Open(row.Box, row.Item))
            {
                StatusText = "无法打开：" + row.Item.DisplayName;
            }
            e.Handled = true;
        }

        private void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class MergedHostGroup
    {
        public FileBox Box { get; set; }
        public ObservableCollection<MergedHostItem> Items { get; } =
            new ObservableCollection<MergedHostItem>();
        public string CountLabel => Items.Count + " 个文件";
    }

    public sealed class MergedHostItem
    {
        public FileBox Box { get; set; }
        public FileBoxItem Item { get; set; }
    }
}
