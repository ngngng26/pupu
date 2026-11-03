using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace TaskPupu.Core.Services
{
    public static class MuseScoreHelper
    {
        public static bool TryOpen(string scorePath, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(scorePath) || !File.Exists(scorePath))
            {
                error = "乐谱文件不存在。";
                return false;
            }

            var executable = FindExecutable();
            if (string.IsNullOrWhiteSpace(executable))
            {
                error = "没有找到 MuseScore，请先安装 MuseScore 4。";
                return false;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = executable,
                    Arguments = "\"" + scorePath + "\"",
                    WorkingDirectory = Path.GetDirectoryName(executable) ?? string.Empty,
                    UseShellExecute = false
                });
                return true;
            }
            catch (Exception ex)
            {
                error = "启动 MuseScore 失败：" + ex.Message;
                return false;
            }
        }

        public static string FindExecutable()
        {
            try
            {
                using (var extension = Registry.ClassesRoot.OpenSubKey(".mscz"))
                {
                    var progId = extension?.GetValue(null) as string;
                    if (!string.IsNullOrWhiteSpace(progId))
                    {
                        using (var commandKey = Registry.ClassesRoot.OpenSubKey(progId + "\\shell\\open\\command"))
                        {
                            var command = commandKey?.GetValue(null) as string;
                            var fromCommand = ExtractExecutable(command);
                            if (!string.IsNullOrWhiteSpace(fromCommand) && File.Exists(fromCommand))
                            {
                                return fromCommand;
                            }
                        }
                    }
                }
            }
            catch
            {
                // Fall back to known installation folders below.
            }

            try
            {
                using (var appPath = Registry.LocalMachine.OpenSubKey(
                    "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\App Paths\\MuseScore4.exe"))
                {
                    var value = appPath?.GetValue(null) as string;
                    if (!string.IsNullOrWhiteSpace(value) && File.Exists(value))
                    {
                        return value;
                    }
                }
            }
            catch
            {
                // Ignore registry access failures.
            }

            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var programW6432 = Environment.GetEnvironmentVariable("ProgramW6432");
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var candidates = new[]
            {
                Path.Combine(programFiles, "MuseScore 4", "bin", "MuseScore4.exe"),
                Path.Combine(programFilesX86, "MuseScore 4", "bin", "MuseScore4.exe"),
                Path.Combine(programW6432 ?? string.Empty, "MuseScore 4", "bin", "MuseScore4.exe"),
                Path.Combine(localAppData, "Programs", "MuseScore 4", "bin", "MuseScore4.exe"),
                Path.Combine(programFiles, "MuseScore 3", "bin", "MuseScore3.exe"),
                Path.Combine(programFilesX86, "MuseScore 3", "bin", "MuseScore3.exe"),
                Path.Combine(programW6432 ?? string.Empty, "MuseScore 3", "bin", "MuseScore3.exe")
            };
            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        private static string ExtractExecutable(string command)
        {
            if (string.IsNullOrWhiteSpace(command))
            {
                return string.Empty;
            }

            var trimmed = command.Trim();
            if (trimmed.StartsWith("\"", StringComparison.Ordinal))
            {
                var end = trimmed.IndexOf('"', 1);
                return end > 1 ? trimmed.Substring(1, end - 1) : string.Empty;
            }

            var space = trimmed.IndexOf(' ');
            return space > 0 ? trimmed.Substring(0, space) : trimmed;
        }
    }
}
