using System;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using TaskPupu.Core.Models;
using TaskPupu.Core.Services;

namespace TaskPupu.Views
{
    public partial class RichTextEditor : UserControl
    {
        private static Task<CoreWebView2Environment> _environmentTask;
        private bool _initialized;
        private bool _ready;
        private bool _fallback;
        private bool _loadingContent = true;
        private string _pendingHtml = string.Empty;
        private string _pendingPlain = string.Empty;
        private DispatcherTimer _fallbackTimer;
        private RichTextFullscreenWindow _fullscreenWindow;
        private Panel _fullscreenParentPanel;
        private int _fullscreenParentIndex;
        private ContentControl _fullscreenParentContent;
        private Decorator _fullscreenParentDecorator;

        public static void Prewarm()
        {
            if (_environmentTask == null)
            {
                _environmentTask = CreateEnvironmentAsync();
            }
        }

        private static async Task<CoreWebView2Environment> CreateEnvironmentAsync()
        {
            var userData = Path.Combine(AppPaths.CreateDefault().DataRoot, "webview2");
            Directory.CreateDirectory(userData);
            return await CoreWebView2Environment.CreateAsync(null, userData);
        }

        public RichTextEditor()
        {
            InitializeComponent();
            Loaded += RichTextEditor_OnLoaded;
        }

        public event EventHandler<RichTextChangedEventArgs> ContentChanged;
        public event EventHandler<InternalLinkEventArgs> InternalLinkClicked;

        public void ToggleFullscreen()
        {
            ToggleNativeFullscreen();
        }

        public void LoadContent(string html, string plainText)
        {
            _pendingHtml = html ?? string.Empty;
            _pendingPlain = plainText ?? string.Empty;

            if (_fallback)
            {
                _loadingContent = true;
                FallbackBox.Text = _pendingPlain;
                _loadingContent = false;
                return;
            }

            if (_ready)
            {
                ApplyPendingContent();
            }
        }

        private async void RichTextEditor_OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _fallbackTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
            _fallbackTimer.Tick += (s, args) =>
            {
                _fallbackTimer.Stop();
                if (!_ready)
                {
                    ShowFallback();
                }
            };
            _fallbackTimer.Start();

            var webRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web");
            var editorPage = Path.Combine(webRoot, "editor.html");
            if (!File.Exists(editorPage))
            {
                ShowFallback();
                return;
            }

