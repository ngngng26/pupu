using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TaskPupu.Services
{
    /// <summary>
    /// When one switch in a related group changes, briefly acknowledge the
    /// neighbouring switches without changing their actual state.
    /// </summary>
    public static class RelatedToggleFeedback
    {
        public static readonly DependencyProperty EnabledProperty =
            DependencyProperty.RegisterAttached(
                "Enabled",
                typeof(bool),
                typeof(RelatedToggleFeedback),
                new PropertyMetadata(false, OnEnabledChanged));

        public static bool GetEnabled(DependencyObject element)
        {
            return (bool)element.GetValue(EnabledProperty);
        }

        public static void SetEnabled(DependencyObject element, bool value)
        {
            element.SetValue(EnabledProperty, value);
        }

        private static void OnEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var root = d as FrameworkElement;
            if (root == null || !(bool)e.NewValue)
            {
                return;
            }

            if (root.IsLoaded)
            {
                Hook(root);
            }
            else
            {
                root.Loaded += (s, args) => Hook(root);
            }
        }

        private static void Hook(FrameworkElement root)
        {
            var boxes = new List<CheckBox>();
            FindCheckBoxes(root, boxes);
            foreach (var box in boxes)
            {
                box.Checked += (s, args) => PulseSiblings(root, box);
                box.Unchecked += (s, args) => PulseSiblings(root, box);
            }
        }

        private static async void PulseSiblings(FrameworkElement root, CheckBox source)
        {
            if (!SystemParameters.ClientAreaAnimation)
            {
                return;
            }

            var boxes = new List<CheckBox>();
            FindCheckBoxes(root, boxes);
            var index = 0;
            foreach (var box in boxes)
            {
                if (ReferenceEquals(box, source))
                {
                    continue;
                }

                if (index > 0)
                {
                    await Task.Delay(20);
                }

                Pulse(box);
                index++;
                if (index >= 8)
                {
                    break;
                }
            }
        }

        private static void Pulse(CheckBox box)
        {
            if (!(box.RenderTransform is ScaleTransform))
            {
                box.RenderTransformOrigin = new Point(0.5, 0.5);
                box.RenderTransform = new ScaleTransform(1, 1);
            }

            var scaleX = new DoubleAnimation(1, 1.035,
                new Duration(TimeSpan.FromMilliseconds(90)))
            {
                AutoReverse = true,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var scaleY = new DoubleAnimation(1, 1.035,
                new Duration(TimeSpan.FromMilliseconds(90)))
            {
                AutoReverse = true,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var transform = (ScaleTransform)box.RenderTransform;
            transform.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
            transform.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);

            box.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0.72,
                new Duration(TimeSpan.FromMilliseconds(90)))
            {
                AutoReverse = true,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        }

        private static void FindCheckBoxes(DependencyObject root, List<CheckBox> boxes)
        {
            if (root is CheckBox box)
            {
                boxes.Add(box);
                return;
            }

            if (root is Visual)
            {
                var count = VisualTreeHelper.GetChildrenCount(root);
                for (var i = 0; i < count; i++)
                {
                    FindCheckBoxes(VisualTreeHelper.GetChild(root, i), boxes);
                }
            }

            foreach (var child in LogicalTreeHelper.GetChildren(root))
            {
                if (child is DependencyObject dependencyObject)
                {
                    FindCheckBoxes(dependencyObject, boxes);
                }
            }
        }
    }
}
