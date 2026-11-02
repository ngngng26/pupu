using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    public sealed class FileCopyProgress
    {
        public int FileIndex { get; set; }
        public int FileCount { get; set; }
        public string FileName { get; set; }
        public long BytesCopied { get; set; }
        public long TotalBytes { get; set; }
        public int Percent { get; set; }
        public string Message { get; set; }
    }

    public sealed class AttachmentOperationResult
    {
        public List<Attachment> Added { get; } = new List<Attachment>();
        public List<string> Errors { get; } = new List<string>();
        public List<string> Skipped { get; } = new List<string>();
        public bool Canceled { get; set; }
        public bool HasErrors => Errors.Count > 0;
    }

    public sealed class OrphanFile
    {
        public string FullPath { get; set; }
        public long SizeBytes { get; set; }
        public Guid? TaskId { get; set; }
        public string Name => Path.GetFileName(FullPath);
    }

    public sealed class CleanupResult
    {
        public int Deleted { get; set; }
        public int Failed { get; set; }
        public long BytesFreed { get; set; }
        public List<string> Errors { get; } = new List<string>();
    }

    public sealed class AttachmentService
    {
        private const int BufferSize = 128 * 1024;
        private readonly AppPaths _paths;
        private readonly AppLogger _logger;
        private readonly Action<string> _recycleFile;

        public AttachmentService(AppPaths paths, AppLogger logger = null, Action<string> recycleFile = null)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _logger = logger;
            _recycleFile = recycleFile ?? RecycleWithShell;
            _paths.EnsureDirectories();
        }

        public string GetTaskFolder(Guid taskId)
        {
            return Path.Combine(_paths.FilesRoot, taskId.ToString("N"));
        }

        public string EnsureTaskFolder(Guid taskId)
        {
            var folder = GetTaskFolder(taskId);
            try
            {
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new UnauthorizedAccessException("无法创建或访问任务文件夹：" + folder, ex);
            }

            return folder;
        }

        public string GetFullPath(TaskItem task, Attachment attachment)
        {
            if (task == null || attachment == null)
            {
                return null;
            }

            if (attachment.Mode == AttachmentMode.Linked)
            {
                return string.IsNullOrWhiteSpace(attachment.LinkedPath) ? null : attachment.LinkedPath;
            }

            if (string.IsNullOrWhiteSpace(attachment.RelativePath))
            {
                return null;
            }

            var folder = GetTaskFolder(task.Id);
            var combined = Path.GetFullPath(Path.Combine(folder, attachment.RelativePath));
            return IsUnderRoot(folder, combined) ? combined : null;
        }

        public async Task<AttachmentOperationResult> AddFilesAsync(
            TaskItem task,
            IReadOnlyList<string> sourcePaths,
            AttachmentMode mode,
            IProgress<FileCopyProgress> progress = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (task == null)
            {
                throw new ArgumentNullException(nameof(task));
            }

            var paths = (sourcePaths ?? Array.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var result = new AttachmentOperationResult();
            if (paths.Count == 0)
            {
                return result;
            }

            if (mode == AttachmentMode.Linked)
            {
                AddLinkedFiles(task, paths, result);
                return result;
            }

            var pending = await Task.Run(
                () => CopyFiles(task, paths, progress, cancellationToken),
                cancellationToken).ConfigureAwait(true);

            result.Canceled = pending.Canceled;
            result.Errors.AddRange(pending.Errors);
            result.Skipped.AddRange(pending.Skipped);
            foreach (var attachment in pending.Added)
            {
                task.Attachments.Add(attachment);
                result.Added.Add(attachment);
            }

            if (result.Added.Count > 0)
            {
                task.Touch();
            }

            return result;
        }

        public void RefreshTaskFiles(TaskItem task, bool addUntracked)
        {
            if (task == null)
            {
                return;
            }

            foreach (var attachment in task.Attachments)
            {
                UpdateAttachmentStatus(task, attachment);
            }

            if (!addUntracked)
            {
                return;
            }

            var folder = GetTaskFolder(task.Id);
            if (!Directory.Exists(folder))
            {
                return;
            }

            var tracked = new HashSet<string>(
                task.Attachments
                    .Where(x => x.Mode == AttachmentMode.Copied && !string.IsNullOrWhiteSpace(x.RelativePath))
                    .Select(x => x.RelativePath),
                StringComparer.OrdinalIgnoreCase);

            foreach (var file in Directory.GetFiles(folder).OrderBy(Path.GetFileName, StringComparer.CurrentCultureIgnoreCase))
            {
                var name = Path.GetFileName(file);
                if (name.StartsWith(".part-", StringComparison.OrdinalIgnoreCase) || tracked.Contains(name))
                {
                    continue;
                }

                var info = new FileInfo(file);
                var attachment = new Attachment
                {
                    OriginalName = name,
                    RelativePath = name,
                    Mode = AttachmentMode.Copied,
                    SizeBytes = info.Length,
                    AddedAt = DateTime.Now,
                    IsMissing = false
                };
                task.Attachments.Add(attachment);
                tracked.Add(name);
            }

            task.Touch();
        }

        public void UpdateAttachmentStatus(TaskItem task, Attachment attachment)
        {
            if (task == null || attachment == null)
            {
                return;
            }

            var path = GetFullPath(task, attachment);
            try
            {
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                {
                    var info = new FileInfo(path);
                    var length = info.Length;
                    var modified = info.LastWriteTimeUtc;
                    if (attachment.Mode == AttachmentMode.Linked)
                    {
                        var changed = attachment.SourceModifiedAt.HasValue &&
                                      (attachment.SourceModifiedAt.Value != modified ||
                                       attachment.SizeBytes != length);
                        attachment.SourceModifiedAt = modified;
                        if (changed)
                        {
                            attachment.IsChanged = true;
                        }
                    }
                    else
                    {
                        attachment.IsChanged = false;
                    }

                    attachment.IsMissing = false;
                    if (attachment.SizeBytes != length)
                    {
                        attachment.SizeBytes = length;
                    }
                }
                else
                {
                    attachment.IsMissing = true;
                }
            }
            catch
            {
                attachment.IsMissing = true;
            }
        }

        public async Task RelocateAsync(TaskItem task, Attachment attachment, string newPath)
        {
            if (task == null || attachment == null || string.IsNullOrWhiteSpace(newPath) || !File.Exists(newPath))
            {
                throw new FileNotFoundException("要关联的文件不存在。", newPath);
            }

            var fullPath = Path.GetFullPath(newPath);
            var info = new FileInfo(fullPath);
            if (attachment.Mode == AttachmentMode.Linked)
            {
                attachment.LinkedPath = fullPath;
                attachment.OriginalName = Path.GetFileName(fullPath);
                attachment.SizeBytes = info.Length;
                attachment.SourceModifiedAt = info.LastWriteTimeUtc;
                attachment.IsChanged = false;
                attachment.IsMissing = false;
                task.Touch();
                return;
            }

            var folder = EnsureTaskFolder(task.Id);
            var sourceInFolder = IsUnderRoot(folder, fullPath);
            var destinationName = sourceInFolder
                ? Path.GetFileName(fullPath)
                : GetUniqueFileName(folder, Path.GetFileName(fullPath));

            if (!sourceInFolder)
            {
                await Task.Run(() => CopyFileWithProgress(fullPath, Path.Combine(folder, destinationName), null, CancellationToken.None));
            }

            attachment.RelativePath = destinationName;
            attachment.OriginalName = Path.GetFileName(fullPath);
            attachment.SizeBytes = info.Length;
            attachment.IsMissing = false;
            task.Touch();
        }

        public void OpenAttachment(TaskItem task, Attachment attachment)
        {
            var path = GetFullPath(task, attachment);
            EnsureExistingFile(path, attachment.OriginalName);

            if (!ShellFileHelper.OpenFile(path))
            {
                throw new UnauthorizedAccessException("无法打开文件：" + path);
            }
        }

        public void RevealAttachment(TaskItem task, Attachment attachment)
        {
            var path = GetFullPath(task, attachment);
            EnsureExistingFile(path, attachment.OriginalName);

            if (!ShellFileHelper.RevealInFolder(path))
            {
                throw new UnauthorizedAccessException("无法打开文件所在文件夹：" + path);
            }
        }

        public string OpenTaskFolder(Guid taskId)
        {
            var folder = EnsureTaskFolder(taskId);
            OpenFolder(folder);
            return folder;
        }

        private static void EnsureExistingFile(string path, string displayName)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new FileNotFoundException("文件不存在或已被移动。", displayName);
            }

            try
            {
                if (File.Exists(path))
                {
                    return;
                }

                // File.Exists returns false for an inaccessible file. Reading
                // attributes distinguishes "missing" from "access denied".
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.Directory) != 0)
                {
                    throw new FileNotFoundException("路径不是文件。", path);
                }

                throw new FileNotFoundException("文件不存在或已被移动。", path);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new UnauthorizedAccessException("拒绝访问文件：" + path, ex);
            }
        }

        public static void OpenFolder(string folder)
        {
            var normalized = ShellFileHelper.Normalize(folder);
            if (normalized == null || !Directory.Exists(normalized))
            {
                throw new DirectoryNotFoundException("文件夹不存在或已被移动：" + folder);
            }

            if (!ShellFileHelper.OpenFolder(normalized))
            {
                throw new UnauthorizedAccessException("无法打开文件夹：" + normalized);
            }
        }

        public void RemoveReference(TaskItem task, Attachment attachment)
        {
            if (task == null || attachment == null)
            {
                return;
            }

            task.Attachments.Remove(attachment);
            task.Touch();
        }

        public IReadOnlyList<OrphanFile> FindOrphans(IEnumerable<TaskItem> tasks)
        {
            var result = new List<OrphanFile>();
            if (!Directory.Exists(_paths.FilesRoot))
            {
                return result;
            }

            var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var task in tasks ?? Enumerable.Empty<TaskItem>())
            {
                foreach (var attachment in task.Attachments.Where(x => x.Mode == AttachmentMode.Copied))
                {
                    var path = GetFullPath(task, attachment);
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        referenced.Add(path);
                    }
                }
            }

            foreach (var file in Directory.GetFiles(_paths.FilesRoot, "*", System.IO.SearchOption.AllDirectories))
            {
                var full = Path.GetFullPath(file);
                if (referenced.Contains(full) || !IsUnderRoot(_paths.FilesRoot, full))
                {
                    continue;
                }

                var relative = full.Substring(_paths.FilesRoot.TrimEnd(Path.DirectorySeparatorChar).Length)
                    .TrimStart(Path.DirectorySeparatorChar);
                var first = relative.Split(Path.DirectorySeparatorChar).FirstOrDefault();
                Guid? taskId = null;
                if (!string.IsNullOrWhiteSpace(first) && Guid.TryParseExact(first, "N", out var parsed))
                {
                    taskId = parsed;
                }

                long size = 0;
                try
                {
                    size = new FileInfo(full).Length;
                }
                catch
                {
                    // Ignore unreadable files.
                }

                result.Add(new OrphanFile { FullPath = full, SizeBytes = size, TaskId = taskId });
            }

            return result.OrderByDescending(x => x.SizeBytes).ToList();
        }

        public Task<CleanupResult> CleanupOrphansAsync(
            IEnumerable<OrphanFile> candidates,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            var list = (candidates ?? Enumerable.Empty<OrphanFile>()).Where(x => x != null).ToList();
            return Task.Run(() =>
            {
                var result = new CleanupResult();
                foreach (var candidate in list)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var full = Path.GetFullPath(candidate.FullPath);
                    if (!IsUnderRoot(_paths.FilesRoot, full) || !File.Exists(full))
                    {
                        continue;
                    }

                    try
                    {
                        _recycleFile(full);
                        result.Deleted++;
                        result.BytesFreed += candidate.SizeBytes;
                    }
                    catch (Exception ex)
                    {
                        result.Failed++;
                        result.Errors.Add(Path.GetFileName(full) + "：" + ex.Message);
                        _logger?.Error("清理文件失败：" + full, ex);
                    }
                }

                RemoveEmptyDirectories();
                return result;
            }, cancellationToken);
        }

        public long GetOrphanSize(IEnumerable<OrphanFile> files)
        {
            return (files ?? Enumerable.Empty<OrphanFile>()).Sum(x => x.SizeBytes);
        }

        public bool IsUnderDataFolder(string path)
        {
            return !string.IsNullOrWhiteSpace(path) && IsUnderRoot(_paths.FilesRoot, path);
        }

        private void AddLinkedFiles(TaskItem task, IReadOnlyList<string> paths, AttachmentOperationResult result)
        {
            foreach (var path in paths)
            {
                if (!File.Exists(path))
                {
                    result.Errors.Add(Path.GetFileName(path) + "：文件不存在。");
                    continue;
                }

                var full = Path.GetFullPath(path);
                if (task.Attachments.Any(x =>
                        x.Mode == AttachmentMode.Linked &&
                        string.Equals(x.LinkedPath, full, StringComparison.OrdinalIgnoreCase)))
                {
                    result.Skipped.Add(Path.GetFileName(path) + "：已经链接。");
                    continue;
                }

                var info = new FileInfo(full);
                var attachment = new Attachment
                {
                    OriginalName = Path.GetFileName(full),
                    LinkedPath = full,
                    Mode = AttachmentMode.Linked,
                    SizeBytes = info.Length,
                    SourceModifiedAt = info.LastWriteTimeUtc,
                    AddedAt = DateTime.Now,
                    IsMissing = false
                };
                task.Attachments.Add(attachment);
                result.Added.Add(attachment);
            }

            if (result.Added.Count > 0)
            {
                task.Touch();
            }
        }

        private CopyBatchResult CopyFiles(
            TaskItem task,
            IReadOnlyList<string> paths,
            IProgress<FileCopyProgress> progress,
            CancellationToken cancellationToken)
        {
            var batch = new CopyBatchResult();
            var folder = EnsureTaskFolder(task.Id);
            var existingNames = new HashSet<string>(
                Directory.GetFiles(folder).Select(Path.GetFileName),
                StringComparer.OrdinalIgnoreCase);

            var totalFiles = paths.Count;
            long copiedBytes = 0;
            long totalBytes = 0;
            foreach (var path in paths)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        totalBytes += new FileInfo(path).Length;
                    }
                }
                catch
                {
                    // A file that cannot be inspected will be reported by the copy loop.
                }
            }

            for (var i = 0; i < paths.Count; i++)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    batch.Canceled = true;
                    break;
                }

                var source = paths[i];
                var displayName = Path.GetFileName(source);
                if (!File.Exists(source))
                {
                    batch.Errors.Add(displayName + "：文件不存在。");
                    continue;
                }

                try
                {
                    var fullSource = Path.GetFullPath(source);
                    if (IsUnderRoot(folder, fullSource))
                    {
                        var name = Path.GetFileName(fullSource);
                        if (task.Attachments.Any(x =>
                                x.Mode == AttachmentMode.Copied &&
                                string.Equals(x.RelativePath, name, StringComparison.OrdinalIgnoreCase)))
                        {
                            batch.Skipped.Add(displayName + "：已经在任务文件夹中。");
                            continue;
                        }

                        var existing = new FileInfo(fullSource);
                        var existingAttachment = new Attachment
                        {
                            OriginalName = name,
                            RelativePath = name,
                            Mode = AttachmentMode.Copied,
                            SizeBytes = existing.Length,
                            AddedAt = DateTime.Now,
                            IsMissing = false
                        };
                        batch.Added.Add(existingAttachment);
                        existingNames.Add(name);
                        copiedBytes += existing.Length;
                        progress?.Report(new FileCopyProgress
                        {
                            FileIndex = i + 1,
                            FileCount = totalFiles,
                            FileName = displayName,
                            BytesCopied = copiedBytes,
                            TotalBytes = totalBytes,
                            Percent = totalBytes == 0
                                ? (totalFiles == 0 ? 0 : (i + 1) * 100 / totalFiles)
                                : (int)Math.Min(100L, copiedBytes * 100L / totalBytes),
                            Message = "已在任务文件夹中"
                        });
                        continue;
                    }

                    var destinationName = GetUniqueFileName(existingNames, Path.GetFileName(fullSource));
                    var destination = Path.Combine(folder, destinationName);
                    var length = new FileInfo(fullSource).Length;
                    CopyFileWithProgressInternal(
                        fullSource,
                        destination,
                        (bytes, name) =>
                        {
                            var overall = totalBytes == 0 ? 0 : (int)Math.Min(100L, (copiedBytes + bytes) * 100L / totalBytes);
                            progress?.Report(new FileCopyProgress
                            {
                                FileIndex = i + 1,
                                FileCount = totalFiles,
                                FileName = name,
                                BytesCopied = copiedBytes + bytes,
                                TotalBytes = totalBytes,
                                Percent = overall,
                                Message = "正在复制"
                            });
                        },
                        cancellationToken,
                        displayName);

                    copiedBytes += length;
                    existingNames.Add(destinationName);
                    var attachment = new Attachment
                    {
                        OriginalName = Path.GetFileName(fullSource),
                        RelativePath = destinationName,
                        Mode = AttachmentMode.Copied,
                        SizeBytes = length,
                        AddedAt = DateTime.Now,
                        IsMissing = false
                    };
                    batch.Added.Add(attachment);
                    progress?.Report(new FileCopyProgress
                    {
                        FileIndex = i + 1,
                        FileCount = totalFiles,
                        FileName = displayName,
                        BytesCopied = copiedBytes,
                        TotalBytes = totalBytes,
                        Percent = totalBytes == 0
                            ? (totalFiles == 0 ? 0 : (i + 1) * 100 / totalFiles)
                            : (int)Math.Min(100L, copiedBytes * 100L / totalBytes),
                        Message = "已复制"
                    });
                }
                catch (OperationCanceledException)
                {
                    batch.Canceled = true;
                    break;
                }
                catch (Exception ex)
                {
                    batch.Errors.Add(displayName + "：" + ex.Message);
                    _logger?.Error("复制附件失败：" + source, ex);
                }
            }

            return batch;
        }

        private static void CopyFileWithProgress(
            string source,
            string destination,
            Action<long, string> progress,
            CancellationToken cancellationToken)
        {
            CopyFileWithProgressInternal(source, destination, progress, cancellationToken, Path.GetFileName(source));
        }

        private static void CopyFileWithProgressInternal(
            string source,
            string destination,
            Action<long, string> progress,
            CancellationToken cancellationToken,
            string displayName)
        {
            var directory = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var temp = destination + ".part-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[BufferSize];
                    long copied = 0;
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        output.Write(buffer, 0, read);
                        copied += read;
                        progress?.Invoke(copied, displayName);
                    }

                    output.Flush(true);
                }

                if (File.Exists(destination))
                {
                    File.Delete(destination);
                }

                File.Move(temp, destination);
            }
            catch
            {
                try
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                catch
                {
                    // Ignore cleanup failures.
                }

                throw;
            }
        }

        private static string GetUniqueFileName(string folder, string fileName)
        {
            var names = new HashSet<string>(
                Directory.Exists(folder)
                    ? Directory.GetFiles(folder).Select(Path.GetFileName)
                    : Enumerable.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);
            return GetUniqueFileName(names, fileName);
        }

        private static string GetUniqueFileName(HashSet<string> existingNames, string fileName)
        {
            var safeName = string.IsNullOrWhiteSpace(fileName) ? "附件" : Path.GetFileName(fileName);
            if (!existingNames.Contains(safeName))
            {
                return safeName;
            }

            var directory = Path.GetDirectoryName(safeName) ?? string.Empty;
            var name = Path.GetFileNameWithoutExtension(safeName);
            var extension = Path.GetExtension(safeName);
            for (var i = 2; i < 10000; i++)
            {
                var candidate = name + " (" + i + ")" + extension;
                if (!existingNames.Contains(candidate))
                {
                    return candidate;
                }
            }

            return Guid.NewGuid().ToString("N") + extension;
        }

        private void RemoveEmptyDirectories()
        {
            if (!Directory.Exists(_paths.FilesRoot))
            {
                return;
            }

            foreach (var directory in Directory.GetDirectories(_paths.FilesRoot, "*", System.IO.SearchOption.AllDirectories)
                         .OrderByDescending(x => x.Length))
            {
                try
                {
                    if (!Directory.EnumerateFileSystemEntries(directory).Any())
                    {
                        Directory.Delete(directory);
                    }
                }
                catch
                {
                    // Ignore cleanup failures.
                }
            }
        }

        private static bool IsUnderRoot(string root, string path)
        {
            if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(path);
            return fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
        }

        private static void RecycleWithShell(string path)
        {
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }

        private sealed class CopyBatchResult
        {
            public List<Attachment> Added { get; } = new List<Attachment>();
            public List<string> Errors { get; } = new List<string>();
            public List<string> Skipped { get; } = new List<string>();
            public bool Canceled { get; set; }
        }
    }
}
