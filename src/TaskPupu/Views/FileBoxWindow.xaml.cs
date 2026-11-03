using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using TaskPupu.Core.Models;
using TaskPupu.Core.Services;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class FileBoxWindow : Window, INotifyPropertyChanged
    {
        private static FileBoxWindow _instance;
        private readonly MainViewModel _viewModel;
        private readonly ObservableCollection<FileBoxItem> _items = new ObservableCollection<FileBoxItem>();
        private readonly ObservableCollection<FileBoxRow> _rows = new ObservableCollection<FileBoxRow>();
        private FileBox _selectedBox;
        private string _searchText = string.Empty;
        private string _selectedFileCategory = "all";
        private string _statusText = "选择或新建一个收纳盒，把文件拖进来。";
        private int _itemsPerRow = 6;
        private bool _suspendRefresh;
        private int _previewCheckVersion;

        public FileBoxWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            DataContext = this;
            SortOptions = new ObservableCollection<FileBoxSortOption>
            {
                new FileBoxSortOption { Value = 0, Label = "手动" },
                new FileBoxSortOption { Value = 1, Label = "名称" },
                new FileBoxSortOption { Value = 2, Label = "时间" },
                new FileBoxSortOption { Value = 3, Label = "大小" }
            };
            FileCategoryOptions = new ObservableCollection<FileBoxCategoryOption>
            {
                new FileBoxCategoryOption { Value = "all", Label = "全部类型" },
                new FileBoxCategoryOption { Value = "image", Label = "图片" },
                new FileBoxCategoryOption { Value = "document", Label = "文档" },
                new FileBoxCategoryOption { Value = "score", Label = "乐谱" },
                new FileBoxCategoryOption { Value = "audio", Label = "音频" },
                new FileBoxCategoryOption { Value = "video", Label = "视频" },
                new FileBoxCategoryOption { Value = "archive", Label = "压缩包" },
                new FileBoxCategoryOption { Value = "folder", Label = "文件夹" },
                new FileBoxCategoryOption { Value = "other", Label = "其他" }
            };
            Loaded += (s, e) =>
            {
                // Let the window paint before building the first file list. Large
                // boxes can take a moment to lay out and decode thumbnails.
                Dispatcher.BeginInvoke(new Action(InitializeFirstBox),
                    System.Windows.Threading.DispatcherPriority.Background);
            };
        }

        private void InitializeFirstBox()
        {
            if (SelectedBox == null && Boxes.Count > 0)
            {
                // The SelectedBox setter already refreshes the item list.
                SelectedBox = Boxes[0];
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public static void Show(MainViewModel viewModel, Window owner)
        {
            if (_instance != null)
            {
                if (_instance.WindowState == WindowState.Minimized)
                {
                    _instance.WindowState = WindowState.Normal;
                }

                _instance.Activate();
                return;
            }

            _instance = new FileBoxWindow(viewModel)
            {
                Owner = owner
            };
            _instance.Closed += (s, e) => _instance = null;
            _instance.Show();
        }

        public static void Show(MainViewModel viewModel, Window owner, FileBox box, FileBoxItem item)
        {
            Show(viewModel, owner);
            _instance?.SelectBoxAndItem(box, item);
        }

        private void SelectBoxAndItem(FileBox box, FileBoxItem item)
        {
            if (box == null || !_viewModel.FileBoxes.Contains(box))
            {
                return;
            }

            _suspendRefresh = true;
            try
            {
                SelectedBox = box;
                BoxList.SelectedItem = box;
                SearchText = item?.DisplayName ?? string.Empty;
            }
            finally
            {
                _suspendRefresh = false;
            }

            RefreshItems();
            Activate();
        }

        public ObservableCollection<FileBox> Boxes => _viewModel.FileBoxes;
        public ObservableCollection<FileBoxItem> Items => _items;
        public ObservableCollection<FileBoxRow> Rows => _rows;
        public ObservableCollection<FileBoxSortOption> SortOptions { get; }
        public ObservableCollection<FileBoxCategoryOption> FileCategoryOptions { get; }
        public ObservableCollection<MergedHost> MergedHosts => _viewModel.MergedHosts;

        public FileBox SelectedBox
        {
            get => _selectedBox;
            set
            {
                if (ReferenceEquals(_selectedBox, value))
                {
                    return;
                }

                _selectedBox = value;
                OnPropertyChanged(nameof(SelectedBox));
                OnPropertyChanged(nameof(HeaderTitle));
                OnPropertyChanged(nameof(HeaderSubtitle));
                OnPropertyChanged(nameof(IsGridView));
                OnPropertyChanged(nameof(IsListView));
                OnPropertyChanged(nameof(LayoutButtonText));
                OnPropertyChanged(nameof(HasNoItems));
                OnPropertyChanged(nameof(IconCardWidth));
                OnPropertyChanged(nameof(IconCardHeight));
                OnPropertyChanged(nameof(CardSlotWidth));
                OnPropertyChanged(nameof(CardSlotHeight));
                RefreshItems();
            }
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (string.Equals(_searchText, value, StringComparison.Ordinal))
                {
                    return;
                }

                _searchText = value ?? string.Empty;
                OnPropertyChanged(nameof(SearchText));
                RefreshItems();
            }
        }

        public string SelectedFileCategory
        {
            get => _selectedFileCategory;
            set
            {
                var next = string.IsNullOrWhiteSpace(value) ? "all" : value;
                if (string.Equals(_selectedFileCategory, next, StringComparison.Ordinal)) return;
                _selectedFileCategory = next;
                OnPropertyChanged(nameof(SelectedFileCategory));
                RefreshItems();
            }
        }

        public bool IsGridView => SelectedBox == null || !SelectedBox.IsListView;
        public bool IsListView => SelectedBox != null && SelectedBox.IsListView;
        public bool HasNoItems => _items.Count == 0;
        public string LayoutButtonText => IsListView ? "网格" : "列表";
        public double IconCardWidth => (SelectedBox?.IconSize ?? 76) + 28;
        public double IconCardHeight => (SelectedBox?.IconSize ?? 76) + 50;
        public double CardSlotWidth => IconCardWidth + 8;
        public double CardSlotHeight => IconCardHeight + 8;

        public string HeaderTitle => SelectedBox?.Name ?? "文件收纳盒";
        public string HeaderSubtitle
        {
            get
            {
                if (SelectedBox == null) return "把文件拖进收纳盒，按自己的方式整理。";
                var source = string.IsNullOrWhiteSpace(SelectedBox.SourceFolder)
                    ? "未设置来源文件夹"
                    : "来源：" + SelectedBox.SourceFolder;
                return SelectedBox.CountLabel + " · " + SelectedBox.SortLabel + "排序 · " + source;
            }
        }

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

        private void RefreshItems()
        {
            if (_suspendRefresh)
            {
                return;
            }

            var previewVersion = ++_previewCheckVersion;
            _items.Clear();
            if (SelectedBox != null)
            {
                var query = SearchText.Trim();
                var source = _viewModel.FileBoxService.SortItems(SelectedBox);
                if (!string.Equals(_selectedFileCategory, "all", StringComparison.Ordinal))
                {
                    source = source.Where(x => string.Equals(x.CategoryKey, _selectedFileCategory,
                        StringComparison.Ordinal));
                }
                if (query.Length > 0)
                {
                    source = source.Where(x => MatchesSearch(x, query));
                }

                foreach (var item in source)
                {
                    var fullPath = _viewModel.FileBoxService.GetFullPath(SelectedBox, item);
                    var previewPath = fullPath;
                    var hasPreview = item.IsImage && !string.IsNullOrWhiteSpace(fullPath);
                    if (item.IsScore && !string.IsNullOrWhiteSpace(fullPath))
                    {
                        var thumbnail = ScorePreviewService.GetThumbnailPath(fullPath, _viewModel.DataRoot);
                        if (!string.IsNullOrWhiteSpace(thumbnail))
                        {
                            previewPath = thumbnail;
                            hasPreview = true;
                        }
                    }

                    item.PreviewPath = previewPath;
                    // Assume a preview is available so the window can paint
                    // immediately. Missing linked files are corrected below
                    // without blocking the UI thread.
                    item.HasPreview = hasPreview;
                    _items.Add(item);
                }
            }

            _itemsPerRow = CalculateItemsPerRow();
            RebuildRows();
            OnPropertyChanged(nameof(Items));
            OnPropertyChanged(nameof(HasNoItems));
            OnPropertyChanged(nameof(HeaderSubtitle));
            VerifyPreviewFiles(previewVersion);
        }

        private void VerifyPreviewFiles(int version)
        {
            var candidates = _items
                .Where(x => x.HasPreview && !string.IsNullOrWhiteSpace(x.PreviewPath))
                .ToList();
            if (candidates.Count == 0)
            {
                return;
            }

            Task.Run(() =>
            {
                var missing = new List<FileBoxItem>();
                foreach (var item in candidates)
                {
                    if (version != _previewCheckVersion)
                    {
                        return;
                    }

                    if (!File.Exists(item.PreviewPath))
                    {
                        missing.Add(item);
                    }
                }

                if (missing.Count == 0)
                {
                    return;
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (version != _previewCheckVersion || !IsLoaded)
                        {
                            return;
                        }

                        foreach (var item in missing)
                        {
                            item.HasPreview = false;
                        }
                    }));
                }
                catch
                {
                    // The window may be closing while the check runs.
                }
            });
        }

        private void RebuildRows()
        {
            _rows.Clear();
            var perRow = Math.Max(1, _itemsPerRow);
            for (var start = 0; start < _items.Count; start += perRow)
            {
                var rowItems = new List<FileBoxItem>(Math.Min(perRow, _items.Count - start));
                for (var i = start; i < _items.Count && i < start + perRow; i++)
                {
                    rowItems.Add(_items[i]);
                }

                _rows.Add(new FileBoxRow(rowItems));
            }

            OnPropertyChanged(nameof(Rows));
            OnPropertyChanged(nameof(HasNoItems));
        }

        private int CalculateItemsPerRow()
        {
            var width = GridItemsList != null && GridItemsList.ActualWidth > 1
                ? GridItemsList.ActualWidth
                : Math.Max(320, ActualWidth > 0 ? ActualWidth - 300 : 760);
            var slot = Math.Max(1, CardSlotWidth);
            return Math.Max(1, (int)Math.Floor((width - 8) / slot));
        }

        private void GridItemsList_OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            var perRow = CalculateItemsPerRow();
            if (perRow == _itemsPerRow)
            {
                return;
            }

            _itemsPerRow = perRow;
            RebuildRows();
        }

        private static bool MatchesSearch(FileBoxItem item, string query)
        {
            return (item.DisplayName ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.OriginalName ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.Extension ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.TypeLabel ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.CategoryLabel ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.CategoryKey ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.ModeLabel ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                   (item.LinkedPath ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private void AddPaths(IEnumerable<string> paths, bool link)
        {
            if (SelectedBox == null)
            {
                StatusText = "请先新建或选择一个收纳盒。";
                return;
            }

            var list = paths?.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
            if (list == null || list.Count == 0) return;
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                var result = _viewModel.FileBoxService.AddFiles(SelectedBox, list, link);
                RefreshItems();
                SelectedBox.NotifyCountChanged();
                OnPropertyChanged(nameof(HeaderSubtitle));
                var message = (link ? "已链接 " : "已收纳 ") + result.Added.Count + " 个文件";
                if (result.Skipped.Count > 0) message += "，跳过 " + result.Skipped.Count + " 个重复文件";
                if (result.Errors.Count > 0) message += "；" + result.Errors[0];
                StatusText = message;
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        private void AddFilesOnClick(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "添加到收纳盒",
                Multiselect = true,
                Filter = "所有文件|*.*"
            };
            if (dialog.ShowDialog(this) == true)
            {
                AddPaths(dialog.FileNames, false);
            }
        }

        private void LinkFilesOnClick(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "链接到收纳盒",
                Multiselect = true,
                Filter = "所有文件|*.*"
            };
            if (dialog.ShowDialog(this) == true)
            {
                AddPaths(dialog.FileNames, true);
            }
        }

        private void SyncSourceOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedBox == null) return;
            if (string.IsNullOrWhiteSpace(SelectedBox.SourceFolder) && !ChooseSourceFolder())
            {
                return;
            }

            var result = _viewModel.FileBoxService.SyncSourceFolder(SelectedBox);
            RefreshItems();
            OnPropertyChanged(nameof(HeaderSubtitle));
            StatusText = result.Added.Count > 0
                ? "已从来源文件夹收纳 " + result.Added.Count + " 个新文件"
                : result.Errors.Count > 0 ? result.Errors[0] : "来源文件夹没有新文件";
        }

        private bool ChooseSourceFolder()
        {
            if (SelectedBox == null) return false;
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择来源文件夹",
                ShowNewFolderButton = false
            })
            {
                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                {
                    return false;
                }

                SelectedBox.SourceFolder = dialog.SelectedPath;
                OnPropertyChanged(nameof(HeaderSubtitle));
                _viewModel.SaveFileBoxes();
                return true;
            }
        }

        private void SetSourceOnClick(object sender, RoutedEventArgs e)
        {
            ChooseSourceFolder();
        }

        private void UndoOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedBox == null) return;
            var undone = _viewModel.FileBoxService.UndoLastAdd(SelectedBox);
            RefreshItems();
            OnPropertyChanged(nameof(HeaderSubtitle));
            StatusText = undone ? "已撤销上次添加" : "没有可撤销的添加操作";
        }

        private void AddBoxOnClick(object sender, RoutedEventArgs e)
        {
            var dialog = new ListEditDialog("新建收纳盒", "收纳盒 " + (Boxes.Count + 1), "#4C8DFF",
                name => ValidateBoxName(name), false)
            {
                Owner = this
            };
            if (dialog.ShowDialog() == true)
            {
                var box = new FileBox
                {
                    Name = dialog.ListName,
                    Color = dialog.SelectedColor
                };
                Boxes.Add(box);
                SelectedBox = box;
                _viewModel.SaveFileBoxes();
                StatusText = "已新建收纳盒：" + box.Name;
            }
        }

        private void OpenBoxFolderOnClick(object sender, RoutedEventArgs e)
        {
            OpenBoxFolder(SelectedBox);
        }

        private void OpenBoxFolderMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenBoxFolder((sender as FrameworkElement)?.DataContext as FileBox);
        }

        private void CopyBoxFolderPathMenuOnClick(object sender, RoutedEventArgs e)
        {
            var box = (sender as FrameworkElement)?.DataContext as FileBox;
            if (box == null) return;
            try
            {
                Clipboard.SetText(_viewModel.FileBoxService.GetBoxFolder(box));
                StatusText = "已复制收纳盒文件夹路径：" + box.Name;
            }
            catch
            {
                StatusText = "复制文件夹路径失败。";
            }
        }

        private async void OpenBoxFolder(FileBox box)
        {
            if (box == null)
            {
                StatusText = "请先选择一个收纳盒。";
                return;
            }

            StatusText = "正在打开收纳盒文件夹…";
            var folder = _viewModel.FileBoxService.GetBoxFolder(box);
            var opened = await Task.Run(() => _viewModel.FileBoxService.OpenBoxFolder(box));
            if (opened)
            {
                StatusText = "已打开收纳盒文件夹：" + box.Name;
                return;
            }

            var reason = _viewModel.FileBoxService.LastError;
            try
            {
                Clipboard.SetText(folder);
            }
            catch
            {
                // Clipboard may be busy; the folder view is still available.
            }
            FolderBrowserWindow.Show(folder, this);
            StatusText = string.IsNullOrWhiteSpace(reason)
                ? "资源管理器不可用，已打开内置文件夹视图（路径已复制）。"
                : reason + " 已打开内置文件夹视图（路径已复制）。";
        }

        private void EditBoxOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedBox == null) return;
            var box = SelectedBox;
            var dialog = new ListEditDialog("编辑收纳盒", box.Name, box.Color,
                name => ValidateBoxName(name, box), true)
            {
                Owner = this
            };
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            if (dialog.DeleteRequested)
            {
                DeleteBox(box);
                return;
            }

            box.Name = dialog.ListName;
            box.Color = dialog.SelectedColor;
            OnPropertyChanged(nameof(HeaderTitle));
            OnPropertyChanged(nameof(HeaderSubtitle));
            _viewModel.SaveFileBoxes();
        }

        private void DeleteBoxOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedBox != null) DeleteBox(SelectedBox);
        }

        private void DeleteBox(FileBox box)
        {
            if (box == null) return;
            var confirm = new ConfirmDialog("删除收纳盒", "只会删除收纳盒中的文件记录，不会删除原文件。", "删除", true, true)
            {
                Owner = this
            };
            if (confirm.ShowDialog() != true || !confirm.Confirmed) return;

            var index = Boxes.IndexOf(box);
            Boxes.Remove(box);
            SelectedBox = Boxes.Count == 0 ? null : Boxes[Math.Max(0, Math.Min(index, Boxes.Count - 1))];
            _viewModel.SaveFileBoxes();
            StatusText = "已删除收纳盒：" + box.Name;
        }

        private string ValidateBoxName(string name, FileBox except = null)
        {
            if (string.IsNullOrWhiteSpace(name)) return "名称不能为空。";
            if (Boxes.Any(x => !ReferenceEquals(x, except) &&
                               string.Equals(x.Name, name.Trim(), StringComparison.CurrentCultureIgnoreCase)))
            {
                return "已存在同名收纳盒。";
            }

            return string.Empty;
        }

        private void SortOnChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || SelectedBox == null) return;
            OnPropertyChanged(nameof(HeaderSubtitle));
            RefreshItems();
            _viewModel.SaveFileBoxes();
        }

        private void ToggleLayoutOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedBox == null) return;
            SelectedBox.IsListView = !SelectedBox.IsListView;
            OnPropertyChanged(nameof(IsGridView));
            OnPropertyChanged(nameof(IsListView));
            OnPropertyChanged(nameof(LayoutButtonText));
            _itemsPerRow = CalculateItemsPerRow();
            RebuildRows();
            _viewModel.SaveFileBoxes();
        }

        private void IconSmallOnClick(object sender, RoutedEventArgs e) => SetIconSize(60);
        private void IconMediumOnClick(object sender, RoutedEventArgs e) => SetIconSize(76);
        private void IconLargeOnClick(object sender, RoutedEventArgs e) => SetIconSize(96);

        private void SetIconSize(int size)
        {
            if (SelectedBox == null) return;
            SelectedBox.IconSize = size;
            OnPropertyChanged(nameof(IconCardWidth));
            OnPropertyChanged(nameof(IconCardHeight));
            OnPropertyChanged(nameof(CardSlotWidth));
            OnPropertyChanged(nameof(CardSlotHeight));
            var perRow = CalculateItemsPerRow();
            if (perRow != _itemsPerRow)
            {
                _itemsPerRow = perRow;
                RebuildRows();
            }
            _viewModel.SaveFileBoxes();
        }

        private void TutorialOnClick(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
            {
                TutorialWindow.Show(_viewModel, this);
            }
        }

        private void MergeSelectedOnClick(object sender, RoutedEventArgs e)
        {
            var selected = BoxList?.SelectedItems?.OfType<FileBox>().ToList() ?? new List<FileBox>();
            if (selected.Count < 2)
            {
                StatusText = "按住 Ctrl 或 Shift 选择至少两个收纳盒后再合并。";
                return;
            }

            var dialog = new TextPromptDialog("新建合并视图", "给合并后的视图起一个名字。",
                string.Join(" + ", selected.Select(x => x.Name)))
            {
                Owner = this
            };
            if (dialog.ShowDialog() != true) return;
            var host = new MergedHost { Name = dialog.Value };
            foreach (var box in selected) host.MemberBoxIds.Add(box.Id);
            _viewModel.MergedHosts.Add(host);
            _viewModel.SaveFileBoxes();
            MergedHostWindow.Show(_viewModel, host, this);
            StatusText = "已创建合并视图：" + host.Name;
        }

        private void OpenMergedHostOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is MergedHost host)
            {
                MergedHostWindow.Show(_viewModel, host, this);
            }
        }

        private void Item_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount >= 2 && (sender as FrameworkElement)?.DataContext is FileBoxItem item)
            {
                OpenItem(item);
                e.Handled = true;
            }
        }

        private void OpenItemOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is FileBoxItem item) OpenItem(item);
        }

        private void OpenItem(FileBoxItem item)
        {
            if (SelectedBox == null) return;
            var path = _viewModel.FileBoxService.GetFullPath(SelectedBox, item);
            if (item.IsScore)
            {
                OpenScore(item);
                return;
            }

            if (item.IsImage && File.Exists(path))
            {
                ImagePreviewWindow.Show(path, item.DisplayName, this);
                return;
            }

            if (!_viewModel.FileBoxService.Open(SelectedBox, item))
            {
                StatusText = "文件不存在或无法打开：" + item.DisplayName;
            }
        }

        private void OpenScore(FileBoxItem item)
        {
            if (SelectedBox == null || item == null)
            {
                return;
            }

            var path = _viewModel.FileBoxService.GetFullPath(SelectedBox, item);
            if (!File.Exists(path))
            {
                StatusText = "乐谱文件不存在：" + item.DisplayName;
                return;
            }

            if (_viewModel.FileBoxService.Open(SelectedBox, item))
            {
                return;
            }

            if (MuseScoreHelper.TryOpen(path, out var error))
            {
                StatusText = "已用 MuseScore 打开：" + item.DisplayName;
                return;
            }

            StatusText = string.IsNullOrWhiteSpace(error)
                ? "无法打开乐谱：" + item.DisplayName
                : error;
        }

        private void OpenScoreOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is FileBoxItem item)
            {
                OpenScore(item);
            }
        }

        private void PreviewScoreOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedBox == null ||
                !((sender as FrameworkElement)?.DataContext is FileBoxItem item))
            {
                return;
            }

            var path = _viewModel.FileBoxService.GetFullPath(SelectedBox, item);
            if (!item.IsScore || !File.Exists(path))
            {
                StatusText = "该文件不是可预览的乐谱。";
                return;
            }

            var info = ScorePreviewService.GetPreview(path, _viewModel.DataRoot);
            if (info == null || string.IsNullOrWhiteSpace(info.ThumbnailPath) ||
                !File.Exists(info.ThumbnailPath))
            {
                StatusText = "这个乐谱没有可用的缩略图，可直接用 MuseScore 打开。";
                return;
            }

            var hint = string.IsNullOrWhiteSpace(info.Summary) ? path : info.Summary + " · " + path;
            ImagePreviewWindow.ShowScore(info.ThumbnailPath, item.DisplayName, path, hint, this);
        }

        private void PreviewImageOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedBox == null ||
                !((sender as FrameworkElement)?.DataContext is FileBoxItem item))
            {
                return;
            }

            var path = _viewModel.FileBoxService.GetFullPath(SelectedBox, item);
            if (!item.IsImage || !File.Exists(path))
            {
                StatusText = "该文件不是可预览的图片。";
                return;
            }

            ImagePreviewWindow.Show(path, item.DisplayName, this);
        }

        private void RevealItemOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is FileBoxItem item && SelectedBox != null)
            {
                _viewModel.FileBoxService.Reveal(SelectedBox, item);
            }
        }

        private void RenameItemOnClick(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is FileBoxItem item)) return;
            var dialog = new TextPromptDialog("重命名显示名", "只修改收纳盒中的显示名，不改原文件名。", item.DisplayName)
            {
                Owner = this
            };
            if (dialog.ShowDialog() == true)
            {
                _viewModel.FileBoxService.RenameItem(item, dialog.Value);
                RefreshItems();
                StatusText = "已重命名为：" + dialog.Value;
            }
        }

        private async void AddItemToTaskOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedBox == null ||
                !((sender as FrameworkElement)?.DataContext is FileBoxItem item))
            {
                return;
            }

            if (item.IsDirectory)
            {
                StatusText = "文件夹暂不支持直接添加到任务附件。";
                return;
            }

            var path = _viewModel.FileBoxService.GetFullPath(SelectedBox, item);
            if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
            {
                StatusText = "文件不存在，无法添加到任务。";
                return;
            }

            var picker = new TaskPickerDialog(_viewModel.Tasks) { Owner = this };
            if (picker.ShowDialog() != true || picker.SelectedTask == null)
            {
                return;
            }

            var task = picker.SelectedTask;
            var before = task.Attachments.Count;
            await _viewModel.AttachDroppedFilesAsync(task, new[] { path });
            StatusText = task.Attachments.Count > before
                ? "已添加到任务附件：" + task.Title
                : "未能添加到任务附件。";
        }

        private void RemoveItemOnClick(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is FileBoxItem item) || SelectedBox == null) return;
            _viewModel.FileBoxService.RemoveItem(SelectedBox, item);
            RefreshItems();
            OnPropertyChanged(nameof(HeaderSubtitle));
            StatusText = "已从收纳盒移除：" + item.DisplayName;
        }

        private void Window_OnDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
            e.Handled = true;
        }

        private void Window_OnDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            {
                AddPaths(paths, false);
            }
        }

        private void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class FileBoxSortOption
    {
        public int Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class FileBoxCategoryOption
    {
        public string Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class FileBoxRow
    {
        public FileBoxRow(IList<FileBoxItem> items)
        {
            Items = items ?? new List<FileBoxItem>();
        }

        public IList<FileBoxItem> Items { get; }
    }
}
