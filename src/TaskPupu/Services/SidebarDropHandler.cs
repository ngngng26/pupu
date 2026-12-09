using System;
using System.Collections;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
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

    /// <summary>
    /// 侧边栏三组列表的拖放处理。
    ///
    /// 清单（Lists）同时承担两种语义：
    /// - 行中部（18%–82%）→ 新建文件夹；
    /// - 行上下边缘 → 上下排序（MoveList）；
    /// - 组标题 → 归入该文件夹，「未分组」标题 / 底部投放区 → 移出文件夹。
    ///
    /// 标签与过滤器只做上下排序。
    /// </summary>
    public sealed class SidebarDropHandler : IDropTarget
    {
        private const double MiddleZone = 0.18;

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
            AnimatedInsertionAdorner.ResetActive();
        }

        public void DragOver(IDropInfo dropInfo)
        {
            var data = FirstSource(dropInfo);
            if (data == null || !Matches(data))
            {
                dropInfo.Effects = DragDropEffects.None;
                return;
            }

            if (_kind == SidebarDragKind.Lists)
            {
                // 组标题：文件夹归属
                if (dropInfo.TargetGroup != null && dropInfo.TargetItem == null)
                {
                    dropInfo.Effects = DragDropEffects.Move;
                    dropInfo.DropTargetAdorner = DropTargetAdorners.Highlight;
                    return;
                }

                // 行中部：新建文件夹
                var row = dropInfo.TargetItem as TaskList;
                if (row != null && !ReferenceEquals(row, data) && IsInMiddleZone(dropInfo))
                {
                    dropInfo.Effects = DragDropEffects.Move;
                    dropInfo.DropTargetAdorner = DropTargetAdorners.Highlight;
                    return;
                }
            }

            // 其余情况：上下排序，用插入线指示落点
            dropInfo.Effects = DragDropEffects.Move;
            dropInfo.DropTargetAdorner = typeof(AnimatedInsertionAdorner);
        }

        public void Drop(IDropInfo dropInfo)
        {
            AnimatedInsertionAdorner.ResetActive();

            var source = FirstSource(dropInfo);
            var vm = GetViewModel(dropInfo);
            if (source == null || vm == null)
            {
                return;
            }

            var after = dropInfo.InsertPosition == RelativeInsertPosition.AfterTargetItem;

            switch (_kind)
            {
                case SidebarDragKind.UngroupList:
                    DropUngroup(source as TaskList, vm);
                    break;

                case SidebarDragKind.Lists:
                    DropList(source as TaskList, dropInfo, vm, after);
                    break;

                case SidebarDragKind.Tags:
                    DropTag(source as TagNavItem, dropInfo.TargetItem as TagNavItem, vm, after);
                    break;

                case SidebarDragKind.Filters:
                    DropFilter(source as FilterNavItem, dropInfo.TargetItem as FilterNavItem, vm, after);
                    break;
            }
        }

        public void DropHint(IDropHintInfo dropHintInfo)
        {
        }

        private static void DropUngroup(TaskList list, MainViewModel vm)
        {
            if (list == null || string.IsNullOrWhiteSpace(list.FolderName))
            {
                return;
            }

            vm.RemoveListFromFolder(list);
            vm.ShowToast("已将「" + list.Name + "」移出文件夹");
        }

        private static void DropList(TaskList list, IDropInfo dropInfo, MainViewModel vm, bool after)
        {
            if (list == null)
            {
                return;
            }

            // 1) 拖到组标题：归入文件夹 / 移出
            if (dropInfo.TargetGroup != null && dropInfo.TargetItem == null)
            {
                var folderName = dropInfo.TargetGroup.Name as string ?? string.Empty;
                if (string.Equals(list.FolderName ?? string.Empty, folderName, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (string.IsNullOrWhiteSpace(folderName))
                {
                    vm.RemoveListFromFolder(list);
                    vm.ShowToast("已将「" + list.Name + "」移出文件夹");
                }
                else
                {
                    vm.SetListFolder(list, folderName);
                    vm.ShowToast("已将「" + list.Name + "」移动到文件夹「" + folderName + "」");
                }

                return;
            }

            var target = dropInfo.TargetItem as TaskList
                         ?? (dropInfo.VisualTargetItem as FrameworkElement)?.DataContext as TaskList;
            if (target == null || ReferenceEquals(target, list))
            {
                return;
            }

            // 2) 行中部：新建文件夹
            if (IsInMiddleZone(dropInfo))
            {
                var dialog = new TextInputWindow(
                    "新建文件夹",
                    "文件夹名称",
                    target.Name + " 文件夹")
                {
                    Owner = Application.Current?.MainWindow
                };

                if (dialog.ShowDialog() == true)
                {
                    vm.CreateListFolder(list, target, dialog.Value);
                }

                return;
            }

            // 3) 行上下边缘：排序
            vm.MoveList(list, target, after);
        }

        private static void DropTag(TagNavItem source, TagNavItem target, MainViewModel vm, bool after)
        {
            if (source == null)
            {
                return;
            }

            if (target != null)
            {
                vm.MoveTagBefore(source.Name, target.Name, after);
            }
            else
            {
                vm.MoveTagToEnd(source.Name);
            }
        }

        private static void DropFilter(FilterNavItem source, FilterNavItem target, MainViewModel vm, bool after)
        {
            if (source == null)
            {
                return;
            }

            if (target != null)
            {
                vm.MoveFilterBefore(source.Key, target.Key, after);
            }
            else
            {
                vm.MoveFilterToEnd(source.Key);
            }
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

        /// <summary>鼠标是否落在该行的中部（上下各留 18% 边缘用于排序）。</summary>
        private static bool IsInMiddleZone(IDropInfo dropInfo)
        {
            var row = dropInfo?.VisualTargetItem as FrameworkElement;
            if (row == null || row.ActualHeight <= 0)
            {
                return true;
            }

            var screenTop = row.PointToScreen(new Point(0, 0)).Y;
            var ratio = (System.Windows.Forms.Cursor.Position.Y - screenTop) / row.ActualHeight;
            return ratio >= MiddleZone && ratio <= 1 - MiddleZone;
        }

        private static MainViewModel GetViewModel(IDropInfo dropInfo)
        {
            if (dropInfo?.VisualTarget is FrameworkElement element)
            {
                if (element.DataContext is MainViewModel viewModel)
                {
                    return viewModel;
                }

                var parent = VisualTreeHelper.GetParent(element);
                while (parent != null)
                {
                    if (parent is FrameworkElement parentElement &&
                        parentElement.DataContext is MainViewModel parentViewModel)
                    {
                        return parentViewModel;
                    }

                    parent = VisualTreeHelper.GetParent(parent);
                }
            }

            return Application.Current?.MainWindow?.DataContext as MainViewModel;
        }
    }
}
