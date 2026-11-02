using System;
using System.Collections;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using GongSolutions.Wpf.DragDrop;
using TaskPupu.Core.Models;
using TaskPupu.ViewModels;
using TaskPupu.Views;

namespace TaskPupu.Services
{
    public enum SidebarDragKind
    {
        Lists,
        UngroupList,
        Tags,
        Filters
    }

    public sealed class SidebarDropHandler : IDropTarget
    {
        private readonly SidebarDragKind _kind;

        public SidebarDropHandler(SidebarDragKind kind)
        {
            _kind = kind;
        }

        public void DragEnter(IDropInfo dropInfo)
        {
        }

        public void DragLeave(IDropInfo dropInfo)
        {
        }

        public void DragOver(IDropInfo dropInfo)
        {
            var data = FirstSource(dropInfo);
            if (data == null || !Matches(data))
            {
                dropInfo.Effects = DragDropEffects.None;
                return;
            }

            dropInfo.Effects = DragDropEffects.Move;
            dropInfo.DropTargetAdorner = typeof(DropTargetInsertionAdorner);
        }

        public void Drop(IDropInfo dropInfo)
        {
            var source = FirstSource(dropInfo);
            var vm = GetViewModel(dropInfo);
            if (source == null || vm == null)
            {
                return;
            }

            switch (_kind)
            {
                case SidebarDragKind.UngroupList:
                    var ungroupSource = source as TaskList;
                    if (ungroupSource != null && vm != null)
                    {
                        vm.RemoveListFromFolder(ungroupSource);
                        vm.ShowToast("已将「" + ungroupSource.Name + "」移出文件夹");
                    }
                    break;

                case SidebarDragKind.Lists:
                    var listSource = source as TaskList;
                    if (listSource != null &&
                        dropInfo.TargetGroup != null &&
                        dropInfo.TargetItem == null)
                    {
                        var folderName = dropInfo.TargetGroup.Name as string ?? string.Empty;
                        if (!string.Equals(listSource.FolderName ?? string.Empty, folderName,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.IsNullOrWhiteSpace(folderName))
                            {
                                vm.RemoveListFromFolder(listSource);
                                vm.ShowToast("已将「" + listSource.Name + "」移出文件夹");
                            }
                            else
                            {
                                vm.SetListFolder(listSource, folderName);
                                vm.ShowToast("已将「" + listSource.Name + "」移动到文件夹「" + folderName + "」");
                            }

                            break;
                        }
                    }

                    var listTarget = dropInfo.TargetItem as TaskList ??
                                     (dropInfo.VisualTargetItem as FrameworkElement)?.DataContext as TaskList ??
                                     FindTaskListAtDrop(dropInfo);
                    if (listSource != null && listTarget != null &&
                        !ReferenceEquals(listSource, listTarget))
                    {
                        // Dropping on the middle of another list creates a folder; dropping
                        // near an edge keeps the normal before/after reorder behavior.
                        var targetRow = dropInfo.VisualTargetItem as FrameworkElement;
                        var centerRatio = 0.5;
                        if (targetRow != null && targetRow.ActualHeight > 0)
                        {
                            var screenTop = targetRow.PointToScreen(new Point(0, 0)).Y;
                            centerRatio = (System.Windows.Forms.Cursor.Position.Y - screenTop) /
                                          targetRow.ActualHeight;
                        }
                        if (centerRatio >= 0.18 && centerRatio <= 0.82)
                        {
                            var dialog = new TextInputWindow(
                                "新建文件夹",
                                "文件夹名称",
                                listTarget.Name + " 文件夹")
                            {
                                Owner = Application.Current?.MainWindow
                            };
                            if (dialog.ShowDialog() == true)
                            {
                                vm.CreateListFolder(listSource, listTarget, dialog.Value);
                            }
                        }
                        else
                        {
                            vm.MoveList(listSource, listTarget);
                        }
                    }
                    break;

                case SidebarDragKind.Tags:
                    var tagSource = source as TagNavItem;
                    var tagTarget = dropInfo.TargetItem as TagNavItem;
                    if (tagSource != null && tagTarget != null)
                    {
                        vm.MoveTagBefore(tagSource.Name, tagTarget.Name);
                    }
                    break;

                case SidebarDragKind.Filters:
                    var filterSource = source as FilterNavItem;
                    var filterTarget = dropInfo.TargetItem as FilterNavItem;
                    if (filterSource != null && filterTarget != null)
                    {
                        vm.MoveFilterBefore(filterSource.Key, filterTarget.Key);
                    }
                    break;
            }
        }

        public void DropHint(IDropHintInfo dropHintInfo)
        {
        }

        private bool Matches(object source)
        {
            return (_kind == SidebarDragKind.Lists || _kind == SidebarDragKind.UngroupList) && source is TaskList ||
                   _kind == SidebarDragKind.Tags && source is TagNavItem ||
                   _kind == SidebarDragKind.Filters && source is FilterNavItem;
        }

        private static object FirstSource(IDropInfo dropInfo)
        {
            if (dropInfo?.Data is IEnumerable enumerable && !(dropInfo.Data is string))
            {
                return enumerable.Cast<object>().FirstOrDefault();
            }

            return dropInfo?.Data;
        }

        private static TaskList FindTaskListAtDrop(IDropInfo dropInfo)
        {
            if (!(dropInfo?.VisualTarget is UIElement target) || !target.IsVisible)
            {
                return null;
            }

            var hit = target.InputHitTest(Mouse.GetPosition(target)) as DependencyObject;
            while (hit != null)
            {
                if (hit is FrameworkElement element && element.DataContext is TaskList list)
                {
                    return list;
                }

                hit = System.Windows.Media.VisualTreeHelper.GetParent(hit);
            }

            return null;
        }

        private static MainViewModel GetViewModel(IDropInfo dropInfo)
        {
            if (dropInfo?.VisualTarget is FrameworkElement element)
            {
                if (element.DataContext is MainViewModel viewModel)
                {
                    return viewModel;
                }

                var parent = System.Windows.Media.VisualTreeHelper.GetParent(element);
                while (parent != null)
                {
                    if (parent is FrameworkElement parentElement &&
                        parentElement.DataContext is MainViewModel parentViewModel)
                    {
                        return parentViewModel;
                    }

                    parent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
                }
            }

            return Application.Current?.MainWindow?.DataContext as MainViewModel;
        }
    }
}
