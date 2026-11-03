using System;
using System.Collections.ObjectModel;
using System.Runtime.Serialization;
using TaskPupu.Core.Utilities;

namespace TaskPupu.Core.Models
{
    [DataContract]
    public sealed class FileBox : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _name = "新收纳盒";
        private string _color = "#4C8DFF";
        private bool _isPinned;
        private int _sortMode;
        private bool _isListView;
        private int _iconSize = 76;
        private string _sourceFolder = string.Empty;

        [DataMember(Order = 1)]
        public Guid Id
        {
            get => _id;
            set => SetField(ref _id, value == Guid.Empty ? Guid.NewGuid() : value);
        }

        [DataMember(Order = 2)]
        public string Name
        {
            get => _name;
            set => SetField(ref _name, string.IsNullOrWhiteSpace(value) ? "未命名收纳盒" : value.Trim());
        }

        [DataMember(Order = 3)]
        public string Color
        {
            get => _color;
            set => SetField(ref _color, string.IsNullOrWhiteSpace(value) ? "#4C8DFF" : value.Trim());
        }

        [DataMember(Order = 4)]
        public bool IsPinned
        {
            get => _isPinned;
            set => SetField(ref _isPinned, value);
        }

        /// <summary>0: manual, 1: name, 2: newest first, 3: size descending.</summary>
        [DataMember(Order = 5)]
        public int SortMode
        {
            get => _sortMode;
            set => SetField(ref _sortMode, value < 0 || value > 3 ? 0 : value);
        }

        [DataMember(Order = 6)]
        public bool IsListView
        {
            get => _isListView;
            set => SetField(ref _isListView, value);
        }

        [DataMember(Order = 7)]
        public int IconSize
        {
            get => _iconSize;
            set => SetField(ref _iconSize, Math.Max(56, Math.Min(128, value)));
        }

        [DataMember(Order = 8)]
        public string SourceFolder
        {
            get => _sourceFolder;
            set => SetField(ref _sourceFolder, (value ?? string.Empty).Trim());
        }

        [DataMember(Order = 9)]
        public ObservableCollection<FileBoxItem> Items { get; set; } =
            new ObservableCollection<FileBoxItem>();

        [IgnoreDataMember]
        public string CountLabel => Items == null || Items.Count == 0 ? "空收纳盒" : Items.Count + " 个文件";

        public void NotifyCountChanged()
        {
            OnPropertyChanged(nameof(CountLabel));
        }

        [IgnoreDataMember]
        public string SortLabel
        {
            get
            {
                switch (SortMode)
                {
                    case 1: return "名称";
                    case 2: return "时间";
                    case 3: return "大小";
                    default: return "手动";
                }
            }
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            _name = string.IsNullOrWhiteSpace(_name) ? "未命名收纳盒" : _name.Trim();
            _color = string.IsNullOrWhiteSpace(_color) ? "#4C8DFF" : _color.Trim();
            _sourceFolder = _sourceFolder ?? string.Empty;
            Items = Items ?? new ObservableCollection<FileBoxItem>();
            _iconSize = Math.Max(56, Math.Min(128, _iconSize));
        }

