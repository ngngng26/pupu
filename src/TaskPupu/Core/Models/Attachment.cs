using System;
using System.IO;
using System.Runtime.Serialization;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class Attachment : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _originalName = string.Empty;
        private string _relativePath = string.Empty;
        private string _linkedPath = string.Empty;
        private AttachmentMode _mode = AttachmentMode.Copied;
        private long _sizeBytes;
        private DateTime _addedAt = DateTime.Now;
        private bool _isMissing;
        private bool _isChanged;
        private DateTime? _sourceModifiedAt;

        [DataMember(Order = 1)]
        public Guid Id
        {
            get => _id;
            set => SetField(ref _id, value == Guid.Empty ? Guid.NewGuid() : value);
        }

        [DataMember(Order = 2)]
        public string OriginalName
        {
            get => _originalName;
            set
            {
                if (SetField(ref _originalName, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(ExtensionLabel));
                }
            }
        }

        /// <summary>File name inside the managed task folder. Used only for copied files.</summary>
        [DataMember(Order = 3)]
        public string RelativePath
        {
            get => _relativePath;
            set
            {
                if (SetField(ref _relativePath, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(ExtensionLabel));
                }
            }
        }

        /// <summary>Absolute source path for linked files. Never copied or deleted by the app.</summary>
        [DataMember(Order = 4)]
        public string LinkedPath
        {
            get => _linkedPath;
            set
            {
                if (SetField(ref _linkedPath, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(ExtensionLabel));
                }
            }
        }

        [DataMember(Order = 5)]
        public AttachmentMode Mode
        {
            get => _mode;
            set
            {
                if (SetField(ref _mode, value))
                {
                    OnPropertyChanged(nameof(IsLinked));
                    OnPropertyChanged(nameof(IsCopied));
                    OnPropertyChanged(nameof(ModeLabel));
                    OnPropertyChanged(nameof(StatusLabel));
                }
            }
        }

        [DataMember(Order = 6)]
        public long SizeBytes
        {
            get => _sizeBytes;
            set
            {
                if (SetField(ref _sizeBytes, Math.Max(0, value)))
                {
                    OnPropertyChanged(nameof(SizeLabel));
                }
            }
        }

        [DataMember(Order = 7)]
        public DateTime AddedAt
        {
            get => _addedAt;
            set => SetField(ref _addedAt, value);
        }

        [DataMember(Order = 8)]
        public DateTime? SourceModifiedAt
        {
            get => _sourceModifiedAt;
            set => SetField(ref _sourceModifiedAt, value);
        }

        [IgnoreDataMember]
        public bool IsMissing
        {
            get => _isMissing;
            set
            {
                if (SetField(ref _isMissing, value))
                {
                    OnPropertyChanged(nameof(StatusLabel));
                    OnPropertyChanged(nameof(HasProblem));
                }
            }
        }

        [IgnoreDataMember]
        public bool IsChanged
        {
            get => _isChanged;
            set
            {
                if (SetField(ref _isChanged, value))
                {
                    OnPropertyChanged(nameof(StatusLabel));
                    OnPropertyChanged(nameof(HasUpdate));
                    OnPropertyChanged(nameof(StatusToolTip));
                }
            }
        }

        [IgnoreDataMember]
        public bool IsLinked => Mode == AttachmentMode.Linked;

        [IgnoreDataMember]
        public bool IsCopied => Mode == AttachmentMode.Copied;

        [IgnoreDataMember]
        public string ModeLabel => IsLinked ? "链接" : "资料库";

        [IgnoreDataMember]
        public string StatusLabel => IsMissing
            ? "文件缺失"
            : IsLinked && IsChanged
                ? "链接已更新"
                : ModeLabel;

        [IgnoreDataMember]
        public string StatusToolTip => IsMissing
            ? "链接的原文件已被移动或删除"
            : IsLinked && IsChanged
                ? "链接的外部文件在任务外发生了修改"
                : ModeLabel;

        [IgnoreDataMember]
        public bool HasProblem => IsMissing;

        [IgnoreDataMember]
        public bool HasUpdate => IsLinked && IsChanged && !IsMissing;

        [IgnoreDataMember]
        public string SizeLabel => FileSizeFormatter.Format(SizeBytes);

        [IgnoreDataMember]
        public string ExtensionLabel
        {
            get
            {
                var name = IsLinked ? LinkedPath : RelativePath;
                var extension = Path.GetExtension(string.IsNullOrWhiteSpace(name) ? OriginalName : name);
                if (string.IsNullOrEmpty(extension))
                {
                    return "文件";
                }

                extension = extension.TrimStart('.').ToUpperInvariant();
                return extension.Length > 5 ? extension.Substring(0, 5) : extension;
            }
        }

        public void NotifyThemeSensitiveChanged()
        {
            OnPropertyChanged(nameof(ExtensionLabel));
            OnPropertyChanged(nameof(SizeLabel));
            OnPropertyChanged(nameof(StatusLabel));
            OnPropertyChanged(nameof(StatusToolTip));
        }

        public override string ToString() => OriginalName;
    }

    public static class FileSizeFormatter
    {
        public static string Format(long bytes)
        {
            if (bytes < 1024)
            {
                return bytes + " B";
            }

            string[] units = { "KB", "MB", "GB", "TB" };
            double value = bytes;
            var unit = -1;
            do
            {
                value /= 1024d;
                unit++;
            }
            while (value >= 1024d && unit < units.Length - 1);

            return value >= 10d ? value.ToString("0") + " " + units[unit] : value.ToString("0.0") + " " + units[unit];
        }
    }
}
