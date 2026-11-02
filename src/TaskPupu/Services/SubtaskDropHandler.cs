using System.Collections;
using System.Windows;
using System.Windows.Controls;
using GongSolutions.Wpf.DragDrop;
using TaskPupu.Core.Models;
using TaskPupu.ViewModels;

namespace TaskPupu.Services
{
    public sealed class SubtaskDropHandler : IDropTarget
    {
        public static readonly SubtaskDropHandler Instance = new SubtaskDropHandler();

        public void DragEnter(IDropInfo dropInfo)
        {
        }

        public void DragLeave(IDropInfo dropInfo)
        {
        }

        public void DragOver(IDropInfo dropInfo)
        {
            var source = dropInfo?.Data as Subtask;
            if (source == null || !(dropInfo.TargetCollection is IList))
            {
                if (dropInfo != null)
                {
                    dropInfo.Effects = DragDropEffects.None;
                }

                return;
            }

            dropInfo.Effects = DragDropEffects.Move;
            dropInfo.DropTargetAdorner = typeof(DropTargetInsertionAdorner);
        }

        public void Drop(IDropInfo dropInfo)
        {
            if (!(dropInfo?.Data is Subtask source) || !(dropInfo.TargetCollection is IList targetCollection))
            {
                return;
            }

            var target = dropInfo.TargetItem as Subtask;
            if (ReferenceEquals(source, target))
            {
                return;
            }

            var sourceCollection = (dropInfo.DragInfo?.VisualSource as ItemsControl)?.ItemsSource as IList;
            if (sourceCollection != null)
            {
                sourceCollection.Remove(source);
            }
            else if (targetCollection.Contains(source))
            {
                targetCollection.Remove(source);
            }

            var index = target == null ? targetCollection.Count : targetCollection.IndexOf(target);
            if (index < 0)
            {
                index = targetCollection.Count;
            }

            targetCollection.Insert(index, source);
            var vm = Application.Current?.MainWindow?.DataContext as MainViewModel;
            vm?.NotifySubtaskOrderChanged();
        }

        public void DropHint(IDropHintInfo dropHintInfo)
        {
        }
    }
}
