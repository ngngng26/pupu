using System;
using System.Windows;
using GongSolutions.Wpf.DragDrop;
using GongDragDrop = GongSolutions.Wpf.DragDrop.DragDrop;

namespace TaskPupu.Services
{
    /// <summary>
    /// Keeps the grabbed point of a dragged card under the mouse. The library
    /// default anchors the preview at the card's bottom-left corner, which makes
    /// the card jump when the drag starts.
    /// </summary>
    public sealed class AnchorPreservingDragHandler : IDragSource
    {
        private readonly IDragSource _inner;

        public AnchorPreservingDragHandler(IDragSource inner)
        {
            _inner = inner ?? GongDragDrop.DefaultDragHandler;
        }

        public bool CanStartDrag(IDragInfo dragInfo)
        {
            ApplyAnchor(dragInfo);
            return _inner.CanStartDrag(dragInfo);
        }

        public void StartDrag(IDragInfo dragInfo)
        {
            ApplyAnchor(dragInfo);
            _inner.StartDrag(dragInfo);
        }

        public void Dropped(IDropInfo dropInfo)
        {
            _inner.Dropped(dropInfo);
        }

        public void DragDropOperationFinished(DragDropEffects operationResult, IDragInfo dragInfo)
        {
            _inner.DragDropOperationFinished(operationResult, dragInfo);
        }

        public void DragCancelled()
        {
            _inner.DragCancelled();
        }

        public bool TryCatchOccurredException(Exception exception)
        {
            return _inner.TryCatchOccurredException(exception);
        }

        private static void ApplyAnchor(IDragInfo dragInfo)
        {
            if (dragInfo == null)
            {
                return;
            }

            var source = dragInfo.VisualSource as FrameworkElement;
            var item = dragInfo.VisualSourceItem as FrameworkElement;
            if (source == null || item == null)
            {
                return;
            }

            var width = item.ActualWidth;
            var height = item.ActualHeight;
            if (width < 1 || height < 1)
            {
                return;
            }

            var click = dragInfo.PositionInDraggedItem;
            var anchor = new Point(
                Math.Max(0, Math.Min(1, click.X / width)),
                Math.Max(0, Math.Min(1, click.Y / height)));

            Apply(source, anchor);
            Apply(item, anchor);
        }

        private static void Apply(FrameworkElement element, Point anchor)
        {
            GongDragDrop.SetDragMouseAnchorPoint(element, anchor);
            GongDragDrop.SetDragAdornerTranslation(element, new Point(0, 0));
        }
    }

    public static class DragPreviewAlignment
    {
        private static bool _installed;

        public static void Install()
        {
            if (_installed)
            {
                return;
            }

            _installed = true;
            EventManager.RegisterClassHandler(
                typeof(FrameworkElement),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler(OnElementLoaded),
                true);
        }

        private static void OnElementLoaded(object sender, RoutedEventArgs e)
        {
            var frameworkElement = sender as FrameworkElement ?? e.OriginalSource as FrameworkElement;
            if (frameworkElement == null || !GongDragDrop.GetIsDragSource(frameworkElement))
            {
                return;
            }

            if (GongDragDrop.GetDragHandler(frameworkElement) is AnchorPreservingDragHandler)
            {
                return;
            }

            GongDragDrop.SetDragHandler(frameworkElement, new AnchorPreservingDragHandler(GongDragDrop.DefaultDragHandler));
        }
    }
}
