using System;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TaskPupu.Services
{
    /// <summary>
    /// Small, layout-safe feedback for tag pills: expand on appearance and a
    /// short pulse on click. The transform is per element, never shared.
    /// </summary>
    public static class TagPillMotion
    {
        public static readonly DependencyProperty EnabledProperty =
            DependencyProperty.RegisterAttached(
                "Enabled",
                typeof(bool),
                typeof(TagPillMotion),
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
            var element = d as ButtonBase;
            if (element == null || !(bool)e.NewValue)
            {
                return;
            }

            element.Loaded += (s, args) =>
            {
                element.RenderTransformOrigin = new Point(0.5, 0.5);
                element.RenderTransform = new ScaleTransform(1, 1);
                element.LayoutTransform = new ScaleTransform(1, 1);
                if (!SystemParameters.ClientAreaAnimation)
                {
                    return;
                }

                element.Opacity = 0;
                element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1,
                    new Duration(TimeSpan.FromMilliseconds(140)))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
                AnimateLayoutScale(element, 0.92, 1, 150);
            };

            element.Click += (s, args) =>
            {
                if (!SystemParameters.ClientAreaAnimation)
                {
                    return;
                }

                AnimateScale(element, 1, 1.07, 80, true);
            };
        }

        private static void AnimateLayoutScale(FrameworkElement element, double from, double to,
            double durationMs)
        {
            var transform = element.LayoutTransform as ScaleTransform;
            if (transform == null)
            {
                return;
            }

            var xAnimation = new DoubleAnimation(from, to,
                new Duration(TimeSpan.FromMilliseconds(durationMs)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var yAnimation = new DoubleAnimation(from, to,
                new Duration(TimeSpan.FromMilliseconds(durationMs)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            transform.BeginAnimation(ScaleTransform.ScaleXProperty, xAnimation);
            transform.BeginAnimation(ScaleTransform.ScaleYProperty, yAnimation);
        }

        private static void AnimateScale(FrameworkElement element, double from, double to,
            double durationMs, bool autoReverse = false)
        {
            var transform = element.RenderTransform as ScaleTransform;
            if (transform == null)
            {
                return;
            }

            var xAnimation = new DoubleAnimation(from, to,
                new Duration(TimeSpan.FromMilliseconds(durationMs)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                AutoReverse = autoReverse
            };
            var yAnimation = new DoubleAnimation(from, to,
                new Duration(TimeSpan.FromMilliseconds(durationMs)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                AutoReverse = autoReverse
            };
            transform.BeginAnimation(ScaleTransform.ScaleXProperty, xAnimation);
            transform.BeginAnimation(ScaleTransform.ScaleYProperty, yAnimation);
        }
    }
}
