using System;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using TaskPupu.Core.Models;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class TutorialWindow : Window
    {
        private static TutorialWindow _instance;
        private readonly MainViewModel _viewModel;

        public TutorialWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            Loaded += (s, e) =>
            {
                RepairSampleData(_viewModel);
                if (ExampleStatusText != null)
                {
                    ExampleStatusText.Text = "示例流程默认禁用；创建或修复后请先检查目录和动作，再手动运行。";
                }
            };
        }

        private static string EnsureDemoImage(string dataRoot)
        {
            var folder = Path.Combine(dataRoot, "tutorial", "downloads");
            Directory.CreateDirectory(folder);
            var image = Path.Combine(folder, "示例图片.png");
            if (!File.Exists(image))
            {
                using (var bitmap = new Bitmap(480, 300))
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(Color.FromArgb(47, 124, 246));
                    using (var font = new System.Drawing.Font("Microsoft YaHei UI", 28f, System.Drawing.FontStyle.Bold))
                    using (var brush = new SolidBrush(Color.White))
                    {
                        graphics.DrawString("示例图片", font, brush, 100, 120);
                    }
                    bitmap.Save(image, ImageFormat.Png);
                }
            }

            return folder;
        }

        public static void RepairSampleData(MainViewModel viewModel)
        {
            if (viewModel == null) return;
            var flow = viewModel.Flows.FirstOrDefault(x =>
                string.Equals(x.Name, "示例：下载图片收入收纳盒", StringComparison.Ordinal));
            if (flow == null) return;
            var realDownloads = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (!string.IsNullOrWhiteSpace(flow.DirectoryPath) &&
                !string.Equals(flow.DirectoryPath, realDownloads, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            flow.DirectoryPath = EnsureDemoImage(viewModel.DataRoot);
            flow.NameRegex = @"\.(png|jpe?g|gif|bmp|tiff)$";
            viewModel.SaveFlows();
        }

        public static void Show(MainViewModel viewModel, Window owner)
        {
            if (_instance != null)
            {
                if (_instance.WindowState == WindowState.Minimized) _instance.WindowState = WindowState.Normal;
                _instance.Activate();
                return;
            }

            _instance = new TutorialWindow(viewModel) { Owner = owner };
            _instance.Closed += (s, e) => _instance = null;
            _instance.Show();
        }

        private void CreateExamplesOnClick(object sender, RoutedEventArgs e)
        {
            var box = _viewModel.FileBoxes.FirstOrDefault(x =>
                string.Equals(x.Name, "示例 · 图片收集", StringComparison.Ordinal));
            var createdBox = box == null;
            if (box == null)
            {
                box = new FileBox
                {
                    Name = "示例 · 图片收集",
                    Color = "#4C8DFF",
                    IconSize = 76
                };
                _viewModel.FileBoxes.Add(box);
                _viewModel.SaveFileBoxes();
            }

            var createdFlows = 0;
            var demoFolder = EnsureDemoImage(_viewModel.DataRoot);

            var imageFlowName = "示例：下载图片收入收纳盒";
            var existingImageFlow = _viewModel.Flows.FirstOrDefault(x =>
                string.Equals(x.Name, imageFlowName, StringComparison.Ordinal));
            var realDownloads = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (existingImageFlow != null &&
                (string.IsNullOrWhiteSpace(existingImageFlow.DirectoryPath) ||
                 string.Equals(existingImageFlow.DirectoryPath, realDownloads,
                     StringComparison.OrdinalIgnoreCase)))
            {
                existingImageFlow.DirectoryPath = demoFolder;
                existingImageFlow.NameRegex = @"\.(png|jpe?g|gif|bmp|tiff)$";
            }

            if (existingImageFlow == null)
            {
                var flow = new FlowDefinition
                {
                    Name = imageFlowName,
                    Enabled = false,
                    TriggerType = FlowTriggerType.Directory,
                    DirectoryPath = demoFolder,
                    MonitorEvent = FlowMonitorEvent.Added,
                    NameRegex = @"\.(png|jpe?g|gif|bmp|tiff)$",
                    IntervalSeconds = 30
                };
                flow.Actions.Add(new FlowAction
                {
                    Type = FlowActionType.MapFile,
                    DestinationContainerId = box.Id
                });
                _viewModel.Flows.Add(flow);
                createdFlows++;
            }

            var reminderFlowName = "示例：每天整理提醒";
            if (!_viewModel.Flows.Any(x => string.Equals(x.Name, reminderFlowName, StringComparison.Ordinal)))
            {
                var flow = new FlowDefinition
                {
                    Name = reminderFlowName,
                    Enabled = false,
                    TriggerType = FlowTriggerType.Schedule,
                    ScheduleHour = 18,
                    ScheduleMinute = 0
                };
                flow.Actions.Add(new FlowAction
                {
                    Type = FlowActionType.ShowMessage,
                    Message = "该整理今天的文件了：把下载目录里的资料收进收纳盒。"
                });
                _viewModel.Flows.Add(flow);
                createdFlows++;
            }

            _viewModel.SaveFlows();
            _viewModel.SaveFileBoxes();
            var lines = new System.Collections.Generic.List<string>();
            lines.Add(createdBox ? "已创建收纳盒“示例 · 图片收集”。" : "示例收纳盒已存在，未重复创建。");
            lines.Add(createdFlows > 0
                ? "已创建 " + createdFlows + " 个示例流程，默认禁用。"
                : "示例流程已存在，未重复创建。");
            lines.Add("示例图片和示例目录已准备好，不会读取真实下载目录。");
            lines.Add("示例目录：" + demoFolder);
            lines.Add("在自动整理中打开“示例：下载图片收入收纳盒”，点击“运行”即可复制示例图片。");
            if (ExampleStatusText != null)
            {
                ExampleStatusText.Text = string.Join("\n", lines);
            }
        }

        private void OpenBoxesOnClick(object sender, RoutedEventArgs e)
        {
            FileBoxWindow.Show(_viewModel, this);
        }

        private void OpenFlowsOnClick(object sender, RoutedEventArgs e)
        {
            FlowWindow.Show(_viewModel, this);
        }

        private void OpenFullGuideOnClick(object sender, RoutedEventArgs e)
        {
            UserGuideWindow.Show(_viewModel, this);
        }

        private void CloseOnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
