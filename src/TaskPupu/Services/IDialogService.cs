using System;
using TaskPupu.Core.Models;

namespace TaskPupu.Services
{
    public interface IDialogService
    {
        string[] PickFiles();
        string PickBackupToSave(string suggestedFileName);
        string PickBackupToOpen();
        string PickRelocateFile(string fileName);
        bool Confirm(string title, string message, string confirmText, bool danger = false);
        void ShowMessage(string title, string message);
    }
}
