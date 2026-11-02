using System;
using System.IO;

namespace TaskPupu.Core.Services
{
    public sealed class AppPaths
    {
        public string DataRoot { get; }
        public string DataFile => Path.Combine(DataRoot, "data.json");
        public string BackupFile => Path.Combine(DataRoot, "data.json.bak");
        public string FilesRoot => Path.Combine(DataRoot, "files");
        public string BackupsRoot => Path.Combine(DataRoot, "backups");
        public string LogsRoot => Path.Combine(DataRoot, "logs");
        public string LogFile => Path.Combine(LogsRoot, "app.log");

        public AppPaths(string dataRoot)
        {
            if (string.IsNullOrWhiteSpace(dataRoot))
            {
                throw new ArgumentException("数据目录不能为空。", nameof(dataRoot));
            }

            DataRoot = Path.GetFullPath(dataRoot);
        }

        public static AppPaths CreateDefault()
        {
            var overridePath = Environment.GetEnvironmentVariable("TASKPUPU_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(overridePath))
            {
                var overridden = new AppPaths(overridePath);
                if (!CanWrite(overridden.DataRoot))
                {
                    throw new IOException("指定的任务噗噗数据目录不可写：" + overridden.DataRoot);
                }

                return overridden;
            }

            // Prefer the normal per-user location. When the process is sandboxed or
            // runs from a restricted profile, fall back to a portable data folder
            // next to the executable so the app still starts with usable storage.
            var candidates = new System.Collections.Generic.List<string>();
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(local))
            {
                candidates.Add(Path.Combine(local, "TaskPupu"));
            }

            var executableDirectory = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrWhiteSpace(executableDirectory))
            {
                candidates.Add(Path.Combine(executableDirectory, "TaskPupuData"));
            }

            var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (!string.IsNullOrWhiteSpace(roaming))
            {
                candidates.Add(Path.Combine(roaming, "TaskPupu"));
            }

            candidates.Add(Path.Combine(Path.GetTempPath(), "TaskPupu"));

            foreach (var candidate in candidates)
            {
                if (CanWrite(candidate))
                {
                    return new AppPaths(candidate);
                }
            }

            throw new IOException(
                "找不到可写的数据目录。已尝试：" + Environment.NewLine +
                string.Join(Environment.NewLine, candidates));
        }

        private static bool CanWrite(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                var probe = Path.Combine(path, ".write-test-" + Guid.NewGuid().ToString("N"));
                using (File.Create(probe))
                {
                }

                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void EnsureDirectories()
        {
            Directory.CreateDirectory(DataRoot);
            Directory.CreateDirectory(FilesRoot);
            Directory.CreateDirectory(BackupsRoot);
            Directory.CreateDirectory(LogsRoot);
        }
    }

    public sealed class AppLogger
    {
        private readonly object _gate = new object();
        private readonly string _path;

        public AppLogger(string path)
        {
            _path = path;
        }

        public void Info(string message)
        {
            Write("INFO", message);
        }

        public void Error(string message, Exception exception = null)
        {
            Write("ERROR", exception == null ? message : message + Environment.NewLine + exception);
        }

        private void Write(string level, string message)
        {
            if (string.IsNullOrWhiteSpace(_path))
            {
                return;
            }

            try
            {
                lock (_gate)
                {
                    var directory = Path.GetDirectoryName(_path);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    var info = new FileInfo(_path);
                    if (info.Exists && info.Length > 1024 * 1024)
                    {
                        var old = _path + ".old";
                        try
                        {
                            if (File.Exists(old)) File.Delete(old);
                            File.Move(_path, old);
                        }
                        catch
                        {
                            // Logging must never take the app down.
                        }
                    }

                    File.AppendAllText(
                        _path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + level + "] " + message + Environment.NewLine);
                }
            }
            catch
            {
                // Ignore logging failures.
            }
        }
    }
}
