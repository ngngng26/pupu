using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TaskPupu.Core.Models;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class SearchPanel : UserControl
    {
        public SearchPanel()
        {
            InitializeComponent();
        }

        private MainViewModel ViewModel => DataContext as MainViewModel;

        private void OpenSearchListFilterMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenSearchFilterMenu(sender, "list");
        }

        private void OpenSearchTagFilterMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenSearchFilterMenu(sender, "tag");
        }

        private void OpenSearchTypeFilterMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenSearchFilterMenu(sender, "type");
        }

        private void OpenSearchFileTypeFilterMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenSearchFilterMenu(sender, "filetype");
        }

        private void OpenSearchStatusFilterMenuOnClick(object sender, RoutedEventArgs e)
        {
            OpenSearchFilterMenu(sender, "status");
        }

        private void FileResult_OnClick(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is FileBoxSearchResult result) ||
                ViewModel == null)
            {
                return;
            }

            FileBoxWindow.Show(ViewModel, Window.GetWindow(this), result.Box, result.Item);
        }

        private void OpenSearchFilterMenu(object sender, string kind)
        {
            var vm = ViewModel;
            if (vm == null || !(sender is Button button))
            {
                return;
            }

            IEnumerable<SearchFilterOption> options;
            string current;
            switch (kind)
            {
                case "list":
                    options = vm.SearchListOptions;
                    current = vm.SelectedSearchList;
                    break;
                case "tag":
                    options = vm.SearchTagOptions;
                    current = vm.SelectedSearchTag;
                    break;
                case "type":
                    options = vm.SearchTypeOptions;
                    current = vm.SelectedSearchType;
                    break;
                case "filetype":
                    options = vm.SearchFileTypeOptions;
                    current = vm.SelectedSearchFileType;
                    break;
                default:
                    options = vm.SearchStatusOptions;
                    current = vm.SelectedSearchStatus;
                    break;
            }

            var menu = new ContextMenu
            {
                PlacementTarget = button,
                Placement = PlacementMode.Bottom,
                MinWidth = Math.Max(140, button.ActualWidth > 0 ? button.ActualWidth : 140)
            };
            foreach (var option in options)
            {
                var item = new MenuItem
                {
                    Header = option.Label,
                    IsCheckable = true,
                    IsChecked = string.Equals(option.Value, current, StringComparison.OrdinalIgnoreCase)
                };
                var selected = option.Value;
                item.Click += (s, args) =>
                {
                    switch (kind)
                    {
                        case "list":
                            vm.SelectedSearchList = selected;
                            break;
                        case "tag":
                            vm.SelectedSearchTag = selected;
                            break;
                        case "type":
                            vm.SelectedSearchType = selected;
                            break;
                        case "filetype":
                            vm.SelectedSearchFileType = selected;
                            break;
                        default:
                            vm.SelectedSearchStatus = selected;
                            break;
                    }
                };
                menu.Items.Add(item);
            }

            button.ContextMenu = menu;
            menu.IsOpen = true;
        }

        private void NoteResult_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is NoteItem note && ViewModel != null)
            {
                EditorWindows.ShowNote(ViewModel, note);
                e.Handled = true;
            }
        }

        private void OpenSearchDatePickerOnClick(object sender, RoutedEventArgs e)        {
            var vm = ViewModel;
            if (vm == null)
            {
                return;
            }

            var picker = new DateTimePickerWindow(vm.Settings.QuickTimeRanges, null, string.Empty)
            {
                Owner = Window.GetWindow(this)
            };
            if (picker.ShowDialog() != true)
            {
                return;
            }

            if (picker.Cleared)
            {
                vm.ClearSearchDate();
            }
            else if (picker.Selection != null)
            {
                vm.SetSearchDateRange(
                    picker.Selection.Date,
                    picker.Selection.EndDate,
                    picker.Selection.AllDay);
            }
        }

        private void SaveSearchFilterOnClick(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null || !vm.IsSearchActive)
            {
                return;
            }

            var dialog = new FilterEditDialog(
                "保存搜索为过滤器",
                "搜索：" + vm.SearchText,
                vm.GetKnownTags(),
                null,
                false,
                name => vm.ValidateFilterName(name),
                false,
                vm.SearchText)
            {
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() == true)
            {
                vm.SaveCustomFilter(null, dialog.FilterName, dialog.SelectedTags, dialog.MatchAll,
                    dialog.FilterSearchText);
            }
        }
    }
}
