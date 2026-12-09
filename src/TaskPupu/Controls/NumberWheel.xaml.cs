using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TaskPupu.Controls
{
    public partial class NumberWheel : UserControl
    {
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                "Value",
                typeof(int),
                typeof(NumberWheel),
                new FrameworkPropertyMetadata(0,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnValueChanged,
                    CoerceValue));

        public static readonly DependencyProperty MinimumProperty =
            DependencyProperty.Register(
                "Minimum",
                typeof(int),
                typeof(NumberWheel),
                new PropertyMetadata(1, OnRangeChanged));

        public static readonly DependencyProperty MaximumProperty =
            DependencyProperty.Register(
                "Maximum",
                typeof(int),
                typeof(NumberWheel),
                new PropertyMetadata(180, OnRangeChanged));

        public static readonly DependencyProperty StepProperty =
            DependencyProperty.Register(
                "Step",
                typeof(int),
                typeof(NumberWheel),
                new PropertyMetadata(1, OnRangeChanged));

        public NumberWheel()
        {
            InitializeComponent();
            Loaded += (s, e) => UpdateLabels();
        }

        public int Value
        {
            get => (int)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public int Minimum
        {
            get => (int)GetValue(MinimumProperty);
            set => SetValue(MinimumProperty, value);
        }

        public int Maximum
        {
            get => (int)GetValue(MaximumProperty);
            set => SetValue(MaximumProperty, value);
        }

        public int Step
        {
            get => (int)GetValue(StepProperty);
            set => SetValue(StepProperty, value);
        }

        private static object CoerceValue(DependencyObject d, object baseValue)
        {
            var wheel = d as NumberWheel;
            if (wheel == null)
            {
                return baseValue;
            }

            var min = wheel.Minimum;
            var max = Math.Max(min, wheel.Maximum);
            return Math.Max(min, Math.Min(max, (int)baseValue));
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as NumberWheel)?.UpdateLabels();
        }

        private static void OnRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var wheel = d as NumberWheel;
            if (wheel == null)
            {
                return;
            }

            wheel.CoerceValue(ValueProperty);
            wheel.UpdateLabels();
        }

        private void UpdateLabels()
        {
            if (ValueText == null)
            {
                return;
            }

            var value = Value;
            ValueText.Text = value.ToString();
            PreviousText.Text = value - Step >= Minimum ? (value - Step).ToString() : string.Empty;
            NextText.Text = value + Step <= Maximum ? (value + Step).ToString() : string.Empty;
        }

        private void Change(int direction)
        {
            var next = Value + (Step * direction);
            SetCurrentValue(ValueProperty, next);
        }

        private void Wheel_OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Delta == 0)
            {
                return;
            }

            Change(e.Delta > 0 ? 1 : -1);
            e.Handled = true;
        }

        private void Wheel_OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Right)
            {
                Change(1);
                e.Handled = true;
            }
            else if (e.Key == Key.Down || e.Key == Key.Left)
            {
                Change(-1);
                e.Handled = true;
            }
        }

        private void UpButton_OnClick(object sender, RoutedEventArgs e)
        {
            Change(1);
        }

        private void DownButton_OnClick(object sender, RoutedEventArgs e)
        {
            Change(-1);
        }
    }
}