            try
            {
                var environment = _environmentTask ?? CreateEnvironmentAsync();
                _environmentTask = environment;
                await Browser.EnsureCoreWebView2Async(await environment);
                if (!IsLoaded)
                {
                    return;
                }

                Browser.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
                Browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
                Browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
                Browser.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = false;
                Browser.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "taskpupu.local",
                    webRoot,
                    CoreWebView2HostResourceAccessKind.Allow);
                Browser.Source = new Uri("https://taskpupu.local/editor.html?theme=light");
            }
            catch
            {
                ShowFallback();
            }
        }

        private void CoreWebView2_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            EditorMessage message;
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(EditorMessage));
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(e.WebMessageAsJson ?? "{}")))
                {
                    message = serializer.ReadObject(stream) as EditorMessage;
                }
            }
            catch
            {
                return;
            }

            if (message == null)
            {
                return;
            }

            if (string.Equals(message.Type, "ready", StringComparison.Ordinal))
            {
                _ready = true;
                _fallbackTimer?.Stop();
                LoadingText.Visibility = Visibility.Collapsed;
                Browser.Visibility = Visibility.Visible;
                ApplyPendingContent();
            }
            else if (string.Equals(message.Type, "loaded", StringComparison.Ordinal))
            {
                _loadingContent = false;
            }
            else if (string.Equals(message.Type, "change", StringComparison.Ordinal))
            {
                if (_loadingContent)
                {
                    return;
                }

                ContentChanged?.Invoke(this, new RichTextChangedEventArgs
                {
                    Html = message.Html ?? string.Empty,
                    Text = message.Text ?? string.Empty
                });
            }
            else if (string.Equals(message.Type, "copy", StringComparison.Ordinal))
            {
                CopyTextToClipboard(message.Text);
            }
            else if (string.Equals(message.Type, "fullscreen", StringComparison.Ordinal))
            {
                Dispatcher.BeginInvoke(new Action(ToggleNativeFullscreen));
            }
            else if (string.Equals(message.Type, "open-link", StringComparison.Ordinal))
            {
                if (InternalLinkHelper.TryParse(message.Text, out var kind, out var itemId))
                {
                    InternalLinkClicked?.Invoke(this, new InternalLinkEventArgs
                    {
                        Kind = kind,
                        ItemId = itemId
                    });
                }
            }
            else if (string.Equals(message.Type, "paste-request", StringComparison.Ordinal))
            {
                PasteClipboardToEditor();
            }
        }

        private void ToggleNativeFullscreen()
        {
            if (_fullscreenWindow != null)
            {
                _fullscreenWindow.Close();
                return;
            }

            var parent = Parent;
            _fullscreenParentPanel = null;
            _fullscreenParentContent = null;
            _fullscreenParentDecorator = null;
            _fullscreenParentIndex = -1;

            if (parent is Panel panel)
            {
                _fullscreenParentPanel = panel;
                _fullscreenParentIndex = panel.Children.IndexOf(this);
                panel.Children.Remove(this);
            }
            else if (parent is ContentControl contentControl)
            {
                _fullscreenParentContent = contentControl;
                contentControl.Content = null;
            }
            else if (parent is Decorator decorator)
            {
                _fullscreenParentDecorator = decorator;
                decorator.Child = null;
            }
            else
            {
                return;
            }

            var window = new RichTextFullscreenWindow();
            _fullscreenWindow = window;
            window.Closed += (s, e) =>
            {
                if (!ReferenceEquals(_fullscreenWindow, window))
                {
                    return;
                }

                window.Host.Content = null;
                _fullscreenWindow = null;
                if (_fullscreenParentPanel != null && !_fullscreenParentPanel.Children.Contains(this))
                {
                    var index = Math.Max(0, Math.Min(_fullscreenParentIndex, _fullscreenParentPanel.Children.Count));
                    _fullscreenParentPanel.Children.Insert(index, this);
                }
                else if (_fullscreenParentContent != null)
                {
                    _fullscreenParentContent.Content = this;
                }
                else if (_fullscreenParentDecorator != null)
                {
                    _fullscreenParentDecorator.Child = this;
                }

                _fullscreenParentPanel = null;
                _fullscreenParentContent = null;
                _fullscreenParentDecorator = null;
            };
            window.Host.Content = this;
            window.Show();
            window.Activate();
        }

        private static void CopyTextToClipboard(string text)
        {
            try
            {
                if (!string.IsNullOrEmpty(text))
                {
                    Clipboard.SetText(text);
                }
            }
            catch
            {
                // The clipboard may be temporarily locked by another process.
            }
        }

        private async void PasteClipboardToEditor()
        {
            string text;
            try
            {
                text = Clipboard.ContainsText() ? Clipboard.GetText() : string.Empty;
            }
            catch
            {
                return;
            }

            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            try
            {
                await Browser.ExecuteScriptAsync("window.insertClipboardText(" + JsonString(text) + ");");
            }
            catch
            {
                // The editor may have been closed while the clipboard was being read.
            }
        }

        private async void ApplyPendingContent()
        {
            var html = _pendingHtml;
            if (string.IsNullOrWhiteSpace(html) && !string.IsNullOrWhiteSpace(_pendingPlain))
            {
                html = HtmlFromPlain(_pendingPlain);
            }

            _loadingContent = true;
            try
            {
                await Browser.ExecuteScriptAsync("window.setContent(" + JsonString(html) + ");");
            }
            catch
            {
                _loadingContent = false;
            }
        }

        private void ShowFallback()
        {
            _fallback = true;
            _fallbackTimer?.Stop();
            LoadingText.Visibility = Visibility.Collapsed;
            Browser.Visibility = Visibility.Collapsed;
            FallbackBox.Visibility = Visibility.Visible;
            _loadingContent = true;
            FallbackBox.Text = _pendingPlain;
            _loadingContent = false;
        }

        private void FallbackBox_OnTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_loadingContent || _fallback == false)
            {
                return;
            }

            var text = FallbackBox.Text ?? string.Empty;
            ContentChanged?.Invoke(this, new RichTextChangedEventArgs
            {
                Html = HtmlFromPlain(text),
                Text = text
            });
        }

        private static string HtmlFromPlain(string text)
        {
            var value = text ?? string.Empty;
            if (value.Length == 0)
            {
                return string.Empty;
            }

            var encoded = WebUtility.HtmlEncode(value)
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Replace("\n", "<br>");
            return "<p>" + encoded + "</p>";
        }

        private static string JsonString(string value)
        {
            var serializer = new DataContractJsonSerializer(typeof(string));
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value ?? string.Empty);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        [DataContract]
        private sealed class EditorMessage
        {
            [DataMember(Name = "type")]
            public string Type { get; set; }

            [DataMember(Name = "html")]
            public string Html { get; set; }

            [DataMember(Name = "text")]
            public string Text { get; set; }
        }
    }

    public sealed class RichTextChangedEventArgs : EventArgs
    {
        public string Html { get; set; }
        public string Text { get; set; }
    }

    public sealed class InternalLinkEventArgs : EventArgs
    {
        public InternalLinkKind Kind { get; set; }
        public Guid ItemId { get; set; }
    }
}
