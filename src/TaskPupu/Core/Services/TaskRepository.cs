using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    public sealed class LoadResult
    {
        public AppData Data { get; set; }
        public bool FirstRun { get; set; }
        public bool Recovered { get; set; }
        public string Warning { get; set; }
        public string CorruptBackupPath { get; set; }
    }

    public sealed class TaskRepository
    {
        private readonly AppPaths _paths;
        private readonly AppLogger _logger;
        private readonly object _saveGate = new object();

        public TaskRepository(AppPaths paths, AppLogger logger = null)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _logger = logger;
            _paths.EnsureDirectories();
        }

        public AppPaths Paths => _paths;

        public LoadResult Load()
        {
            _paths.EnsureDirectories();
            var result = new LoadResult();

            if (!File.Exists(_paths.DataFile))
            {
                result.Data = SeedDataFactory.Create();
                result.FirstRun = true;
                Save(result.Data);
                TryCreateAutoBackup();
                return result;
            }

            try
            {
                result.Data = ReadDataFile(_paths.DataFile);
                Normalize(result.Data);
                TryCreateAutoBackup();
                return result;
            }
            catch (Exception ex)
            {
                _logger?.Error("读取主数据文件失败，将尝试备份。", ex);
                result.Warning = "主数据文件损坏，已尝试从备份恢复。";
                result.CorruptBackupPath = PreserveCorruptFile(_paths.DataFile);
            }

            var recovered = TryReadBackup(_paths.BackupFile);
            if (recovered != null)
            {
                result.Data = recovered;
                result.Recovered = true;
                result.Warning = "主数据文件损坏，已从上次保存的备份恢复。";
                TrySaveQuietly(result.Data);
                return result;
            }

            foreach (var backup in GetAutoBackupFiles())
            {
                recovered = TryReadBackup(backup);
                if (recovered != null)
                {
                    result.Data = recovered;
                    result.Recovered = true;
                    result.Warning = "主数据文件损坏，已从自动备份恢复：" + Path.GetFileName(backup);
                    TrySaveQuietly(result.Data);
                    return result;
                }
            }

            result.Data = SeedDataFactory.Create();
            result.Warning = "未找到可用的数据备份，已创建新的示例数据。原损坏文件已保留。";
            TrySaveQuietly(result.Data);
            return result;
        }

        public AppData ReadDataFile(string path)
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            var data = DataSerializer.Deserialize<AppData>(json);
            if (data.Version > 1)
            {
                throw new InvalidDataException("数据版本高于当前应用支持的版本。");
            }

            data.Version = 1;
            return data;
        }

        public void Save(AppData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            lock (_saveGate)
            {
                _paths.EnsureDirectories();
                var json = DataSerializer.Serialize(data);
                var temp = _paths.DataFile + ".tmp";
                var bytes = new UTF8Encoding(false).GetBytes(json);

                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (File.Exists(_paths.DataFile))
                {
                    try
                    {
                        File.Replace(temp, _paths.DataFile, _paths.BackupFile, true);
                        return;
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is PlatformNotSupportedException)
                    {
                        _logger?.Error("原子替换数据文件失败，回退为直接覆盖。", ex);
                    }
                }

                if (File.Exists(_paths.DataFile))
                {
                    File.Copy(_paths.DataFile, _paths.BackupFile, true);
                }

                File.Copy(temp, _paths.DataFile, true);
                File.Delete(temp);
            }
        }

        public string Serialize(AppData data)
        {
            return DataSerializer.Serialize(data);
        }

        public AppData Clone(AppData data)
        {
            return DataSerializer.Clone(data);
        }

        public string CreateAutoBackup()
        {
            if (!File.Exists(_paths.DataFile))
            {
                return null;
            }

            try
            {
                _paths.EnsureDirectories();
                var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                var target = Path.Combine(_paths.BackupsRoot, "auto-" + stamp + ".json");
                File.Copy(_paths.DataFile, target, true);
                TrimAutoBackups(10);
                return target;
            }
            catch (Exception ex)
            {
                _logger?.Error("创建自动备份失败。", ex);
                return null;
            }
        }

        public void TryCreateAutoBackup()
        {
            try
            {
                CreateAutoBackup();
            }
            catch
            {
                // Non-fatal.
            }
        }

        public IReadOnlyList<string> GetAutoBackupFiles()
        {
            try
            {
                if (!Directory.Exists(_paths.BackupsRoot))
                {
                    return Array.Empty<string>();
                }

                return Directory.GetFiles(_paths.BackupsRoot, "auto-*.json")
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .ToList();
            }
            catch
            {
                return Array.Empty<string>();
            }
        }

        public static void Normalize(AppData data)
        {
            if (data == null)
            {
                return;
            }

            data.Version = 1;
            data.Lists = data.Lists ?? new System.Collections.ObjectModel.ObservableCollection<TaskList>();
            data.Tasks = data.Tasks ?? new System.Collections.ObjectModel.ObservableCollection<TaskItem>();
            data.Settings = data.Settings ?? new AppSettings();
            data.Notes = data.Notes ?? new System.Collections.ObjectModel.ObservableCollection<NoteItem>();

            // Types are fixed now: tasks are "任务" and notes are "笔记".
            // Drop the old customizable task types and force every item to its
            // structural type so search and the editors stay consistent.
            if (data.Settings.TaskTypes != null)
            {
                data.Settings.TaskTypes.Clear();
            }

            var reminderIds = new HashSet<Guid>();
            if (data.Settings.ReminderProfiles != null)
            {
                var reminderIndex = 0;
                foreach (var profile in data.Settings.ReminderProfiles.Where(x => x != null))
                {
                    if (profile.Id == Guid.Empty || !reminderIds.Add(profile.Id))
                    {
                        profile.Id = Guid.NewGuid();
                        reminderIds.Add(profile.Id);
                    }

                    reminderIndex++;
                    if (string.IsNullOrWhiteSpace(profile.Name))
                    {
                        profile.Name = reminderIndex == 1 ? "默认提醒" : "提醒 " + reminderIndex;
                    }

                    profile.PopupText = string.IsNullOrWhiteSpace(profile.PopupText)
                        ? "该做这件事了"
                        : profile.PopupText;
                }
            }

            var noteIds = new HashSet<Guid>();
            var nowNotes = DateTime.Now;
            foreach (var note in data.Notes.Where(x => x != null))
            {
                if (note.Id == Guid.Empty || !noteIds.Add(note.Id))
                {
                    note.Id = Guid.NewGuid();
                    noteIds.Add(note.Id);
                }

                note.Title = string.IsNullOrWhiteSpace(note.Title) ? "未命名笔记" : note.Title.Trim();
                if (note.Title.Length > 500)
                {
                    note.Title = note.Title.Substring(0, 500);
                }

                note.ContentText = note.ContentText ?? string.Empty;
                note.ContentHtml = note.ContentHtml ?? string.Empty;
                note.TaskType = ItemType.Note;
                if (note.CreatedAt == default)
                {
                    note.CreatedAt = nowNotes;
                }

                if (note.UpdatedAt == default)
                {
                    note.UpdatedAt = note.CreatedAt;
                }
            }

            var listIds = new HashSet<Guid>();
            var validLists = new List<TaskList>();
            foreach (var list in data.Lists.Where(x => x != null))
            {
                if (list.Id == Guid.Empty || !listIds.Add(list.Id))
                {
                    list.Id = Guid.NewGuid();
                    listIds.Add(list.Id);
                }

                list.Name = string.IsNullOrWhiteSpace(list.Name) ? "未命名清单" : list.Name.Trim();
                if (list.Name.Length > 20)
                {
                    list.Name = list.Name.Substring(0, 20);
                }

                validLists.Add(list);
            }

            data.Lists.Clear();
            foreach (var list in validLists)
            {
                data.Lists.Add(list);
            }

            foreach (var note in data.Notes.Where(x => x != null))
            {
                if (!note.ListId.HasValue)
                {
                    note.ListId = Guid.Empty;
                }
                else if (note.ListId.Value != Guid.Empty && !listIds.Contains(note.ListId.Value))
                {
                    note.ListId = Guid.Empty;
                }
            }

            var taskIds = new HashSet<Guid>();
            var validTasks = new List<TaskItem>();
            var now = DateTime.Now;

            foreach (var task in data.Tasks.Where(x => x != null))
            {
                if (task.Id == Guid.Empty || !taskIds.Add(task.Id))
                {
                    task.Id = Guid.NewGuid();
                    taskIds.Add(task.Id);
                }

                task.Title = string.IsNullOrWhiteSpace(task.Title) ? "未命名任务" : task.Title.Trim();
                if (task.Title.Length > 500)
                {
                    task.Title = task.Title.Substring(0, 500);
                }

                task.Notes = task.Notes ?? string.Empty;
                if (task.Notes.Length > 10000)
                {
                    task.Notes = task.Notes.Substring(0, 10000);
                }

                if (task.ReminderProfileId.HasValue && !reminderIds.Contains(task.ReminderProfileId.Value))
                {
                    task.ReminderProfileId = null;
                }

                if (task.ListId.HasValue && !listIds.Contains(task.ListId.Value))
                {
                    task.ListId = null;
                }

                if (task.DueDate.HasValue)
                {
                    task.DueDate = task.DueDate.Value.Date;
                }

                task.DueTime = DueDateFormatter.NormalizeTime(task.DueTime);
                if (task.DueDate.HasValue && task.DueDate.Value < new DateTime(1900, 1, 1))
                {
                    task.DueDate = null;
                }

                if (task.IsCompleted && !task.CompletedAt.HasValue)
                {
                    task.CompletedAt = task.UpdatedAt == default ? now : task.UpdatedAt;
                }

                if (!task.IsCompleted)
                {
                    task.CompletedAt = null;
                }

                if (task.CreatedAt == default)
                {
                    task.CreatedAt = now;
                }

                if (task.UpdatedAt == default)
                {
                    task.UpdatedAt = task.CreatedAt;
                }

                var tags = new List<string>();
                foreach (var tag in task.Tags.Where(x => !string.IsNullOrWhiteSpace(x)))
                {
                    var trimmed = tag.Trim();
                    if (trimmed.Length > 24) trimmed = trimmed.Substring(0, 24);
                    if (!tags.Contains(trimmed, StringComparer.OrdinalIgnoreCase) && tags.Count < 20)
                    {
                        tags.Add(trimmed);
                    }
                }

                task.Tags.Clear();
                foreach (var tag in tags)
                {
                    task.Tags.Add(tag);
                }

                var subtaskIds = new HashSet<Guid>();
                foreach (var subtask in task.Subtasks.Where(x => x != null))
                {
                    if (subtask.Id == Guid.Empty || !subtaskIds.Add(subtask.Id))
                    {
                        subtask.Id = Guid.NewGuid();
                        subtaskIds.Add(subtask.Id);
                    }

                    subtask.Title = (subtask.Title ?? string.Empty).Trim();
                    if (subtask.Title.Length > 300)
                    {
                        subtask.Title = subtask.Title.Substring(0, 300);
                    }
                }

                while (task.Subtasks.Count > 100)
                {
                    task.Subtasks.RemoveAt(task.Subtasks.Count - 1);
                }

                var attachmentIds = new HashSet<Guid>();
                foreach (var attachment in task.Attachments.Where(x => x != null))
                {
                    if (attachment.Id == Guid.Empty || !attachmentIds.Add(attachment.Id))
                    {
                        attachment.Id = Guid.NewGuid();
                        attachmentIds.Add(attachment.Id);
                    }

                    attachment.OriginalName = string.IsNullOrWhiteSpace(attachment.OriginalName)
                        ? "附件"
                        : attachment.OriginalName.Trim();
                    if (attachment.Mode == AttachmentMode.Copied)
                    {
                        attachment.RelativePath = SafeRelativeName(attachment.RelativePath);
                        if (string.IsNullOrWhiteSpace(attachment.OriginalName) ||
                            attachment.OriginalName == "附件")
                        {
                            attachment.OriginalName = attachment.RelativePath;
                        }
                    }
                    else
                    {
                        attachment.LinkedPath = attachment.LinkedPath ?? string.Empty;
                    }

                    if (attachment.AddedAt == default)
                    {
                        attachment.AddedAt = now;
                    }
                }

                while (task.Attachments.Count > 1000)
                {
                    task.Attachments.RemoveAt(task.Attachments.Count - 1);
                }

                validTasks.Add(task);
            }

            data.Tasks.Clear();
            foreach (var task in validTasks)
            {
                data.Tasks.Add(task);
            }

            if (data.SeededAt == null)
            {
                data.SeededAt = now;
            }
        }

        private static string SafeRelativeName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            try
            {
                var name = Path.GetFileName(value);
                return string.IsNullOrWhiteSpace(name) ? string.Empty : name;
            }
            catch
            {
                return string.Empty;
            }
        }

        private AppData TryReadBackup(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }

            try
            {
                var data = ReadDataFile(path);
                Normalize(data);
                return data;
            }
            catch (Exception ex)
            {
                _logger?.Error("读取备份失败：" + path, ex);
                return null;
            }
        }

        private void TrySaveQuietly(AppData data)
        {
            try
            {
                Save(data);
            }
            catch (Exception ex)
            {
                _logger?.Error("保存恢复后的数据失败。", ex);
            }
        }

        private string PreserveCorruptFile(string path)
        {
            try
            {
                var target = Path.Combine(
                    _paths.DataRoot,
                    "data.corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
                File.Copy(path, target, true);
                return target;
            }
            catch
            {
                return null;
            }
        }

        private void TrimAutoBackups(int keep)
        {
            try
            {
                var files = Directory.GetFiles(_paths.BackupsRoot, "auto-*.json")
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .Skip(keep)
                    .ToList();
                foreach (var file in files)
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch
                    {
                        // Keep going.
                    }
                }
            }
            catch
            {
                // Non-fatal.
            }
        }
    }
}
