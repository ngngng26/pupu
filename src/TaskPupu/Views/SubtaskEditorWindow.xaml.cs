using System;
using System.Windows;
using TaskPupu.Core.Models;
using TaskPupu.Services;

namespace TaskPupu.Views
{
    public partial class SubtaskEditorWindow : Window
    {
        private readonly Subtask _subtask;
        private string _html;
        private string _plain;

        public SubtaskEditorWindow(Subtask subtask)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _subtask = subtask ?? throw new ArgumentNullException(nameof(subtask));
            Title = "编辑子任务 · " + (_subtask.Title ?? string.Empty);
            TitleBox.Text = _subtask.Title ?? string.Empty;
            DoneBox.IsChecked = _subtask.IsDone;
            _html = _subtask.Details ?? string.Empty;
            _plain = _subtask.DetailsPlain ?? string.Empty;
            Editor.ContentChanged += EditorOnContentChanged;
            Loaded += (s, e) =>
            {
                Editor.LoadContent(_html, _plain);
                TitleBox.Focus();
                TitleBox.SelectAll();
            };
        }

        private void EditorOnContentChanged(object sender, RichTextChangedEventArgs e)
        {
            _html = e.Html ?? string.Empty;
            _plain = e.Text ?? string.Empty;
        }

        private void SaveOnClick(object sender, RoutedEventArgs e)
        {
            var title = (TitleBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                StatusText.Text = "子任务标题不能为空。";
                TitleBox.Focus();
                return;
            }

            _subtask.Title = title;
            _subtask.IsDone = DoneBox.IsChecked == true;
            _subtask.Details = _html ?? string.Empty;
            _subtask.DetailsPlain = _plain ?? string.Empty;
            DialogResult = true;
            Close();
        }

        private void CancelOnClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
