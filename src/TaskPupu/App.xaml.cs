using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TaskPupu.Core.Models;
using TaskPupu.Core.Services;
using TaskPupu.Services;
using TaskPupu.ViewModels;
using TaskPupu.Views;

namespace TaskPupu
{
    public partial class App : Application
    {
        private Mutex _singleInstanceMutex;
        private AppLogger _logger;

        private static void OnAnyWindowLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is Window window)
            {
                FramelessWindowHelper.Attach(window);
            }
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
                new RoutedEventHandler(OnAnyWindowLoaded));
            DragPreviewAlignment.Install();
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
            {
                if (args.ExceptionObject is Exception exception)
                {
                    _logger?.Error("未处理的异常。", exception);
                }
            };

            var screenshotIndex = Array.IndexOf(e.Args, "--screenshot");
            if (screenshotIndex >= 0)
            {
                await RunScreenshotModeAsync(e.Args, screenshotIndex);
                return;
            }

            if (!AcquireSingleInstance())
            {
                MessageBox.Show(
                    "任务噗噗已经在运行了。\n\n请在任务栏中切换回已经打开的窗口。",
                    "任务噗噗",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                Shutdown();
                return;
            }

            try
            {
                var paths = AppPaths.CreateDefault();
                paths.EnsureDirectories();
                _logger = new AppLogger(paths.LogFile);
                _logger.Info("应用启动。数据目录：" + paths.DataRoot);
                try
                {
                    RichTextEditor.Prewarm();
                }
                catch
                {
                    // Rich text editor falls back to plain text if prewarm fails.
                }

                var repository = new TaskRepository(paths, _logger);
                var load = repository.Load();
                ThemeManager.Apply(load.Data.Settings?.Theme ?? ThemeMode.Auto);

                var dialogs = new DialogService();
                var attachments = new AttachmentService(paths, _logger);
                var backups = new BackupService(paths, repository, attachments, _logger);
                var viewModel = new MainViewModel(repository, attachments, backups, dialogs, _logger, load);

                var savedWidth = load.Data.Settings?.WindowWidth ?? 1600;
                if (savedWidth < 1360)
                {
                    savedWidth = 1600;
                }

                var width = Math.Max(1180, Math.Min(savedWidth, SystemParameters.WorkArea.Width));
                var height = Math.Max(720, Math.Min(load.Data.Settings?.WindowHeight ?? 940, SystemParameters.WorkArea.Height));
                var window = new MainWindow
                {
                    DataContext = viewModel,
                    Width = width,
                    Height = height
                };

                MainWindow = window;
                window.Show();
            }
            catch (Exception ex)
            {
                _logger?.Error("应用启动失败。", ex);
                MessageBox.Show(
                    "任务噗噗启动失败：" + Environment.NewLine + Environment.NewLine + ex.Message,
                    "任务噗噗",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Shutdown(1);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _logger?.Info("应用退出。");
            if (_singleInstanceMutex != null)
            {
                try
                {
                    _singleInstanceMutex.ReleaseMutex();
                }
                catch
                {
                    // The mutex may already have been released.
                }

                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }

            base.OnExit(e);
        }

        private bool AcquireSingleInstance()
        {
            _singleInstanceMutex = new Mutex(true, @"Local\TaskPupu.SingleInstance", out var created);
            if (created)
            {
                return true;
            }

            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            return false;
        }

        private async Task RunScreenshotModeAsync(string[] args, int screenshotIndex)
        {
            string outputPath = null;
            if (screenshotIndex + 1 < args.Length)
            {
                outputPath = args[screenshotIndex + 1];
            }

            if (string.IsNullOrWhiteSpace(outputPath))
            {
                outputPath = Path.Combine(Path.GetTempPath(), "TaskPupu-preview.png");
            }

            try
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TASKPUPU_DATA_DIR")))
                {
                    var tempData = Path.Combine(Path.GetTempPath(), "TaskPupu-screenshot-" + Guid.NewGuid().ToString("N"));
                    Environment.SetEnvironmentVariable("TASKPUPU_DATA_DIR", tempData);
                }

                var paths = AppPaths.CreateDefault();
                paths.EnsureDirectories();
                _logger = new AppLogger(paths.LogFile);
                var repository = new TaskRepository(paths, _logger);
                var load = repository.Load();

                var themeOverride = GetArgValue(args, "--theme");
                var theme = load.Data.Settings?.Theme ?? ThemeMode.Auto;
                if (string.Equals(themeOverride, "light", StringComparison.OrdinalIgnoreCase))
                {
                    theme = ThemeMode.Light;
                }
                else if (string.Equals(themeOverride, "dark", StringComparison.OrdinalIgnoreCase))
                {
                    theme = ThemeMode.Dark;
                }

                ThemeManager.Apply(theme);

                var dialogs = new DialogService();
                var attachments = new AttachmentService(paths, _logger);
                var backups = new BackupService(paths, repository, attachments, _logger);
                var viewModel = new MainViewModel(repository, attachments, backups, dialogs, _logger, load);

                var viewArg = GetArgValue(args, "--view");
                if (!string.IsNullOrWhiteSpace(viewArg) &&
                    Enum.TryParse<TaskViewKind>(viewArg, true, out var viewKind))
                {
                    viewModel.NavigateTo(viewKind, null);
                }

                if (HasFlag(args, "--detail"))
                {
                    var task = viewModel.Tasks.FirstOrDefault(x => x.Attachments.Count > 0)
                               ?? viewModel.Tasks.FirstOrDefault();
                    if (task != null)
                    {
                        viewModel.OpenTask(task);
                    }
                }

                var width = ParseInt(GetArgValue(args, "--width"), 1280);
                var height = ParseInt(GetArgValue(args, "--height"), 820);
                var window = new MainWindow
                {
                    DataContext = viewModel,
                    Width = width,
                    Height = height,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    ShowInTaskbar = false,
                    Left = -20000,
                    Top = -20000
                };

                MainWindow = window;
                window.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                await Task.Delay(700);
                if (HasFlag(args, "--detail-end"))
                {
                    window.ScrollDetailToEnd();
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    await Task.Delay(350);
                }

                window.RenderScreenshot(outputPath);
                window.Close();
                Shutdown(0);
            }
            catch (Exception ex)
            {
                _logger?.Error("生成截图失败。", ex);
                try
                {
                    File.WriteAllText(
                        Path.Combine(Path.GetTempPath(), "TaskPupu-screenshot-error.txt"),
                        ex.ToString());
                }
                catch
                {
                    // Ignore.
                }

                Shutdown(1);
            }
        }

        private static string GetArgValue(string[] args, string name)
        {
            var index = Array.IndexOf(args, name);
            if (index < 0 || index + 1 >= args.Length)
            {
                return null;
            }

            return args[index + 1];
        }

        private static bool HasFlag(string[] args, string name)
        {
            return args.Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
        }

        private static int ParseInt(string value, int fallback)
        {
            return int.TryParse(value, out var parsed) && parsed >= 640 ? parsed : fallback;
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            _logger?.Error("界面线程未处理异常。", e.Exception);
            try
            {
                MessageBox.Show(
                    "任务噗噗遇到一个小问题，但会尽量继续运行。" + Environment.NewLine +
                    Environment.NewLine + e.Exception.Message,
                    "任务噗噗",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch
            {
                // Ignore.
            }

            e.Handled = true;
        }
    }
}
