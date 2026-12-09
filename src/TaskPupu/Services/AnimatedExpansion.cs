using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TaskPupu.Services
{
    /// <summary>
    /// Height/opacity animation for disclosure sections. Bind IsExpanded instead
    /// of Visibility so opening and closing have a consistent 180ms motion.
    /// </summary>
    public static class AnimatedExpansion
    {
        private const double DurationMs = 180;
        private const double MaxAnimatedHeight = 1400;

        public static readonly DependencyProperty IsExpandedProperty =
            DependencyProperty.RegisterAttached(
                "IsExpanded",
                typeof(bool),
                typeof(AnimatedExpansion),
                new PropertyMetadata(true, OnIsExpandedChanged));

        public static bool GetIsExpanded(DependencyObject element)
        {
            return (bool)element.GetValue(IsExpandedProperty);
        }

        public static void SetIsExpanded(DependencyObject element, bool value)
        {
            element.SetValue(IsExpandedProperty, value);
        }

        private static void OnIsExpandedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var element = d as FrameworkElement;
            if (element == null)
            {
                return;
            }

            var expanded = (bool)e.NewValue;
            if (!element.IsLoaded || !SystemParameters.ClientAreaAnimation)
            {
                element.BeginAnimation(FrameworkElement.HeightProperty, null);
                element.BeginAnimation(UIElement.OpacityProperty, null);
                element.Height = double.NaN;
                element.Opacity = 1;
                element.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
                return;
            }

            Animate(element, expanded);
        }

        private static void Animate(FrameworkElement element, bool expanded)
        {
            element.BeginAnimation(FrameworkElement.HeightProperty, null);
            element.BeginAnimation(UIElement.OpacityProperty, null);

            if (expanded)
            {
                element.Visibility = Visibility.Visible;
                element.Height = double.NaN;
                element.Opacity = 0;
                element.UpdateLayout();

                var targetHeight = element.ActualHeight;
                if (targetHeight < 1)
                {
                    element.Measure(new Size(
                        Math.Max(1, element.ActualWidth > 1 ? element.ActualWidth : 640),
                        double.PositiveInfinity));
                    targetHeight = element.DesiredSize.Height;
                }

                if (targetHeight < 1 || targetHeight > MaxAnimatedHeight)
                {
                    element.Opacity = 1;
                    element.Height = double.NaN;
                    return;
                }

                element.Height = 0;
                var heightAnimation = new DoubleAnimation(0, targetHeight,
                    new Duration(TimeSpan.FromMilliseconds(DurationMs)))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                heightAnimation.Completed += (s, e) =>
                {
                    element.Height = double.NaN;
                    element.Opacity = 1;
                };
                element.BeginAnimation(FrameworkElement.HeightProperty, heightAnimation);
                element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1,
                    new Duration(TimeSpan.FromMilliseconds(DurationMs)))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            }
            else
            {
                var currentHeight = element.ActualHeight;
                if (currentHeight < 1)
                {
                    element.Visibility = Visibility.Collapsed;
                    element.Height = double.NaN;
                    element.Opacity = 1;
                    return;
                }

                var heightAnimation = new DoubleAnimation(currentHeight, 0,
                    new Duration(TimeSpan.FromMilliseconds(DurationMs)))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                heightAnimation.Completed += (s, e) =>
                {
                    element.Visibility = Visibility.Collapsed;
                    element.Height = double.NaN;
                    element.Opacity = 1;
                };
                element.BeginAnimation(FrameworkElement.HeightProperty, heightAnimation);
                element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0,
                    new Duration(TimeSpan.FromMilliseconds(DurationMs)))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            }
        }
    }
}
