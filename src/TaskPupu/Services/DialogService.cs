using System;
using System.Linq;
using System.Windows;
using Microsoft.Win32;
using TaskPupu.Views;

namespace TaskPupu.Services
{
    public sealed class DialogService : IDialogService
    {
        public string[] PickFiles()
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择要关联到任务的文件",
                Filter = "所有文件|*.*",
                Multiselect = true,
                CheckFileExists = true
            };
            return dialog.ShowDialog(GetOwner()) == true ? dialog.FileNames : Array.Empty<string>();
        }

        public string PickBackupToSave(string suggestedFileName)
        {
            var dialog = new SaveFileDialog
            {
                Title = "导出完整备份",
                Filter = "任务噗噗备份 (*.zip)|*.zip|所有文件|*.*",
                DefaultExt = ".zip",
                AddExtension = true,
                FileName = suggestedFileName,
                OverwritePrompt = true
            };
            return dialog.ShowDialog(GetOwner()) == true ? dialog.FileName : null;
        }

        public string PickBackupToOpen()
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择任务噗噗备份",
                Filter = "任务噗噗备份 (*.zip)|*.zip|所有文件|*.*",
                CheckFileExists = true,
                Multiselect = false
            };
            return dialog.ShowDialog(GetOwner()) == true ? dialog.FileName : null;
        }

        public string PickRelocateFile(string fileName)
        {
            var dialog = new OpenFileDialog
            {
                Title = "重新定位文件",
                Filter = "所有文件|*.*",
                CheckFileExists = true,
                FileName = fileName
            };
            return dialog.ShowDialog(GetOwner()) == true ? dialog.FileName : null;
        }

        public bool Confirm(string title, string message, string confirmText, bool danger = false)
        {
            var owner = GetOwner();
            var dialog = new ConfirmDialog(title, message, confirmText, danger, true);
            if (owner != null)
            {
                dialog.Owner = owner;
            }
            else
            {
                dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            dialog.ShowDialog();
            return dialog.Confirmed;
        }

        public void ShowMessage(string title, string message)
        {
            var owner = GetOwner();
            var dialog = new ConfirmDialog(title, message, "知道了", false, false);
            if (owner != null)
            {
                dialog.Owner = owner;
            }
            else
            {
                dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            dialog.ShowDialog();
        }

        private static Window GetOwner()
        {
            var app = Application.Current;
            if (app == null)
            {
                return null;
            }

            return app.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive)
                   ?? app.MainWindow
                   ?? app.Windows.OfType<Window>().FirstOrDefault();
        }
    }
}
