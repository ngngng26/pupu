using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TaskPupu.Core.Models;

namespace TaskPupu.Converters
{
    public sealed class BoolToVisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var flag = value is bool b && b;
            if (Invert) flag = !flag;
            return flag ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is Visibility visibility && visibility == Visibility.Visible;
        }
    }

    public sealed class InverseBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is bool b && !b;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is bool b && !b;
        }
    }

    public sealed class CountToVisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var count = 0;
            if (value is int i) count = i;
            else if (value != null && int.TryParse(value.ToString(), out var parsed)) count = parsed;
            var visible = count > 0;
            if (Invert) visible = !visible;
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class NullToVisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var visible = value != null;
            if (Invert) visible = !visible;
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class DueToneToBrushConverter : IValueConverter
    {
        public bool Soft { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var tone = value is DueTone dueTone ? dueTone : DueTone.None;
            string key;
            switch (tone)
            {
                case DueTone.Overdue:
                    key = Soft ? "DueOverdueSoftBrush" : "DueOverdueBrush";
                    break;
                case DueTone.Today:
                    key = Soft ? "DueTodaySoftBrush" : "DueTodayBrush";
                    break;
                case DueTone.Soon:
                    key = Soft ? "DueTodaySoftBrush" : "DueSoonBrush";
                    break;
                default:
                    key = Soft ? "ChipBrush" : "DueNormalBrush";
                    break;
            }

            return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class PriorityToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var priority = value is TaskPriority p ? p : TaskPriority.Normal;
            var key = priority == TaskPriority.High
                ? "DangerBrush"
                : priority == TaskPriority.Low
                    ? "TextMutedBrush"
                    : "SuccessBrush";
            return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class HexColorToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var text = value as string;
            if (string.IsNullOrWhiteSpace(text))
            {
                return Brushes.Gray;
            }

            try
            {
                var color = (Color)ColorConverter.ConvertFromString(text);
                return new SolidColorBrush(color);
            }
            catch
            {
                return Brushes.Gray;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class TagToBrushConverter : IValueConverter
    {
        private static readonly Brush[] Palette =
        {
            new SolidColorBrush(Color.FromRgb(0xE8, 0xA2, 0x3A)),
            new SolidColorBrush(Color.FromRgb(0x5B, 0x9C, 0xF0)),
            new SolidColorBrush(Color.FromRgb(0x5F, 0xAF, 0x87)),
            new SolidColorBrush(Color.FromRgb(0xB9, 0x8A, 0xD8)),
            new SolidColorBrush(Color.FromRgb(0xE8, 0x78, 0x78)),
            new SolidColorBrush(Color.FromRgb(0x6F, 0xB6, 0xC9))
        };

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var text = value as string ?? string.Empty;
            var hash = 17;
            foreach (var ch in text)
            {
                hash = unchecked(hash * 31 + ch);
            }

            var index = Math.Abs(hash) % Palette.Length;
            return Palette[index];
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class FileExtensionToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var text = (value as string ?? string.Empty).ToUpperInvariant();
            string key;
            switch (text)
            {
                case "PDF":
                    key = "DangerSoftBrush";
                    break;
                case "DOC":
                case "DOCX":
                    key = "DueTodaySoftBrush";
                    break;
                case "XLS":
                case "XLSX":
                case "CSV":
                    key = "SuccessSoftBrush";
                    break;
                case "PNG":
                case "JPG":
                case "JPEG":
                case "GIF":
                case "WEBP":
                case "SVG":
                    key = "AccentSoftBrush";
                    break;
                case "ZIP":
                case "RAR":
                case "7Z":
                    key = "ChipBrush";
                    break;
                default:
                    key = "ChipBrush";
                    break;
            }

            return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gainsboro;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class FileExtensionToGlyphConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var text = (value as string ?? string.Empty).ToUpperInvariant();
            switch (text)
            {
                case "PDF":
                case "DOC":
                case "DOCX":
                case "TXT":
                case "MD":
                    return "\uE8A5";
                case "XLS":
                case "XLSX":
                case "CSV":
                    return "\uE9F9";
                case "PNG":
                case "JPG":
                case "JPEG":
                case "GIF":
                case "WEBP":
                case "SVG":
                    return "\uEB9F";
                case "ZIP":
                case "RAR":
                case "7Z":
                    return "\uF012";
                default:
                    return "\uE7C3";
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class StringEmptyToVisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var visible = !string.IsNullOrWhiteSpace(value as string);
            if (Invert) visible = !visible;
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class TagToSoftBrushConverter : IValueConverter
    {
        private static readonly Color[] Palette =
        {
            Color.FromRgb(0xCF, 0xE1, 0xFA),
            Color.FromRgb(0xF6, 0xC9, 0xCB),
            Color.FromRgb(0xE8, 0xD4, 0xD8),
            Color.FromRgb(0xF7, 0xE7, 0xB4),
            Color.FromRgb(0xC9, 0xDF, 0xF7),
            Color.FromRgb(0xD7, 0xE8, 0xDB)
        };

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var text = value as string ?? string.Empty;
            var hash = 17;
            foreach (var ch in text)
            {
                hash = unchecked(hash * 31 + ch);
            }

            return new SolidColorBrush(Palette[Math.Abs(hash) % Palette.Length]);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class EqualityToBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class ImageThumbnailConverter : IValueConverter
    {
        public int DecodeWidth { get; set; } = 96;

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var path = value as string;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }

            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                if (DecodeWidth > 0)
                {
                    image.DecodePixelWidth = DecodeWidth;
                }

                image.UriSource = new Uri(Path.GetFullPath(path), UriKind.Absolute);
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch
            {
                return null;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class EnumToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
