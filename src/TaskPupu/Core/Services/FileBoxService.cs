using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    public sealed class FileBoxOperationResult
    {
        public List<FileBoxItem> Added { get; } = new List<FileBoxItem>();
        public List<string> Skipped { get; } = new List<string>();
        public List<string> Errors { get; } = new List<string>();
        public bool HasErrors => Errors.Count > 0;
    }

    public sealed class FileBoxItemsAddedEventArgs : EventArgs
    {
        public FileBoxItemsAddedEventArgs(FileBox box, IReadOnlyList<FileBoxItem> items)
        {
            Box = box;
            Items = items;
        }

        public FileBox Box { get; }
        public IReadOnlyList<FileBoxItem> Items { get; }
    }

    /// <summary>
    /// Managed storage for the Pogget-style file boxes. Copied files live under
    /// DataRoot/boxes/{boxId}; linked files stay at their original path.
    /// </summary>
    public sealed class FileBoxService
    {
        private readonly AppPaths _paths;
        private readonly Action _changed;
        private readonly Dictionary<Guid, Stack<List<FileBoxItem>>> _undoBatches =
            new Dictionary<Guid, Stack<List<FileBoxItem>>>();

        public event EventHandler<FileBoxItemsAddedEventArgs> ItemsAdded;

        public FileBoxService(AppPaths paths, Action changed = null)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _changed = changed;
        }

        public string BoxRoot => Path.Combine(_paths.DataRoot, "boxes");

        public string GetBoxFolder(FileBox box)
        {
            if (box == null) return string.Empty;
            return Path.Combine(BoxRoot, box.Id.ToString("N"));
        }

        public string GetFullPath(FileBox box, FileBoxItem item)
        {
            if (box == null || item == null) return string.Empty;
            if (!string.IsNullOrWhiteSpace(item.LinkedPath))
            {
                return item.LinkedPath;
            }

            return string.IsNullOrWhiteSpace(item.RelativePath)
                ? string.Empty
                : Path.Combine(GetBoxFolder(box), item.RelativePath);
        }

        public FileBoxOperationResult AddFiles(FileBox box, IEnumerable<string> paths, bool link,
            bool skipDuplicates = true)
        {
            var result = new FileBoxOperationResult();
            if (box == null || paths == null)
            {
                return result;
            }

            var folder = GetBoxFolder(box);
            Directory.CreateDirectory(folder);
            var batch = new List<FileBoxItem>();
            foreach (var raw in paths)
            {
                var path = (raw ?? string.Empty).Trim();
                if (path.Length == 0)
                {
                    continue;
                }

                var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar));
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = Directory.Exists(path) ? "文件夹" : "文件";
                }

                try
                {
                    var isDirectory = Directory.Exists(path);
                    if (!isDirectory && !File.Exists(path))
                    {
                        result.Errors.Add("找不到文件：" + path);
                        continue;
                    }

                    var size = isDirectory ? DirectorySize(path) : new FileInfo(path).Length;
                    if (skipDuplicates && Contains(box, path, name, size, isDirectory))
                    {
                        result.Skipped.Add(name);
                        continue;
                    }

                    var item = new FileBoxItem
                    {
                        OriginalName = name,
                        DisplayName = name,
                        IsDirectory = isDirectory,
                        IsLinked = link,
                        SizeBytes = size,
                        AddedAt = DateTime.Now,
                        ModifiedAt = isDirectory ? Directory.GetLastWriteTime(path) : File.GetLastWriteTime(path),
                        Extension = isDirectory ? string.Empty : Path.GetExtension(name)
                    };

                    if (link)
                    {
                        item.LinkedPath = path;
                    }
                    else
                    {
                        var relative = UniqueRelativeName(folder, name);
                        var destination = Path.Combine(folder, relative);
                        if (isDirectory)
                        {
                            CopyDirectory(path, destination);
                        }
                        else
                        {
                            File.Copy(path, destination, false);
                        }

                        item.RelativePath = relative;
                        item.SizeBytes = isDirectory ? DirectorySize(destination) : new FileInfo(destination).Length;
                    }

                    box.Items.Add(item);
                    batch.Add(item);
                    result.Added.Add(item);
                }
                catch (Exception ex)
                {
                    result.Errors.Add(name + "：" + ex.Message);
                }
            }

            if (batch.Count > 0)
            {
                if (!_undoBatches.TryGetValue(box.Id, out var stack))
                {
                    stack = new Stack<List<FileBoxItem>>();
                    _undoBatches[box.Id] = stack;
                }

                stack.Push(batch);
                box.NotifyCountChanged();
                ItemsAdded?.Invoke(this, new FileBoxItemsAddedEventArgs(box, batch));
                _changed?.Invoke();
            }

            return result;
        }

        public FileBoxOperationResult SyncSourceFolder(FileBox box)
        {
            var result = new FileBoxOperationResult();
            if (box == null || string.IsNullOrWhiteSpace(box.SourceFolder))
            {
                result.Errors.Add("还没有设置来源文件夹。");
                return result;
            }

            if (!Directory.Exists(box.SourceFolder))
            {
                result.Errors.Add("来源文件夹不存在：" + box.SourceFolder);
                return result;
            }

            try
            {
                var paths = Directory.EnumerateFiles(box.SourceFolder).ToList();
                paths.AddRange(Directory.EnumerateDirectories(box.SourceFolder));
                return AddFiles(box, paths, false, true);
            }
            catch (Exception ex)
            {
                result.Errors.Add(ex.Message);
                return result;
            }
        }

        public bool UndoLastAdd(FileBox box)
        {
            if (box == null || !_undoBatches.TryGetValue(box.Id, out var stack) || stack.Count == 0)
            {
                return false;
            }

            var batch = stack.Pop();
            foreach (var item in batch)
            {
                box.Items.Remove(item);
                var path = GetFullPath(box, item);
                try
                {
                    if (!item.IsLinked && !string.IsNullOrWhiteSpace(path))
                    {
                        if (item.IsDirectory && Directory.Exists(path))
                        {
                            Directory.Delete(path, true);
                        }
                        else if (File.Exists(path))
                        {
                            File.Delete(path);
                        }
                    }
                }
                catch
                {
                    // The reference is already gone; keep the undo operation non-destructive.
                }
            }

            box.NotifyCountChanged();
            _changed?.Invoke();
            return true;
        }

        public void RemoveItem(FileBox box, FileBoxItem item)
        {
            if (box == null || item == null) return;
            box.Items.Remove(item);
            box.NotifyCountChanged();
            _changed?.Invoke();
        }

        public void RenameItem(FileBoxItem item, string name)
        {
            if (item == null) return;
            item.DisplayName = (name ?? string.Empty).Trim();
            _changed?.Invoke();
        }

        public bool Open(FileBox box, FileBoxItem item)
        {
            var path = GetFullPath(box, item);
            if (string.IsNullOrWhiteSpace(path) || (!File.Exists(path) && !Directory.Exists(path)))
            {
                return false;
            }

            return item.IsDirectory
                ? ShellFileHelper.OpenFolder(path)
                : ShellFileHelper.OpenFile(path);
        }

        public bool Reveal(FileBox box, FileBoxItem item)
        {
            var path = GetFullPath(box, item);
            return !string.IsNullOrWhiteSpace(path) && ShellFileHelper.RevealInFolder(path);
        }

        public string LastError { get; private set; } = string.Empty;

        public bool OpenBoxFolder(FileBox box)
        {
            if (box == null)
            {
                return false;
            }

            var folder = GetBoxFolder(box);
            if (string.IsNullOrWhiteSpace(folder))
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(folder);
                var success = false;
                var thread = new Thread(() =>
                {
                    success = ShellFileHelper.OpenFolderByShell(folder);
                })
                {
                    IsBackground = true,
                    Name = "TaskPupu-OpenFileBoxFolder"
                };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                if (thread.Join(5000) && success)
                {
                    LastError = string.Empty;
                    return true;
                }

                LastError = "资源管理器没有响应，文件夹路径已准备好。";
                return false;
            }
            catch (Exception ex)
            {
                LastError = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }

        public long GetBoxSize(FileBox box)
        {
            return box?.Items?.Sum(x => x.SizeBytes) ?? 0;
        }

        public IEnumerable<FileBoxItem> SortItems(FileBox box)
        {
            if (box?.Items == null) return Enumerable.Empty<FileBoxItem>();
            switch (box.SortMode)
            {
                case 1:
                    return box.Items.OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase);
                case 2:
                    return box.Items.OrderByDescending(x => x.AddedAt);
                case 3:
                    return box.Items.OrderByDescending(x => x.SizeBytes);
                default:
                    return box.Items;
            }
        }

        private static bool Contains(FileBox box, string path, string name, long size, bool isDirectory)
        {
            foreach (var item in box.Items)
            {
                if (item.IsLinked && !string.IsNullOrWhiteSpace(item.LinkedPath) &&
                    string.Equals(item.LinkedPath, path, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (string.Equals(item.OriginalName, name, StringComparison.CurrentCultureIgnoreCase) &&
                    item.IsDirectory == isDirectory &&
                    item.SizeBytes == size)
                {
                    return true;
                }
            }

            return false;
        }

        private static string UniqueRelativeName(string folder, string name)
        {
            var candidate = name;
            if (!File.Exists(Path.Combine(folder, candidate)) &&
                !Directory.Exists(Path.Combine(folder, candidate)))
            {
                return candidate;
            }

            var stem = Path.GetFileNameWithoutExtension(name);
            var extension = Path.GetExtension(name);
            for (var index = 2; index < 10000; index++)
            {
                candidate = stem + " (" + index + ")" + extension;
                if (!File.Exists(Path.Combine(folder, candidate)) &&
                    !Directory.Exists(Path.Combine(folder, candidate)))
                {
                    return candidate;
                }
            }

            return Guid.NewGuid().ToString("N") + extension;
        }

        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), false);
            }

            foreach (var directory in Directory.GetDirectories(source))
            {
                CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
            }
        }

        private static long DirectorySize(string path)
        {
            try
            {
                return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                    .Sum(x => new FileInfo(x).Length);
            }
            catch
            {
                return 0;
            }
        }
    }
}