        public override string ToString() => Name;
    }

    [DataContract]
    public sealed class FileBoxItem : ObservableObject
    {
        private Guid _id = Guid.NewGuid();
        private string _displayName = string.Empty;
        private string _originalName = string.Empty;
        private string _relativePath = string.Empty;
        private string _linkedPath = string.Empty;
        private bool _isLinked;
        private bool _isDirectory;
        private long _sizeBytes;
        private DateTime _addedAt = DateTime.Now;
        private DateTime _modifiedAt = DateTime.Now;
        private string _extension = string.Empty;
        private string _previewPath = string.Empty;
        private bool _hasPreview;

        [DataMember(Order = 1)]
        public Guid Id
        {
            get => _id;
            set => SetField(ref _id, value == Guid.Empty ? Guid.NewGuid() : value);
        }

        /// <summary>User-facing alias; the physical name is never changed.</summary>
        [DataMember(Order = 2)]
        public string DisplayName
        {
            get => _displayName;
            set => SetField(ref _displayName, value ?? string.Empty);
        }

        [DataMember(Order = 3)]
        public string OriginalName
        {
            get => _originalName;
            set
            {
                if (SetField(ref _originalName, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(TypeLabel));
                    OnPropertyChanged(nameof(IsImage));
                    OnPropertyChanged(nameof(IsScore));
                    OnPropertyChanged(nameof(CategoryKey));
                    OnPropertyChanged(nameof(CategoryLabel));
                }
            }
        }

        [DataMember(Order = 4)]
        public string RelativePath
        {
            get => _relativePath;
            set => SetField(ref _relativePath, value ?? string.Empty);
        }

        [DataMember(Order = 5)]
        public string LinkedPath
        {
            get => _linkedPath;
            set => SetField(ref _linkedPath, value ?? string.Empty);
        }

        [DataMember(Order = 6)]
        public bool IsLinked
        {
            get => _isLinked;
            set
            {
                if (SetField(ref _isLinked, value))
                {
                    OnPropertyChanged(nameof(ModeLabel));
                }
            }
        }

        [DataMember(Order = 7)]
        public bool IsDirectory
        {
            get => _isDirectory;
            set
            {
                if (SetField(ref _isDirectory, value))
                {
                    OnPropertyChanged(nameof(TypeLabel));
                    OnPropertyChanged(nameof(IsImage));
                    OnPropertyChanged(nameof(IsScore));
                    OnPropertyChanged(nameof(CategoryKey));
                    OnPropertyChanged(nameof(CategoryLabel));
                }
            }
        }

        [DataMember(Order = 8)]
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

        [DataMember(Order = 9)]
        public DateTime AddedAt
        {
            get => _addedAt;
            set => SetField(ref _addedAt, value);
        }

        [DataMember(Order = 10)]
        public DateTime ModifiedAt
        {
            get => _modifiedAt;
            set => SetField(ref _modifiedAt, value);
        }

        [DataMember(Order = 11)]
        public string Extension
        {
            get => _extension;
            set
            {
                if (SetField(ref _extension, (value ?? string.Empty).Trim()))
                {
                    OnPropertyChanged(nameof(TypeLabel));
                    OnPropertyChanged(nameof(IsImage));
                    OnPropertyChanged(nameof(IsScore));
                    OnPropertyChanged(nameof(CategoryKey));
                    OnPropertyChanged(nameof(CategoryLabel));
                }
            }
        }

        [IgnoreDataMember]
        public string SizeLabel
        {
            get
            {
                if (IsDirectory) return "文件夹";
                var size = SizeBytes;
                if (size < 1024) return size + " B";
                if (size < 1024 * 1024) return (size / 1024.0).ToString("0.#") + " KB";
                if (size < 1024L * 1024 * 1024) return (size / 1024.0 / 1024).ToString("0.#") + " MB";
                return (size / 1024.0 / 1024 / 1024).ToString("0.#") + " GB";
            }
        }

        [IgnoreDataMember]
        public string TypeLabel
        {
            get
            {
                if (IsDirectory) return "文件夹";
                return string.IsNullOrWhiteSpace(Extension) ? "文件" : Extension.TrimStart('.').ToUpperInvariant();
            }
        }

        [IgnoreDataMember]
        public string ModeLabel => IsLinked ? "链接" : "已收纳";

        [IgnoreDataMember]
        public string CategoryKey
        {
            get
            {
                if (IsDirectory) return "folder";
                var extension = (string.IsNullOrWhiteSpace(Extension)
                        ? System.IO.Path.GetExtension(OriginalName)
                        : Extension) ?? string.Empty;
                switch (extension.TrimStart('.').ToLowerInvariant())
                {
                    case "png":
                    case "jpg":
                    case "jpeg":
                    case "gif":
                    case "bmp":
                    case "tif":
                    case "tiff":
                    case "webp":
                    case "svg":
                        return "image";
                    case "pdf":
                    case "doc":
                    case "docx":
                    case "xls":
                    case "xlsx":
                    case "ppt":
                    case "pptx":
                    case "txt":
                    case "md":
                    case "rtf":
                    case "csv":
                    case "odt":
                    case "ods":
                        return "document";
                    case "mscz":
                    case "mscx":
                    case "mxl":
                    case "musicxml":
                    case "mid":
                    case "midi":
                        return "score";
                    case "mp3":
                    case "wav":
                    case "flac":
                    case "aac":
                    case "m4a":
                    case "ogg":
                    case "wma":
                        return "audio";
                    case "mp4":
                    case "mov":
                    case "mkv":
                    case "avi":
                    case "wmv":
                    case "webm":
                    case "m4v":
                        return "video";
                    case "zip":
                    case "rar":
                    case "7z":
                    case "tar":
                    case "gz":
                    case "bz2":
                        return "archive";
                    default:
                        return "other";
                }
            }
        }

        [IgnoreDataMember]
        public string CategoryLabel
        {
            get
            {
                switch (CategoryKey)
                {
                    case "folder": return "文件夹";
                    case "image": return "图片";
                    case "document": return "文档";
                    case "audio": return "音频";
                    case "video": return "视频";
                    case "archive": return "压缩包";
                    case "score": return "乐谱";
                    default: return "其他";
                }
            }
        }

        [IgnoreDataMember]
        public bool IsImage
        {
            get
            {
                if (IsDirectory) return false;
                var extension = string.IsNullOrWhiteSpace(Extension)
                    ? System.IO.Path.GetExtension(OriginalName)
                    : Extension;
                switch ((extension ?? string.Empty).TrimStart('.').ToLowerInvariant())
                {
                    case "png":
                    case "jpg":
                    case "jpeg":
                    case "bmp":
                    case "gif":
                    case "tif":
                    case "tiff":
                        return true;
                    default:
                        return false;
                }
            }
        }

        [IgnoreDataMember]
        public bool IsScore => string.Equals(CategoryKey, "score", StringComparison.Ordinal);

        [IgnoreDataMember]
        public string PreviewPath
        {
            get => _previewPath;
            set => SetField(ref _previewPath, value ?? string.Empty);
        }

        [IgnoreDataMember]
        public bool HasPreview
        {
            get => _hasPreview;
            set => SetField(ref _hasPreview, value);
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            _displayName = _displayName ?? string.Empty;
            _originalName = _originalName ?? string.Empty;
            _relativePath = _relativePath ?? string.Empty;
            _linkedPath = _linkedPath ?? string.Empty;
            _extension = _extension ?? string.Empty;
        }
    }
}
