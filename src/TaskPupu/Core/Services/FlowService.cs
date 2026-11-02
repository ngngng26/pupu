using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Timers;
using TaskPupu.Core.Models;

namespace TaskPupu.Core.Services
{
    public sealed class FlowMessageEventArgs : EventArgs
    {
        public FlowMessageEventArgs(string title, string message)
        {
            Title = title;
            Message = message;
        }

        public string Title { get; }
        public string Message { get; }
    }

    public sealed class FlowRunResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<string> Log { get; } = new List<string>();
    }

    /// <summary>
    /// A small .NET port of PoggetCore's Flow runtime: manual/directory/container/
    /// schedule triggers and the core file actions. Directory monitoring uses a
    /// bounded poll so it behaves the same on every Windows configuration.
    /// </summary>
    public sealed class FlowService : IDisposable
    {
        private readonly FileBoxService _fileBoxes;
        private readonly Func<IEnumerable<FileBox>> _allBoxes;
        private readonly Func<Guid, FileBox> _findBox;
        private readonly Action<FileBox> _addBox;
        private readonly Action _changed;
        private readonly Action<Action> _dispatch;
        private readonly Timer _timer;
        private readonly Dictionary<Guid, DateTime> _lastDirectoryScan = new Dictionary<Guid, DateTime>();
        private readonly Dictionary<Guid, HashSet<string>> _knownDirectoryEntries =
            new Dictionary<Guid, HashSet<string>>();
        private readonly HashSet<Guid> _directoryBaselineReady = new HashSet<Guid>();
        private readonly Dictionary<Guid, DateTime> _lastScheduleMinute = new Dictionary<Guid, DateTime>();
        private readonly object _gate = new object();
        private readonly HashSet<Guid> _runningFlows = new HashSet<Guid>();
        private bool _started;

        public FlowService(
            ObservableCollection<FlowDefinition> flows,
            FileBoxService fileBoxes,
            Func<IEnumerable<FileBox>> allBoxes,
            Func<Guid, FileBox> findBox,
            Action<FileBox> addBox,
            Action changed,
            Action<Action> dispatch = null)
        {
            Flows = flows ?? throw new ArgumentNullException(nameof(flows));
            _fileBoxes = fileBoxes ?? throw new ArgumentNullException(nameof(fileBoxes));
            _allBoxes = allBoxes ?? (() => Enumerable.Empty<FileBox>());
            _findBox = findBox ?? (_ => null);
            _addBox = addBox;
            _changed = changed;
            _dispatch = dispatch ?? (action => action());
            _timer = new Timer(15000) { AutoReset = true };
            _timer.Elapsed += (s, e) => _dispatch(Poll);
            _fileBoxes.ItemsAdded += FileBoxesOnItemsAdded;
        }

        public ObservableCollection<FlowDefinition> Flows { get; }
        public event EventHandler<FlowMessageEventArgs> Message;
        public event EventHandler<FlowDefinition> FlowCompleted;

        public void Start()
        {
            if (_started) return;
            _started = true;
            var now = DateTime.Now;
            foreach (var flow in Flows)
            {
                if (flow != null)
                {
                    _lastDirectoryScan[flow.Id] = now;
                    if (flow.TriggerType == FlowTriggerType.Directory &&
                        !IsCopyOnlyFlow(flow))
                    {
                        InitializeDirectoryBaseline(flow);
                    }
                }
            }

            _timer.Start();
        }

        public void Dispose()
        {
            _timer.Stop();
            _fileBoxes.ItemsAdded -= FileBoxesOnItemsAdded;
            _started = false;
        }

        public FlowRunResult Run(FlowDefinition flow, string filePath = null,
            FileBox sourceBox = null, FileBoxItem sourceItem = null)
        {
            var result = new FlowRunResult();
            if (flow == null)
            {
                result.Message = "流程不存在。";
                return result;
            }

            lock (_gate)
            {
                if (_runningFlows.Contains(flow.Id))
                {
                    result.Message = "流程正在运行，已跳过重复触发。";
                    return result;
                }

                _runningFlows.Add(flow.Id);
            }

            try
            {
                return RunCore(flow, filePath, sourceBox, sourceItem, result);
            }
            finally
            {
                lock (_gate)
                {
                    _runningFlows.Remove(flow.Id);
                }
            }
        }

        public FlowRunResult RunDirectoryOnce(FlowDefinition flow)
        {
            var result = new FlowRunResult();
            if (flow == null || flow.TriggerType != FlowTriggerType.Directory)
            {
                result.Message = "当前流程不是目录监控流程。";
                return result;
            }

            if (string.IsNullOrWhiteSpace(flow.DirectoryPath) || !Directory.Exists(flow.DirectoryPath))
            {
                result.Message = "监控目录不存在：" + (flow.DirectoryPath ?? string.Empty);
                return result;
            }

            try
            {
                var option = flow.IncludeSubdirectories
                    ? SearchOption.AllDirectories
                    : SearchOption.TopDirectoryOnly;
                var candidates = Directory.EnumerateDirectories(flow.DirectoryPath, "*", option)
                    .Where(path => CanProcessDirectories(flow) &&
                                   MatchesName(Path.GetFileName(path), flow.NameRegex))
                    .Select(path => new { Path = path, Time = Directory.GetLastWriteTime(path) })
                    .Concat(Directory.EnumerateFiles(flow.DirectoryPath, "*", option)
                        .Where(path => MatchesName(Path.GetFileName(path), flow.NameRegex))
                        .Select(path => new { Path = path, Time = File.GetLastWriteTime(path) }))
                    .OrderByDescending(x => x.Time)
                    .ToList();
                if (candidates.Count == 0)
                {
                    result.Message = "目录中没有匹配的文件或文件夹，请先放入一个文件或检查正则。";
                    return result;
                }

                return Run(flow, candidates[0].Path);
            }
            catch (Exception ex)
            {
                result.Message = "读取监控目录失败：" + ex.Message;
                return result;
            }
        }

        private FlowRunResult RunCore(FlowDefinition flow, string filePath,
            FileBox sourceBox, FileBoxItem sourceItem, FlowRunResult result)
        {
            var resolvedPath = filePath;
            if (string.IsNullOrWhiteSpace(resolvedPath) && sourceItem != null)
            {
                resolvedPath = ResolveBoxPath(sourceBox, sourceItem);
            }

            var context = new FlowContext
            {
                FilePath = resolvedPath,
                SourceBox = sourceBox,
                SourceItem = sourceItem
            };
            if (string.IsNullOrWhiteSpace(context.FilePath) && flow.TriggerType == FlowTriggerType.Directory)
            {
                result.Message = "没有可处理的文件。";
                return result;
            }

            try
            {
                foreach (var action in flow.Actions)
                {
                    if (action == null) continue;
                    if (!ExecuteAction(flow, action, context, result))
                    {
                        flow.LastRunAt = DateTime.Now;
                        flow.LastResult = result.Message;
                        result.Success = !result.Message.StartsWith("失败", StringComparison.Ordinal);
                        FlowCompleted?.Invoke(this, flow);
                        _changed?.Invoke();
                        return result;
                    }
                }

                result.Success = true;
                result.Message = result.Log.Count == 0 ? "完成" : result.Log[result.Log.Count - 1];
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "失败：" + ex.Message;
                result.Log.Add(result.Message);
            }

            flow.LastRunAt = DateTime.Now;
            flow.LastResult = result.Message;
            FlowCompleted?.Invoke(this, flow);
            _changed?.Invoke();
            return result;
        }

        private bool ExecuteAction(FlowDefinition flow, FlowAction action, FlowContext context, FlowRunResult result)
        {
            switch (action.Type)
            {
                case FlowActionType.MoveFile:
                {
                    var source = ResolveSource(action, context);
                    if (!File.Exists(source) && !Directory.Exists(source))
                    {
                        return Fail(result, "移动文件失败：找不到 " + source);
                    }

                    if (action.DestinationContainerId.HasValue)
                    {
                        var target = _findBox(action.DestinationContainerId.Value);
                        if (target == null) return Fail(result, "移动文件失败：目标收纳盒不存在。");
                        var added = _fileBoxes.AddFiles(target, new[] { source }, false);
                        if (added.Errors.Count > 0) return Fail(result, "移动文件失败：" + added.Errors[0]);
                        result.Log.Add("已收入收纳盒：" + target.Name + " / " + Path.GetFileName(source));
                        return true;
                    }

                    var directory = string.IsNullOrWhiteSpace(action.DestinationDirectory)
                        ? Path.GetDirectoryName(source)
                        : action.DestinationDirectory;
                    if (string.IsNullOrWhiteSpace(directory)) return Fail(result, "移动文件失败：目标目录为空。");
                    Directory.CreateDirectory(directory);
                    var destination = UniqueDestination(directory, Path.GetFileName(source));
                    if (Directory.Exists(source))
                    {
                        CopyDirectory(source, destination);
                        Directory.Delete(source, true);
                    }
                    else
                    {
                        File.Move(source, destination);
                    }

                    context.FilePath = destination;
                    result.Log.Add("已移动：" + destination);
                    return true;
                }

                case FlowActionType.MapFile:
                {
                    var source = ResolveSource(action, context);
                    if (!File.Exists(source) && !Directory.Exists(source))
                    {
                        return Fail(result, "收入收纳盒失败：找不到 " + source);
                    }

                    var target = action.DestinationContainerId.HasValue
                        ? _findBox(action.DestinationContainerId.Value)
                        : _allBoxes().FirstOrDefault(x => string.Equals(x.Name, action.BoxName,
                            StringComparison.CurrentCultureIgnoreCase));
                    if (target == null) return Fail(result, "收入收纳盒失败：目标收纳盒不存在。");
                    var added = _fileBoxes.AddFiles(target, new[] { source }, false);
                    if (added.Errors.Count > 0) return Fail(result, "收入收纳盒失败：" + added.Errors[0]);
                    result.Log.Add("已收入收纳盒：" + target.Name + " / " + Path.GetFileName(source));
                    return true;
                }

                case FlowActionType.RegexRename:
                {
                    var source = ResolveSource(action, context);
                    if (!File.Exists(source)) return Fail(result, "正则重命名失败：找不到文件。");
                    var directory = Path.GetDirectoryName(source);
                    var name = Path.GetFileNameWithoutExtension(source);
                    var extension = Path.GetExtension(source);
                    var renamed = Regex.Replace(name, action.Pattern ?? string.Empty,
                        action.Replacement ?? string.Empty);
                    if (string.IsNullOrWhiteSpace(renamed) || renamed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    {
                        return Fail(result, "正则重命名失败：新文件名无效。");
                    }

                    var destination = UniqueDestination(directory, renamed + extension);
                    File.Move(source, destination);
                    context.FilePath = destination;
                    result.Log.Add("已重命名：" + Path.GetFileName(destination));
                    return true;
                }

                case FlowActionType.ReadText:
                {
                    var source = ResolveSource(action, context);
                    if (!File.Exists(source)) return Fail(result, "读取文本失败：找不到文件。");
                    var text = File.ReadAllText(source);
                    if (action.MaximumBytes > 0 && text.Length > action.MaximumBytes)
                    {
                        text = text.Substring(0, action.MaximumBytes);
                    }

                    context.Text = text;
                    result.Log.Add("已读取文本：" + text.Length + " 字符");
                    return true;
                }

                case FlowActionType.IfCondition:
                {
                    if (Evaluate(action, context)) return true;
                    result.Log.Add("条件不满足，后续节点已停止。");
                    result.Message = "条件不满足，已停止";
                    return false;
                }

                case FlowActionType.ShowMessage:
                {
                    var message = string.IsNullOrWhiteSpace(action.Message) ? "自动整理流程已运行。" : action.Message;
                    result.Log.Add(message);
                    Message?.Invoke(this, new FlowMessageEventArgs(flow.Name, message));
                    return true;
                }

                case FlowActionType.CreateFileBox:
                {
                    var name = string.IsNullOrWhiteSpace(action.BoxName) ? "自动整理收纳盒" : action.BoxName.Trim();
                    var box = new FileBox { Name = name, Color = "#4C8DFF" };
                    _addBox?.Invoke(box);
                    action.DestinationContainerId = box.Id;
                    result.Log.Add("已新建收纳盒：" + name);
                    return true;
                }

                case FlowActionType.RenameFileBox:
                {
                    var target = action.DestinationContainerId.HasValue
                        ? _findBox(action.DestinationContainerId.Value)
                        : _allBoxes().FirstOrDefault(x => string.Equals(x.Name, action.BoxName,
                            StringComparison.CurrentCultureIgnoreCase));
                    if (target == null) return Fail(result, "重命名收纳盒失败：找不到目标。");
                    var old = target.Name;
                    target.Name = action.Replacement;
                    result.Log.Add("已重命名收纳盒：" + old + " → " + target.Name);
                    _changed?.Invoke();
                    return true;
                }

                case FlowActionType.RunProgram:
                {
                    if (string.IsNullOrWhiteSpace(action.Executable) || !File.Exists(action.Executable))
                    {
                        return Fail(result, "运行程序失败：可执行文件不存在。");
                    }

                    var info = new ProcessStartInfo
                    {
                        FileName = action.Executable,
                        Arguments = action.Arguments ?? string.Empty,
                        WorkingDirectory = string.IsNullOrWhiteSpace(action.WorkingDirectory)
                            ? Path.GetDirectoryName(action.Executable) ?? string.Empty
                            : action.WorkingDirectory,
                        UseShellExecute = true
                    };
                    using (var process = Process.Start(info))
                    {
                        if (action.WaitForExit && process != null) process.WaitForExit();
                    }

                    result.Log.Add("已运行程序：" + Path.GetFileName(action.Executable));
                    return true;
                }

                default:
                    return true;
            }
        }

        private bool Evaluate(FlowAction action, FlowContext context)
        {
            var source = ResolveSource(action, context);
            string value;
            switch (action.ConditionField)
            {
                case FlowConditionField.FilePath:
                    value = source ?? string.Empty;
                    break;
                case FlowConditionField.FileName:
                    value = Path.GetFileName(source ?? string.Empty);
                    break;
                case FlowConditionField.FileExtension:
                    value = Path.GetExtension(source ?? string.Empty);
                    break;
                case FlowConditionField.FileExists:
                    value = File.Exists(source) || Directory.Exists(source) ? "true" : "false";
                    break;
                default:
                    value = context.Text ?? string.Empty;
                    break;
            }

            var expected = action.ConditionValue ?? string.Empty;
            switch (action.ConditionOperation)
            {
                case FlowConditionOperation.Exists:
                    return File.Exists(source) || Directory.Exists(source);
                case FlowConditionOperation.Equals:
                    return string.Equals(value, expected, StringComparison.CurrentCultureIgnoreCase);
                case FlowConditionOperation.NotEquals:
                    return !string.Equals(value, expected, StringComparison.CurrentCultureIgnoreCase);
                case FlowConditionOperation.Contains:
                    return value.IndexOf(expected, StringComparison.CurrentCultureIgnoreCase) >= 0;
                case FlowConditionOperation.Matches:
                    return Regex.IsMatch(value, expected);
                case FlowConditionOperation.IsTrue:
                    return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
                default:
                    return false;
            }
        }

        private static string ResolveSource(FlowAction action, FlowContext context)
        {
            return string.IsNullOrWhiteSpace(action.SourcePath) ? context.FilePath : action.SourcePath;
        }

        private static bool Fail(FlowRunResult result, string message)
        {
            result.Message = message;
            result.Log.Add(message);
            return false;
        }

        private string ResolveBoxPath(FileBox box, FileBoxItem item)
        {
            return box == null || item == null ? string.Empty : _fileBoxes.GetFullPath(box, item);
        }

        private void Poll()
        {
            var now = DateTime.Now;
            foreach (var flow in Flows.Where(x => x != null && x.Enabled).ToList())
            {
                if (flow.TriggerType == FlowTriggerType.Schedule)
                {
                    if (flow.ScheduleHour != now.Hour || flow.ScheduleMinute != now.Minute) continue;
                    if (_lastScheduleMinute.TryGetValue(flow.Id, out var last) &&
                        last.Year == now.Year && last.Month == now.Month && last.Day == now.Day &&
                        last.Hour == now.Hour && last.Minute == now.Minute)
                    {
                        continue;
                    }

                    _lastScheduleMinute[flow.Id] = now;
                    Run(flow);
                }
                else if (flow.TriggerType == FlowTriggerType.Directory)
                {
                    ScanDirectory(flow, now);
                }
            }
        }

        private static bool CanProcessDirectories(FlowDefinition flow)
        {
            if (flow.Actions == null || flow.Actions.Count == 0)
            {
                return false;
            }

            foreach (var action in flow.Actions.Where(action => action != null))
            {
                switch (action.Type)
                {
                    case FlowActionType.MapFile:
                    case FlowActionType.MoveFile:
                    case FlowActionType.IfCondition:
                    case FlowActionType.ShowMessage:
                    case FlowActionType.CreateFileBox:
                    case FlowActionType.RenameFileBox:
                        continue;
                    default:
                        return false;
                }
            }

            return true;
        }

        private static bool IsCopyOnlyFlow(FlowDefinition flow)
        {
            return flow.Actions == null || flow.Actions.Count == 0 ||
                   flow.Actions.Where(action => action != null).All(action =>
                       action.Type == FlowActionType.MapFile ||
                       action.Type == FlowActionType.ShowMessage ||
                       action.Type == FlowActionType.CreateFileBox ||
                       action.Type == FlowActionType.RenameFileBox ||
                       action.Type == FlowActionType.IfCondition);
        }

        private void InitializeDirectoryBaseline(FlowDefinition flow)
        {
            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(flow.DirectoryPath) && Directory.Exists(flow.DirectoryPath))
            {
                try
                {
                    var option = flow.IncludeSubdirectories
                        ? SearchOption.AllDirectories
                        : SearchOption.TopDirectoryOnly;
                    foreach (var directory in Directory.EnumerateDirectories(flow.DirectoryPath, "*", option))
                    {
                        known.Add(directory);
                    }
                    foreach (var file in Directory.EnumerateFiles(flow.DirectoryPath, "*", option))
                    {
                        known.Add(file);
                    }
                }
                catch
                {
                    // The first scan will retry and report a useful error if needed.
                }
            }

            _knownDirectoryEntries[flow.Id] = known;
            _directoryBaselineReady.Add(flow.Id);
        }

        private void ScanDirectory(FlowDefinition flow, DateTime now)
        {
            if (string.IsNullOrWhiteSpace(flow.DirectoryPath) || !Directory.Exists(flow.DirectoryPath))
            {
                return;
            }

            if (_lastDirectoryScan.TryGetValue(flow.Id, out var last) &&
                (now - last).TotalSeconds < Math.Max(5, flow.IntervalSeconds))
            {
                return;
            }

            _lastDirectoryScan[flow.Id] = now;
            if (!_knownDirectoryEntries.TryGetValue(flow.Id, out var known))
            {
                known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                _knownDirectoryEntries[flow.Id] = known;
            }

            var firstScan = !_directoryBaselineReady.Contains(flow.Id);
            if (firstScan)
            {
                _directoryBaselineReady.Add(flow.Id);
                if (IsCopyOnlyFlow(flow))
                {
                    firstScan = false;
                }
            }

            var processedDirectories = new List<string>();
            try
            {
                var searchOption = flow.IncludeSubdirectories
                    ? SearchOption.AllDirectories
                    : SearchOption.TopDirectoryOnly;
                var directories = Directory.EnumerateDirectories(flow.DirectoryPath, "*", searchOption)
                    .OrderBy(path => path.Length)
                    .ToList();
                foreach (var directory in directories)
                {
                    if (firstScan)
                    {
                        known.Add(directory);
                        continue;
                    }

                    if (known.Contains(directory))
                    {
                        continue;
                    }

                    known.Add(directory);
                    if (processedDirectories.Any(parent => IsUnder(directory, parent)))
                    {
                        continue;
                    }

                    if (MatchesName(Path.GetFileName(directory), flow.NameRegex))
                    {
                        if (CanProcessDirectories(flow))
                        {
                            processedDirectories.Add(directory);
                            Run(flow, directory);
                        }
                    }
                }

                var files = Directory.EnumerateFiles(flow.DirectoryPath, "*", searchOption);
                foreach (var file in files)
                {
                    if (firstScan)
                    {
                        known.Add(file);
                        continue;
                    }

                    if (known.Contains(file))
                    {
                        continue;
                    }

                    known.Add(file);
                    if (processedDirectories.Any(parent => IsUnder(file, parent)))
                    {
                        continue;
                    }

                    if (MatchesName(Path.GetFileName(file), flow.NameRegex))
                    {
                        Run(flow, file);
                    }
                }

                known.RemoveWhere(path => !File.Exists(path) && !Directory.Exists(path));
            }
            catch (Exception ex)
            {
                flow.LastResult = "监控目录失败：" + ex.Message;
                flow.LastRunAt = DateTime.Now;
                _changed?.Invoke();
            }
        }

        private static bool IsUnder(string path, string directory)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(directory))
            {
                return false;
            }

            return path.StartsWith(directory.TrimEnd(Path.DirectorySeparatorChar) +
                                   Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesName(string name, string regex)
        {
            return string.IsNullOrWhiteSpace(regex) || Regex.IsMatch(name ?? string.Empty, regex);
        }

        private void FileBoxesOnItemsAdded(object sender, FileBoxItemsAddedEventArgs e)
        {
            if (e?.Box == null || e.Items == null || e.Items.Count == 0) return;
            foreach (var flow in Flows.Where(x => x != null && x.Enabled &&
                                                  x.TriggerType == FlowTriggerType.Container &&
                                                  x.ContainerId == e.Box.Id).ToList())
            {
                foreach (var item in e.Items)
                {
                    Run(flow, _fileBoxes.GetFullPath(e.Box, item), e.Box, item);
                }
            }
        }

        private static string UniqueDestination(string directory, string fileName)
        {
            var candidate = Path.Combine(directory, fileName);
            if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
            var stem = Path.GetFileNameWithoutExtension(fileName);
            var extension = Path.GetExtension(fileName);
            for (var index = 2; index < 10000; index++)
            {
                candidate = Path.Combine(directory, stem + " (" + index + ")" + extension);
                if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
            }

            return Path.Combine(directory, Guid.NewGuid().ToString("N") + extension);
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

        private sealed class FlowContext
        {
            public string FilePath { get; set; }
            public string Text { get; set; }
            public FileBox SourceBox { get; set; }
            public FileBoxItem SourceItem { get; set; }
        }
    }
}
