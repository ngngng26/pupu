using System;
using TaskPupu.Core.Models;

namespace TaskPupu.ViewModels
{
    public sealed class FileBoxSearchResult
    {
        public FileBox Box { get; set; }
        public FileBoxItem Item { get; set; }
        public string DisplayName => Item?.DisplayName ?? string.Empty;
        public string BoxName => Box?.Name ?? string.Empty;
        public string TypeLabel => Item?.TypeLabel ?? string.Empty;
        public string CategoryLabel => Item?.CategoryLabel ?? string.Empty;
        public string KindLabel
        {
            get
            {
                var category = CategoryLabel;
                var type = TypeLabel;
                if (string.IsNullOrWhiteSpace(type) ||
                    string.Equals(category, type, StringComparison.OrdinalIgnoreCase))
                {
                    return category;
                }

                return category + " · " + type;
            }
        }
        public string SizeLabel => Item?.SizeLabel ?? string.Empty;
        public string ModeLabel => Item?.ModeLabel ?? string.Empty;
    }
}
