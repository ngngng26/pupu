using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using TaskPupu.Core.Models;
using TaskPupu.Core.Services;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class FlowWindow : Window, INotifyPropertyChanged
    {
        private static FlowWindow _instance;
        private readonly MainViewModel _viewModel;
        private FlowDefinition _selectedFlow;
        private string _statusText = "创建一个自动整理流程，添加触发条件和执行节点。";

        public FlowWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            TutorialWindow.RepairSampleData(_viewModel);
            DataContext = this;
            TriggerTypeOptions = new ObservableCollection<FlowTriggerOption>
            {
                new FlowTriggerOption { Value = FlowTriggerType.Manual, Label = "手动触发" },
                new FlowTriggerOption { Value = FlowTriggerType.Directory, Label = "目录监控" },
                new FlowTriggerOption { Value = FlowTriggerType.Container, Label = "收纳盒监控" },
                new FlowTriggerOption { Value = FlowTriggerType.Schedule, Label = "定时触发" }
            };
            ActionTypeOptions = new ObservableCollection<FlowActionOption>
            {
                new FlowActionOption { Value = FlowActionType.MoveFile, Label = "移动文件" },
                new FlowActionOption { Value = FlowActionType.MapFile, Label = "收入收纳盒" },
                new FlowActionOption { Value = FlowActionType.RegexRename, Label = "正则重命名" },
                new FlowActionOption { Value = FlowActionType.ReadText, Label = "读取文本" },
                new FlowActionOption { Value = FlowActionType.IfCondition, Label = "条件判断" },
                new FlowActionOption { Value = FlowActionType.ShowMessage, Label = "显示提示" },
                new FlowActionOption { Value = FlowActionType.CreateFileBox, Label = "新建收纳盒" },
                new FlowActionOption { Value = FlowActionType.RenameFileBox, Label = "重命名收纳盒" },
                new FlowActionOption { Value = FlowActionType.RunProgram, Label = "运行程序" }
            };
            RegexPresetOptions = new ObservableCollection<RegexPreset>
            {
                new RegexPreset { Label = "选择预设…", Pattern = null },
                new RegexPreset { Label = "全部文件", Pattern = ".*" },
                new RegexPreset { Label = "图片", Pattern = @".*\.(png|jpe?g|gif|bmp|tiff)$" },
                new RegexPreset { Label = "文档", Pattern = @".*\.(pdf|docx?|xlsx?|pptx?)$" },
                new RegexPreset { Label = "压缩包", Pattern = @".*\.(zip|rar|7z)$" },
                new RegexPreset { Label = "音视频", Pattern = @".*\.(mp3|wav|flac|mp4|mov|mkv)$" }
            };
            RenamePresetOptions = new ObservableCollection<RegexPreset>
            {
                new RegexPreset { Label = "选择预设…", Pattern = null },
                new RegexPreset { Label = "空格改成下划线", Pattern = @"\s+", Replacement = "_" },
                new RegexPreset { Label = "删除括号内容", Pattern = @"\s*[（(].*?[）)]", Replacement = "" },
                new RegexPreset { Label = "去掉末尾“副本”", Pattern = @"\s*[-_]?\s*副本$", Replacement = "" },
                new RegexPreset { Label = "去掉开头日期", Pattern = @"^\d{4}[-_年]\d{1,2}[-_月]\d{1,2}日?[-_ ]*", Replacement = "" },
                new RegexPreset { Label = "保持原名（示例）", Pattern = "^(.+)$", Replacement = "$1" }
            };
            ConditionFieldOptions = new ObservableCollection<FlowConditionFieldOption>
            {
                new FlowConditionFieldOption { Value = FlowConditionField.FileName, Label = "文件名" },
                new FlowConditionFieldOption { Value = FlowConditionField.FilePath, Label = "完整路径" },
                new FlowConditionFieldOption { Value = FlowConditionField.FileExtension, Label = "扩展名" },
                new FlowConditionFieldOption { Value = FlowConditionField.FileExists, Label = "文件存在" },
                new FlowConditionFieldOption { Value = FlowConditionField.Text, Label = "读取的文本" }
            };
            ConditionOperationOptions = new ObservableCollection<FlowConditionOption>
            {
                new FlowConditionOption { Value = FlowConditionOperation.Exists, Label = "存在" },
                new FlowConditionOption { Value = FlowConditionOperation.Equals, Label = "等于" },
                new FlowConditionOption { Value = FlowConditionOperation.NotEquals, Label = "不等于" },
                new FlowConditionOption { Value = FlowConditionOperation.Contains, Label = "包含" },
                new FlowConditionOption { Value = FlowConditionOperation.Matches, Label = "正则匹配" },
                new FlowConditionOption { Value = FlowConditionOperation.IsTrue, Label = "为真" }
            };
            Loaded += (s, e) =>
            {
                if (SelectedFlow == null && Flows.Count > 0) SelectedFlow = Flows[0];
            };
            Closing += (s, e) => _viewModel.SaveFlows();
            _viewModel.FlowEngine.FlowCompleted += FlowEngineOnFlowCompleted;
            _viewModel.FlowEngine.Message += FlowEngineOnMessage;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<FlowDefinition> Flows => _viewModel.Flows;
        public ObservableCollection<FileBox> Boxes => _viewModel.FileBoxes;
        public ObservableCollection<FlowTriggerOption> TriggerTypeOptions { get; }
        public ObservableCollection<FlowActionOption> ActionTypeOptions { get; }
        public ObservableCollection<FlowConditionFieldOption> ConditionFieldOptions { get; }
        public ObservableCollection<FlowConditionOption> ConditionOperationOptions { get; }
        public ObservableCollection<RegexPreset> RegexPresetOptions { get; }
        public ObservableCollection<RegexPreset> RenamePresetOptions { get; }

        public FlowDefinition SelectedFlow
        {
            get => _selectedFlow;
            set
            {
                if (ReferenceEquals(_selectedFlow, value)) return;
                _selectedFlow = value;
                OnPropertyChanged(nameof(SelectedFlow));
                OnPropertyChanged(nameof(HasSelectedFlow));
            }
        }

        public bool HasSelectedFlow => SelectedFlow != null;

        public string StatusText
        {
            get => _statusText;
            set
            {
                if (string.Equals(_statusText, value, StringComparison.Ordinal)) return;
                _statusText = value;
                OnPropertyChanged(nameof(StatusText));
            }
        }

        public static void Show(MainViewModel viewModel, Window owner)
        {
            if (_instance != null)
            {
                if (_instance.WindowState == WindowState.Minimized) _instance.WindowState = WindowState.Normal;
                _instance.Activate();
                return;
            }

            _instance = new FlowWindow(viewModel) { Owner = owner };
            _instance.Closed += (s, e) => _instance = null;
            _instance.Show();
        }

        private void TutorialOnClick(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
            {
                TutorialWindow.Show(_viewModel, this);
            }
        }

        private void AddFlowOnClick(object sender, RoutedEventArgs e)
        {
            var flow = new FlowDefinition
            {
                Name = "自动整理 " + (Flows.Count + 1),
                Enabled = true,
                TriggerType = FlowTriggerType.Manual
            };
            flow.Actions.Add(new FlowAction { Type = FlowActionType.MapFile });
            Flows.Add(flow);
            SelectedFlow = flow;
            _viewModel.SaveFlows();
            StatusText = "已新建自动整理：" + flow.Name;
        }

        private void DeleteFlowOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedFlow == null) return;
            var flow = SelectedFlow;
            var confirm = new ConfirmDialog("删除自动整理", "确定删除“" + flow.Name + "”吗？", "删除", true, true)
            {
                Owner = this
            };
            if (confirm.ShowDialog() != true || !confirm.Confirmed) return;
            var index = Flows.IndexOf(flow);
            Flows.Remove(flow);
            SelectedFlow = Flows.Count == 0 ? null : Flows[Math.Max(0, Math.Min(index, Flows.Count - 1))];
            _viewModel.SaveFlows();
            StatusText = "已删除自动整理。";
        }

        private void RunOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedFlow == null) return;
            var result = SelectedFlow.TriggerType == FlowTriggerType.Directory
                ? _viewModel.FlowEngine.RunDirectoryOnce(SelectedFlow)
                : _viewModel.FlowEngine.Run(SelectedFlow);
            StatusText = result.Success ? "运行完成：" + result.Message : result.Message;
        }

        private void AddActionOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedFlow == null) return;
            SelectedFlow.Actions.Add(new FlowAction { Type = FlowActionType.MapFile });
            StatusText = "已添加执行节点。";
        }

        private void RemoveActionOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedFlow == null) return;
            if ((sender as FrameworkElement)?.DataContext is FlowAction action)
            {
                SelectedFlow.Actions.Remove(action);
                StatusText = "已删除执行节点。";
            }
        }

        private void NameRegexPresetOnChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SelectedFlow == null || !(sender is ComboBox combo) ||
                !(combo.SelectedItem is RegexPreset preset) ||
                string.IsNullOrEmpty(preset.Pattern))
            {
                return;
            }

            SelectedFlow.NameRegex = preset.Pattern;
            StatusText = "已套用文件预设：" + preset.Label;
        }

        private void RenamePresetOnChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!(sender is ComboBox combo) || !(combo.DataContext is FlowAction action) ||
                !(combo.SelectedItem is RegexPreset preset) ||
                string.IsNullOrEmpty(preset.Pattern))
            {
                return;
            }

            action.Pattern = preset.Pattern;
            action.Replacement = preset.Replacement ?? string.Empty;
            StatusText = "已套用重命名预设：" + preset.Label;
        }

        private void BrowseDirectoryOnClick(object sender, RoutedEventArgs e)
        {
            if (SelectedFlow == null) return;
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择要监控的目录",
                ShowNewFolderButton = false
            })
            {
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    SelectedFlow.DirectoryPath = dialog.SelectedPath;
                    StatusText = "已选择监控文件夹：" + dialog.SelectedPath;
                }
            }
        }

        private void BrowseExecutableOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not FlowAction action) return;
            var dialog = new OpenFileDialog
            {
                Title = "选择要运行的程序",
                Filter = "程序|*.exe;*.bat;*.cmd|所有文件|*.*"
            };
            if (dialog.ShowDialog(this) == true)
            {
                action.Executable = dialog.FileName;
                StatusText = "已选择程序：" + dialog.FileName;
            }
        }

        private void BrowseSourceFileOnClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not FlowAction action) return;
            var dialog = new OpenFileDialog
            {
                Title = "选择源文件",
                Filter = "所有文件|*.*"
            };
            if (dialog.ShowDialog(this) == true)
            {
                action.SourcePath = dialog.FileName;
                StatusText = "已选择源文件：" + dialog.FileName;
            }
        }

        private void FlowEngineOnFlowCompleted(object sender, FlowDefinition flow)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => FlowEngineOnFlowCompleted(sender, flow)));
                return;
            }

            if (flow != null)
            {
                StatusText = flow.Name + "：" + flow.LastResult;
            }
        }

        private void FlowEngineOnMessage(object sender, FlowMessageEventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => FlowEngineOnMessage(sender, e)));
                return;
            }

            StatusText = (e.Title ?? "自动整理") + "：" + e.Message;
        }

        private void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class FlowTriggerOption
    {
        public FlowTriggerType Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class FlowActionOption
    {
        public FlowActionType Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class FlowConditionFieldOption
    {
        public FlowConditionField Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class FlowConditionOption
    {
        public FlowConditionOperation Value { get; set; }
        public string Label { get; set; }
        public override string ToString() => Label;
    }

    public sealed class RegexPreset
    {
        public string Label { get; set; }
        public string Pattern { get; set; }
        public string Replacement { get; set; }
        public override string ToString() => Label;
    }
}
