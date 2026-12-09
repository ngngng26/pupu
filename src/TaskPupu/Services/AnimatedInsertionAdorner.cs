using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GongSolutions.Wpf.DragDrop;

namespace TaskPupu.Services
{
    /// <summary>
    /// Insertion feedback for the sortable lists. Keeps the library's insertion
    /// position, but draws a soft animated gap instead of a bare line.
    /// </summary>
    public sealed class AnimatedInsertionAdorner : DropTargetAdorner
    {
        private static readonly List<WeakReference<AnimatedInsertionAdorner>> Active =
            new List<WeakReference<AnimatedInsertionAdorner>>();

        private readonly FrameworkElement _target;
        private readonly Thickness _originalMargin;
        private bool? _appliedAfter;

        public AnimatedInsertionAdorner(UIElement adornedElement, IDropInfo dropInfo)
            : base(adornedElement, dropInfo)
        {
            ResetActive();
            IsHitTestVisible = false;
            SnapsToDevicePixels = true;

            _target = dropInfo?.VisualTargetItem as FrameworkElement;
            if (_target != null)
            {
                _originalMargin = _target.Margin;
                var after = dropInfo?.InsertPosition == RelativeInsertPosition.AfterTargetItem;
                _appliedAfter = after;
                ApplyMargin(after);
                Unloaded += (s, args) =>
                {
                    ResetMargin();
                    RemoveActive(this);
                };
            }

            Active.Add(new WeakReference<AnimatedInsertionAdorner>(this));
            Opacity = 0;
            if (SystemParameters.ClientAreaAnimation)
            {
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1,
                    new Duration(TimeSpan.FromMilliseconds(120)))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            }
            else
            {
                Opacity = 1;
            }
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            var info = DropInfo;
            if (info == null || AdornedElement == null)
            {
                return;
            }

            var width = Math.Max(1, AdornedElement.RenderSize.Width);
            var height = Math.Max(1, AdornedElement.RenderSize.Height);
            var after = info.InsertPosition == RelativeInsertPosition.AfterTargetItem;
            if (_target != null && _appliedAfter != after)
            {
                _appliedAfter = after;
                ApplyMargin(after);
            }

            var y = info.InsertPosition == RelativeInsertPosition.AfterTargetItem
                ? height
                : info.InsertPosition == RelativeInsertPosition.TargetItemCenter
                    ? height / 2
                    : 0;

            var accent = TryFindResource("AccentBrush") as Brush ?? Brushes.DodgerBlue;
            var soft = TryFindResource("AccentSoftBrush") as Brush ?? new SolidColorBrush(Color.FromArgb(60, 80, 150, 255));
            var gapHeight = 7.0;
            drawingContext.DrawRoundedRectangle(soft, null,
                new Rect(2, y - gapHeight / 2, width - 4, gapHeight), 3.5, 3.5);
            drawingContext.DrawLine(new Pen(accent, 1.4),
                new Point(3, y), new Point(width - 3, y));
        }

        public static void ResetActive()
        {
            var active = Active.ToArray();
            Active.Clear();
            foreach (var reference in active)
            {
                AnimatedInsertionAdorner adorner;
                if (reference.TryGetTarget(out adorner))
                {
                    adorner.Reset();
                }
            }
        }

        public void Reset()
        {
            BeginAnimation(OpacityProperty, null);
            ResetMargin();
        }

        private static void RemoveActive(AnimatedInsertionAdorner adorner)
        {
            for (var i = Active.Count - 1; i >= 0; i--)
            {
                AnimatedInsertionAdorner current;
                if (!Active[i].TryGetTarget(out current) || ReferenceEquals(current, adorner))
                {
                    Active.RemoveAt(i);
                }
            }
        }

        private void ApplyMargin(bool after)
        {
            if (_target == null)
            {
                return;
            }

            var gap = 7.0;
            var targetMargin = after
                ? new Thickness(_originalMargin.Left, _originalMargin.Top,
                    _originalMargin.Right, _originalMargin.Bottom + gap)
                : new Thickness(_originalMargin.Left, _originalMargin.Top + gap,
                    _originalMargin.Right, _originalMargin.Bottom);
            _target.BeginAnimation(FrameworkElement.MarginProperty,
                new ThicknessAnimation(_target.Margin, targetMargin,
                    new Duration(TimeSpan.FromMilliseconds(120)))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
        }

        private void ResetMargin()
        {
            if (_target == null)
            {
                return;
            }

            _target.BeginAnimation(FrameworkElement.MarginProperty, null);
            _target.Margin = _originalMargin;
        }
    }
}
