using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Navigation;
using TaskPupu.Services;
using TaskPupu.ViewModels;

namespace TaskPupu.Views
{
    public partial class UserGuideWindow : Window
    {
        private static UserGuideWindow _instance;
        private readonly MainViewModel _viewModel;

        public UserGuideWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            WindowThemeHelper.Attach(this);
            _viewModel = viewModel;
            LoadGuide();
        }

        public static void Show(MainViewModel viewModel, Window owner)
        {
            if (_instance != null)
            {
                if (_instance.WindowState == WindowState.Minimized) _instance.WindowState = WindowState.Normal;
                _instance.Activate();
                return;
            }

            _instance = new UserGuideWindow(viewModel) { Owner = owner };
            _instance.Closed += (s, e) => _instance = null;
            _instance.Show();
        }

        private void LoadGuide()
        {
            try
            {
                var markdown = ReadManual();
                var document = new FlowDocument
                {
                    FontFamily = new FontFamily("Microsoft YaHei UI"),
                    FontSize = 12.5,
                    Foreground = Brush("TextPrimaryBrush", Brushes.Black),
                    PagePadding = new Thickness(0)
                };
                var headings = new List<GuideHeading>();
                var lines = (markdown ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
                RenderLines(document, lines, headings);
                GuideViewer.Document = document;
                TocList.ItemsSource = headings;
                if (headings.Count > 0)
                {
                    TocList.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                var document = new FlowDocument
                {
                    FontFamily = new FontFamily("Microsoft YaHei UI"),
                    FontSize = 13,
                    PagePadding = new Thickness(0)
                };
                document.Blocks.Add(new Paragraph(new Run("教程加载失败：" + ex.Message))
                {
                    Foreground = Brushes.Firebrick
                });
                GuideViewer.Document = document;
            }
        }

        private static string ReadManual()
        {
            var uri = new Uri("pack://application:,,,/Guide/UserManual.md", UriKind.Absolute);
            var stream = Application.GetResourceStream(uri);
            if (stream == null)
            {
                throw new InvalidOperationException("安装包中没有找到内置教程资源。");
            }

            using (var reader = new StreamReader(stream.Stream))
            {
                return reader.ReadToEnd();
            }
        }

        private void RenderLines(FlowDocument document, string[] lines, List<GuideHeading> headings)
        {
            var index = 0;
            while (index < lines.Length)
            {
                var raw = lines[index] ?? string.Empty;
                var line = raw.TrimEnd();
                if (line.Length == 0)
                {
                    index++;
                    continue;
                }

                if (line.StartsWith("```", StringComparison.Ordinal))
                {
                    var code = new List<string>();
                    index++;
                    while (index < lines.Length &&
                           !lines[index].TrimStart().StartsWith("```", StringComparison.Ordinal))
                    {
                        code.Add(lines[index]);
                        index++;
                    }
                    index++;
                    var paragraph = new Paragraph(new Run(string.Join("\n", code)))
                    {
                        FontFamily = new FontFamily("Consolas"),
                        FontSize = 11,
                        Background = Brush("ChipBrush", Brushes.WhiteSmoke),
                        Padding = new Thickness(10, 7, 10, 7),
                        Margin = new Thickness(0, 4, 0, 9)
                    };
                    document.Blocks.Add(paragraph);
                    continue;
                }

                if (line.StartsWith("|", StringComparison.Ordinal))
                {
                    var tableLines = new List<string>();
                    while (index < lines.Length &&
                           lines[index].TrimStart().StartsWith("|", StringComparison.Ordinal))
                    {
                        tableLines.Add(lines[index]);
                        index++;
                    }
                    document.Blocks.Add(CreateTable(tableLines));
                    continue;
                }

                if (line.StartsWith("#", StringComparison.Ordinal))
                {
                    var level = 0;
                    while (level < line.Length && line[level] == '#') level++;
                    var title = line.Substring(level).Trim();
                    if (title.Length == 0)
                    {
                        index++;
                        continue;
                    }

                    var paragraph = new Paragraph
                    {
                        Margin = new Thickness(0, level == 1 ? 4 : 16, 0, level == 1 ? 10 : 6),
                        FontSize = level == 1 ? 25 : level == 2 ? 19 : 14.5,
                        FontWeight = level <= 2 ? FontWeights.SemiBold : FontWeights.Bold,
                        Foreground = Brush("TextPrimaryBrush", Brushes.Black),
                        KeepWithNext = true
                    };
                    paragraph.Inlines.Add(new Run(title));
                    document.Blocks.Add(paragraph);
                    if (level <= 2 && title != "目录")
                    {
                        headings.Add(new GuideHeading
                        {
                            Title = title,
                            Level = level,
                            Target = paragraph,
                            Indent = new Thickness(level == 1 ? 0 : 12, 0, 0, 0),
                            FontSize = level == 1 ? 13 : 11.5,
                            FontWeight = level == 1 ? FontWeights.SemiBold : FontWeights.Normal
                        });
                    }

                    index++;
                    continue;
                }

                if (line.Trim() == "---")
                {
                    document.Blocks.Add(new Paragraph
                    {
                        BorderBrush = Brush("SoftBorderBrush", Brushes.Gainsboro),
                        BorderThickness = new Thickness(0, 1, 0, 0),
                        Margin = new Thickness(0, 4, 0, 10)
                    });
                    index++;
                    continue;
                }

                if (line.StartsWith(">", StringComparison.Ordinal))
                {
                    var paragraph = new Paragraph
                    {
                        Margin = new Thickness(12, 3, 0, 7),
                        Foreground = Brush("TextMutedBrush", Brushes.DimGray),
                        FontStyle = FontStyles.Italic
                    };
                    AppendInline(paragraph, line.Substring(1).Trim());
                    document.Blocks.Add(paragraph);
                    index++;
                    continue;
                }

                var isBullet = line.StartsWith("- ", StringComparison.Ordinal) ||
                               line.StartsWith("* ", StringComparison.Ordinal);
                var numbered = Regex.IsMatch(line, @"^\d+\.\s+");
                var paragraphStyle = new Paragraph
                {
                    Margin = new Thickness(isBullet || numbered ? 16 : 0, 2, 0, 4),
                    LineHeight = 21
                };
                if (isBullet)
                {
                    paragraphStyle.Inlines.Add(new Run("•  ")
                    {
                        Foreground = Brush("AccentBrush", Brushes.SteelBlue),
                        FontWeight = FontWeights.Bold
                    });
                    AppendInline(paragraphStyle, line.Substring(2));
                }
                else
                {
                    AppendInline(paragraphStyle, line);
                }
                document.Blocks.Add(paragraphStyle);
                index++;
            }
        }

        private Table CreateTable(List<string> lines)
        {
            var rows = lines
                .Select(line => SplitTableRow(line))
                .Where(cells => cells.Count > 0)
                .ToList();
            if (rows.Count > 1 && rows[1].All(cell => Regex.IsMatch(cell, @"^:?-{2,}:?$")))
            {
                rows.RemoveAt(1);
            }

            var columnCount = rows.Count == 0 ? 0 : rows.Max(row => row.Count);
            var table = new Table
            {
                CellSpacing = 0,
                BorderBrush = Brush("SoftBorderBrush", Brushes.Gainsboro),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 4, 0, 10)
            };
            for (var i = 0; i < columnCount; i++)
            {
                table.Columns.Add(new TableColumn { Width = GridLength.Auto });
            }

            var group = new TableRowGroup();
            table.RowGroups.Add(group);
            for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
            {
                var row = new TableRow();
                for (var cellIndex = 0; cellIndex < columnCount; cellIndex++)
                {
                    var text = cellIndex < rows[rowIndex].Count ? rows[rowIndex][cellIndex] : string.Empty;
                    var paragraph = new Paragraph
                    {
                        Margin = new Thickness(0),
                        FontSize = 10.5,
                        FontWeight = rowIndex == 0 ? FontWeights.SemiBold : FontWeights.Normal
                    };
                    AppendInline(paragraph, text);
                    row.Cells.Add(new TableCell(paragraph)
                    {
                        Padding = new Thickness(7, 4, 7, 4),
                        BorderBrush = Brush("SoftBorderBrush", Brushes.Gainsboro),
                        BorderThickness = new Thickness(0, 0, 1, 1)
                    });
                }
                group.Rows.Add(row);
            }
            return table;
        }

        private static List<string> SplitTableRow(string line)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("|", StringComparison.Ordinal)) trimmed = trimmed.Substring(1);
            if (trimmed.EndsWith("|", StringComparison.Ordinal)) trimmed = trimmed.Substring(0, trimmed.Length - 1);
            return trimmed.Split('|').Select(cell => cell.Trim()).ToList();
        }

        private void AppendInline(Paragraph paragraph, string text)
        {
            var pattern = new Regex(@"(\*\*.+?\*\*|`[^`]+`|\[[^\]]+\]\([^)]+\))");
            var start = 0;
            foreach (Match match in pattern.Matches(text))
            {
                if (match.Index > start)
                {
                    paragraph.Inlines.Add(new Run(text.Substring(start, match.Index - start)));
                }

                var token = match.Value;
                if (token.StartsWith("**", StringComparison.Ordinal) && token.EndsWith("**", StringComparison.Ordinal))
                {
                    paragraph.Inlines.Add(new Bold(new Run(token.Substring(2, token.Length - 4))));
                }
                else if (token.StartsWith("`", StringComparison.Ordinal))
                {
                    paragraph.Inlines.Add(new Run(token.Substring(1, token.Length - 2))
                    {
                        FontFamily = new FontFamily("Consolas"),
                        Background = Brush("ChipBrush", Brushes.WhiteSmoke)
                    });
                }
                else
                {
                    var linkMatch = Regex.Match(token, @"^\[([^\]]+)\]\(([^)]+)\)$");
                    if (linkMatch.Success)
                    {
                        var label = linkMatch.Groups[1].Value;
                        var target = linkMatch.Groups[2].Value;
                        if (Uri.TryCreate(target, UriKind.Absolute, out var uri) &&
                            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                        {
                            var hyperlink = new Hyperlink(new Run(label))
                            {
                                ToolTip = target,
                                Foreground = Brush("AccentBrush", Brushes.SteelBlue)
                            };
                            hyperlink.RequestNavigate += (s, e) =>
                            {
                                try
                                {
                                    Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
                                }
                                catch
                                {
                                    // Keep the guide usable even if the shell cannot open a link.
                                }
                            };
                            paragraph.Inlines.Add(hyperlink);
                        }
                        else
                        {
                            paragraph.Inlines.Add(new Run(label)
                            {
                                Foreground = Brush("AccentBrush", Brushes.SteelBlue)
                            });
                        }
                    }
                    else
                    {
                        paragraph.Inlines.Add(new Run(token));
                    }
                }
                start = match.Index + match.Length;
            }
            if (start < text.Length)
            {
                paragraph.Inlines.Add(new Run(text.Substring(start)));
            }
        }

        private Brush Brush(string key, Brush fallback)
        {
            return TryFindResource(key) as Brush ?? fallback;
        }

        private void TocList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TocList.SelectedItem is GuideHeading heading && heading.Target != null)
            {
                Dispatcher.BeginInvoke(new Action(() => heading.Target.BringIntoView()));
            }
        }

        private void OpenExamplesOnClick(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
            {
                TutorialWindow.Show(_viewModel, this);
            }
        }

        private void CloseOnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }

    public sealed class GuideHeading
    {
        public string Title { get; set; }
        public int Level { get; set; }
        public Paragraph Target { get; set; }
        public Thickness Indent { get; set; }
        public double FontSize { get; set; }
        public FontWeight FontWeight { get; set; }
    }
}
