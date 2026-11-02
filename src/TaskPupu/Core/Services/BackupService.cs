using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    [DataContract]
    public sealed class BackupManifest
    {
        [DataMember(Order = 1)] public int Version { get; set; } = 1;
        [DataMember(Order = 2)] public string App { get; set; } = "任务噗噗";
        [DataMember(Order = 3)] public DateTime ExportedAt { get; set; }
        [DataMember(Order = 4)] public int TaskCount { get; set; }
        [DataMember(Order = 5)] public int FileCount { get; set; }
        [DataMember(Order = 6)] public int LinkedFileCount { get; set; }
        [DataMember(Order = 7)] public string Note { get; set; }
    }

    public sealed class BackupExportResult
    {
        public string Path { get; set; }
        public int TaskCount { get; set; }
        public int FileCount { get; set; }
        public List<string> Warnings { get; } = new List<string>();
    }

    public sealed class BackupImportPlan : IDisposable
    {
        public AppData Data { get; set; }
        public string StagingDirectory { get; set; }
        public int FileCount { get; set; }
        public int LinkedFileCount { get; set; }
        public long TotalFileBytes { get; set; }
        public List<string> Warnings { get; } = new List<string>();

        public void Dispose()
        {
            if (!string.IsNullOrWhiteSpace(StagingDirectory) && Directory.Exists(StagingDirectory))
            {
                try
                {
                    Directory.Delete(StagingDirectory, true);
                }
                catch
                {
                    // Ignore temp cleanup failures.
                }
            }
        }
    }

    public sealed class BackupService
    {
        private readonly AppPaths _paths;
        private readonly TaskRepository _repository;
        private readonly AttachmentService _attachments;
        private readonly AppLogger _logger;

        public BackupService(
            AppPaths paths,
            TaskRepository repository,
            AttachmentService attachments,
            AppLogger logger = null)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _attachments = attachments ?? throw new ArgumentNullException(nameof(attachments));
            _logger = logger;
        }

        public Task<BackupExportResult> ExportAsync(string targetPath, AppData data)
        {
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                throw new ArgumentException("备份路径不能为空。", nameof(targetPath));
            }

            return Task.Run(() => Export(targetPath, data));
        }

        private BackupExportResult Export(string targetPath, AppData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            var result = new BackupExportResult { Path = targetPath };
            var taskCount = data.Tasks?.Count ?? 0;
            var fileCount = 0;
            var linkedCount = 0;

            var directory = Path.GetDirectoryName(Path.GetFullPath(targetPath));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (File.Exists(targetPath))
            {
                File.Delete(targetPath);
            }

            using (var archive = ZipFile.Open(targetPath, ZipArchiveMode.Create))
            {
                foreach (var task in data.Tasks ?? Enumerable.Empty<TaskItem>())
                {
                    foreach (var attachment in task.Attachments)
                    {
                        if (attachment.Mode == AttachmentMode.Linked)
                        {
                            linkedCount++;
                        }
                        else if (!string.IsNullOrWhiteSpace(attachment.RelativePath))
                        {
                            var source = _attachments.GetFullPath(task, attachment);
                            if (!string.IsNullOrEmpty(source) && File.Exists(source))
                            {
                                var entryName = "files/" + task.Id.ToString("N") + "/" +
                                                attachment.RelativePath.Replace('\\', '/');
                                archive.CreateEntryFromFile(source, entryName, CompressionLevel.Optimal);
                                fileCount++;
                            }
                            else
                            {
                                result.Warnings.Add(
                                    "缺失文件未打包：" + task.Title + " / " + attachment.OriginalName);
                            }
                        }
                    }
                }

                foreach (var box in data.FileBoxes ?? Enumerable.Empty<FileBox>())
                {
                    var boxRoot = Path.Combine(_paths.DataRoot, "boxes", box.Id.ToString("N"));
                    foreach (var item in box.Items ?? Enumerable.Empty<FileBoxItem>())
                    {
                        if (item.IsLinked)
                        {
                            linkedCount++;
                            continue;
                        }

                        if (string.IsNullOrWhiteSpace(item.RelativePath))
                        {
                            continue;
                        }

                        foreach (var file in EnumerateBoxItemFiles(boxRoot, item))
                        {
                            if (!File.Exists(file.Source))
                            {
                                result.Warnings.Add("收纳盒文件缺失：" + box.Name + " / " + item.DisplayName);
                                continue;
                            }

                            var entryName = "boxes/" + box.Id.ToString("N") + "/" +
                                            file.Relative.Replace('\\', '/');
                            archive.CreateEntryFromFile(file.Source, entryName, CompressionLevel.Optimal);
                            fileCount++;
                        }
                    }
                }

                var dataEntry = archive.CreateEntry("data.json", CompressionLevel.Optimal);
                using (var writer = new StreamWriter(dataEntry.Open(), new UTF8Encoding(false)))
                {
                    writer.Write(_repository.Serialize(data));
                }

                var manifest = new BackupManifest
                {
                    ExportedAt = DateTime.Now,
                    TaskCount = taskCount,
                    FileCount = fileCount,
                    LinkedFileCount = linkedCount,
                    Note = "已入库附件包含在 files 目录中；链接附件只记录原路径，不包含文件本身。"
                };
                var manifestEntry = archive.CreateEntry("manifest.json", CompressionLevel.Optimal);
                using (var writer = new StreamWriter(manifestEntry.Open(), new UTF8Encoding(false)))
                {
                    writer.Write(DataSerializer.Serialize(manifest));
                }
            }

            result.TaskCount = taskCount;
            result.FileCount = fileCount;
            return result;
        }

        public Task<BackupImportPlan> InspectAsync(string backupPath)
        {
            if (string.IsNullOrWhiteSpace(backupPath) || !File.Exists(backupPath))
            {
                throw new FileNotFoundException("备份文件不存在。", backupPath);
            }

            return Task.Run(() => Inspect(backupPath));
        }

        private BackupImportPlan Inspect(string backupPath)
        {
            var staging = Path.Combine(Path.GetTempPath(), "TaskPupu-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);

            try
            {
                using (var archive = ZipFile.OpenRead(backupPath))
                {
                    var hasData = archive.Entries.Any(x =>
                        string.Equals(x.FullName.Replace('\\', '/'), "data.json", StringComparison.OrdinalIgnoreCase));
                    if (!hasData)
                    {
                        throw new InvalidDataException("备份中缺少 data.json。");
                    }

                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrWhiteSpace(entry.Name))
                        {
                            continue;
                        }

                        var normalized = entry.FullName.Replace('\\', '/');
                        if (normalized.StartsWith("/", StringComparison.Ordinal) ||
                            normalized.Contains(":") ||
                            normalized.Split('/').Any(part => part == ".."))
                        {
                            throw new InvalidDataException("备份中存在不安全的文件路径：" + entry.FullName);
                        }

                        var target = Path.GetFullPath(Path.Combine(
                            staging,
                            normalized.Replace('/', Path.DirectorySeparatorChar)));
                        if (!IsUnderRoot(staging, target))
                        {
                            throw new InvalidDataException("备份中存在不安全的文件路径：" + entry.FullName);
                        }

                        if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
                        {
                            Directory.CreateDirectory(target);
                            continue;
                        }

                        var parent = Path.GetDirectoryName(target);
                        if (!string.IsNullOrEmpty(parent))
                        {
                            Directory.CreateDirectory(parent);
                        }

                        entry.ExtractToFile(target, true);
                    }
                }

                var dataPath = Path.Combine(staging, "data.json");
                var json = File.ReadAllText(dataPath, Encoding.UTF8);
                var data = DataSerializer.Deserialize<AppData>(json);
                if (data.Version > 1)
                {
                    throw new InvalidDataException("备份版本高于当前应用支持的版本。");
                }

                TaskRepository.Normalize(data);
                var plan = new BackupImportPlan
                {
                    Data = data,
                    StagingDirectory = staging
                };

                foreach (var task in data.Tasks)
                {
                    foreach (var attachment in task.Attachments)
                    {
                        if (attachment.Mode == AttachmentMode.Linked)
                        {
                            plan.LinkedFileCount++;
                            continue;
                        }

                        var source = Path.Combine(
                            staging,
                            "files",
                            task.Id.ToString("N"),
                            attachment.RelativePath ?? string.Empty);
                        if (File.Exists(source) && IsUnderRoot(staging, source))
                        {
                            plan.FileCount++;
                            plan.TotalFileBytes += new FileInfo(source).Length;
                        }
                        else
                        {
                            plan.Warnings.Add(
                                "备份缺少文件：" + task.Title + " / " + attachment.OriginalName);
                        }
                    }
                }

                foreach (var box in data.FileBoxes ?? Enumerable.Empty<FileBox>())
                {
                    var boxRoot = Path.Combine(staging, "boxes", box.Id.ToString("N"));
                    foreach (var item in box.Items ?? Enumerable.Empty<FileBoxItem>())
                    {
                        if (item.IsLinked || string.IsNullOrWhiteSpace(item.RelativePath))
                        {
                            continue;
                        }

                        var source = Path.Combine(boxRoot, item.RelativePath);
                        if (File.Exists(source) && IsUnderRoot(staging, source))
                        {
                            plan.FileCount++;
                            plan.TotalFileBytes += new FileInfo(source).Length;
                        }
                        else if (Directory.Exists(source) && IsUnderRoot(staging, source))
                        {
                            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
                            {
                                if (!IsUnderRoot(staging, file)) continue;
                                plan.FileCount++;
                                plan.TotalFileBytes += new FileInfo(file).Length;
                            }
                        }
                        else
                        {
                            plan.Warnings.Add("备份缺少收纳盒文件：" + box.Name + " / " + item.DisplayName);
                        }
                    }
                }

                return plan;
            }
            catch
            {
                try
                {
                    Directory.Delete(staging, true);
                }
                catch
                {
                    // Ignore.
                }

                throw;
            }
        }

        public Task<List<string>> ApplyImportAsync(BackupImportPlan plan)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            return Task.Run(() =>
            {
                var errors = new List<string>();
                foreach (var task in plan.Data.Tasks)
                {
                    foreach (var attachment in task.Attachments.Where(x => x.Mode == AttachmentMode.Copied))
                    {
                        var source = Path.Combine(
                            plan.StagingDirectory,
                            "files",
                            task.Id.ToString("N"),
                            attachment.RelativePath ?? string.Empty);
                        if (!File.Exists(source) || !IsUnderRoot(plan.StagingDirectory, source))
                        {
                            attachment.IsMissing = true;
                            continue;
                        }

                        try
                        {
                            var folder = _attachments.EnsureTaskFolder(task.Id);
                            var fileName = string.IsNullOrWhiteSpace(attachment.RelativePath)
                                ? Path.GetFileName(source)
                                : Path.GetFileName(attachment.RelativePath);
                            fileName = GetUniqueName(folder, fileName);
                            var destination = Path.Combine(folder, fileName);
                            if (!IsUnderRoot(folder, destination))
                            {
                                throw new InvalidDataException("附件路径不安全。");
                            }

                            // Never overwrite files referenced by the current state. This keeps
                            // the pre-import data intact when the user immediately undoes.
                            File.Copy(source, destination, false);
                            attachment.RelativePath = fileName;
                            attachment.OriginalName = string.IsNullOrWhiteSpace(attachment.OriginalName)
                                ? fileName
                                : attachment.OriginalName;
                            attachment.IsMissing = false;
                        }
                        catch (Exception ex)
                        {
                            attachment.IsMissing = true;
                            errors.Add(task.Title + " / " + attachment.OriginalName + "：" + ex.Message);
                            _logger?.Error("恢复附件失败。", ex);
                        }
                    }
                }

                foreach (var box in plan.Data.FileBoxes ?? Enumerable.Empty<FileBox>())
                {
                    var sourceRoot = Path.Combine(plan.StagingDirectory, "boxes", box.Id.ToString("N"));
                    var destinationRoot = Path.Combine(_paths.DataRoot, "boxes", box.Id.ToString("N"));
                    foreach (var item in box.Items ?? Enumerable.Empty<FileBoxItem>())
                    {
                        if (item.IsLinked || string.IsNullOrWhiteSpace(item.RelativePath))
                        {
                            continue;
                        }

                        var source = Path.Combine(sourceRoot, item.RelativePath);
                        try
                        {
                            if (File.Exists(source) && IsUnderRoot(plan.StagingDirectory, source))
                            {
                                Directory.CreateDirectory(destinationRoot);
                                var fileName = GetUniqueName(destinationRoot, Path.GetFileName(item.RelativePath));
                                var destination = Path.Combine(destinationRoot, fileName);
                                File.Copy(source, destination, false);
                                item.RelativePath = fileName;
                                item.OriginalName = string.IsNullOrWhiteSpace(item.OriginalName)
                                    ? fileName
                                    : item.OriginalName;
                            }
                            else if (Directory.Exists(source) && IsUnderRoot(plan.StagingDirectory, source))
                            {
                                Directory.CreateDirectory(destinationRoot);
                                var folderName = GetUniqueDirectoryName(destinationRoot,
                                    Path.GetFileName(item.RelativePath));
                                CopyDirectory(source, Path.Combine(destinationRoot, folderName));
                                item.RelativePath = folderName;
                            }
                        }
                        catch (Exception ex)
                        {
                            errors.Add(box.Name + " / " + item.DisplayName + "：" + ex.Message);
                            _logger?.Error("恢复收纳盒文件失败。", ex);
                        }
                    }
                }

                return errors;
            });
        }

        private static IEnumerable<BoxFileEntry> EnumerateBoxItemFiles(string boxRoot, FileBoxItem item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.RelativePath))
            {
                yield break;
            }

            var source = Path.Combine(boxRoot, item.RelativePath);
            if (!item.IsDirectory)
            {
                yield return new BoxFileEntry { Source = source, Relative = item.RelativePath };
                yield break;
            }

            if (!Directory.Exists(source))
            {
                yield break;
            }

            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var relative = file.Length > source.Length
                    ? file.Substring(source.Length).TrimStart(Path.DirectorySeparatorChar)
                    : Path.GetFileName(file);
                yield return new BoxFileEntry
                {
                    Source = file,
                    Relative = Path.Combine(item.RelativePath, relative)
                };
            }
        }

        private sealed class BoxFileEntry
        {
            public string Source { get; set; }
            public string Relative { get; set; }
        }

        private static string GetUniqueDirectoryName(string folder, string directoryName)
        {
            var safeName = string.IsNullOrWhiteSpace(directoryName) ? "收纳盒文件夹" : Path.GetFileName(directoryName);
            var candidate = safeName;
            var index = 2;
            while (Directory.Exists(Path.Combine(folder, candidate)))
            {
                candidate = safeName + " (恢复 " + index + ")";
                index++;
            }

            return candidate;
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

        private static string GetUniqueName(string folder, string fileName)
        {
            var safeName = string.IsNullOrWhiteSpace(fileName) ? "附件" : Path.GetFileName(fileName);
            var candidate = safeName;
            var name = Path.GetFileNameWithoutExtension(safeName);
            var extension = Path.GetExtension(safeName);
            var index = 2;
            while (File.Exists(Path.Combine(folder, candidate)))
            {
                candidate = name + " (恢复 " + index + ")" + extension;
                index++;
            }

            return candidate;
        }

        private static bool IsUnderRoot(string root, string path)
        {
            var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(path);
            return fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
        }
    }
}
