using System;
using System.Net;
using System.Text;
using System.Windows;
using TaskPupu.Core.Models;

namespace TaskPupu.Services
{
    /// <summary>
    /// Copies internal note/task links as both plain text and clipboard HTML.
    /// Rich text editors receive the HTML variant and show the item title as a
    /// blue underlined link; plain text consumers receive the raw URL.
    /// </summary>
    public static class ClipboardLinkService
    {
        public static void CopyNote(NoteItem note)
        {
            if (note != null)
            {
                Copy(InternalLinkHelper.CreateNote(note.Id),
                    string.IsNullOrWhiteSpace(note.DisplayTitle) ? "未命名笔记" : note.DisplayTitle);
            }
        }

        public static void CopyTask(TaskItem task)
        {
            if (task != null)
            {
                Copy(InternalLinkHelper.CreateTask(task.Id),
                    string.IsNullOrWhiteSpace(task.Title) ? "未命名任务" : task.Title);
            }
        }

        private static void Copy(string url, string title)
        {
            var data = new DataObject();
            data.SetData(DataFormats.UnicodeText, url);
            data.SetData(DataFormats.Text, url);
            data.SetData(DataFormats.Html, BuildClipboardHtml(url, title));
            Clipboard.SetDataObject(data, true);
        }

        private static string BuildClipboardHtml(string url, string title)
        {
            var href = WebUtility.HtmlEncode(url ?? string.Empty);
            var text = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(title) ? "打开" : title.Trim());
            var fragment = "<a href=\"" + href +
                           "\" style=\"color:#2f6fd0;text-decoration:underline;\">" + text + "</a>";
            var body = "<html><body><!--StartFragment-->" + fragment +
                       "<!--EndFragment--></body></html>";
            var headerFormat = "Version:0.9\r\n" +
                               "StartHTML:{0:D10}\r\n" +
                               "EndHTML:{1:D10}\r\n" +
                               "StartFragment:{2:D10}\r\n" +
                               "EndFragment:{3:D10}\r\n";
            var header = string.Format(headerFormat, 0, 0, 0, 0);
            var startHtml = Encoding.UTF8.GetByteCount(header);
            var startFragment = startHtml +
                                Encoding.UTF8.GetByteCount("<html><body><!--StartFragment-->");
            var endFragment = startFragment + Encoding.UTF8.GetByteCount(fragment);
            var endHtml = startHtml + Encoding.UTF8.GetByteCount(body);
            header = string.Format(headerFormat, startHtml, endHtml, startFragment, endFragment);
            return header + body;
        }
    }
}
