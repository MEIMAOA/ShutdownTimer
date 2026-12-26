using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// 把发布说明里的 Markdown 子集渲染为 WinUI 控件：
    /// 标题(#/##/###/####)、无序列表、段落、**粗体**、`行内代码`、[链接](url)、代码块(``` 或 4 空格缩进)、分隔线。
    /// 更新弹窗、检查更新页、更新程序窗口与主页资讯卡片共用。
    /// </summary>
    public static class MarkdownRenderer
    {
        private static readonly FontFamily MonoFont = new FontFamily("Consolas");

        public static StackPanel Render(string? markdown)
        {
            var panel = new StackPanel { Spacing = 4 };
            RenderInto(panel, markdown);
            return panel;
        }

        public static void RenderInto(Panel panel, string? markdown)
        {
            panel.Children.Clear();
            if (string.IsNullOrWhiteSpace(markdown)) return;

            string[] lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int i = 0;
            while (i < lines.Length)
            {
                string line = lines[i];
                string t = line.Trim();
                if (t.Length == 0) { i++; continue; }

                if (t.StartsWith("<!--"))
                {
                    while (i < lines.Length && !lines[i].Contains("-->")) i++;
                    i++;
                    continue;
                }

                if (t.StartsWith("```"))
                {
                    i++;
                    var code = new List<string>();
                    while (i < lines.Length && !lines[i].Trim().StartsWith("```")) { code.Add(lines[i]); i++; }
                    if (i < lines.Length) i++;
                    panel.Children.Add(BuildCodeBlock(string.Join("\n", code)));
                    continue;
                }

                int hashes = 0;
                while (hashes < t.Length && t[hashes] == '#') hashes++;
                if (hashes >= 1 && hashes <= 4 && hashes < t.Length && (t[hashes] == ' ' || t[hashes] == '\t'))
                {
                    panel.Children.Add(BuildHeading(t.Substring(hashes).Trim(), hashes));
                    i++;
                    continue;
                }

                if (IsHorizontalRule(t))
                {
                    panel.Children.Add(new Border
                    {
                        Height = 1,
                        Margin = new Thickness(0, 4, 0, 4),
                        Background = ThemeBrush("DividerStrokeColorDefaultBrush")
                    });
                    i++;
                    continue;
                }

                if (line.StartsWith("    ") || line.StartsWith("\t"))
                {
                    var code = new List<string>();
                    while (i < lines.Length && (lines[i].StartsWith("    ") || lines[i].StartsWith("\t")))
                    {
                        code.Add(lines[i].TrimStart());
                        i++;
                    }
                    panel.Children.Add(BuildCodeBlock(string.Join("\n", code)));
                    continue;
                }

                if (IsBullet(t))
                {
                    string rest = t.Substring(2).Trim();
                    i++;
                    while (i < lines.Length)
                    {
                        string nt = lines[i].Trim();
                        if (nt.Length == 0 || IsBullet(nt) || nt.StartsWith("#") || nt.StartsWith("```")) break;
                        rest += " " + nt;
                        i++;
                    }
                    panel.Children.Add(BuildBullet(rest));
                    continue;
                }

                var para = new StringBuilder(t);
                i++;
                while (i < lines.Length)
                {
                    string nt = lines[i].Trim();
                    if (nt.Length == 0 || IsBullet(nt) || nt.StartsWith("#") || nt.StartsWith("```") || IsHorizontalRule(nt)) break;
                    para.Append(' ').Append(nt);
                    i++;
                }
                panel.Children.Add(BuildParagraph(para.ToString()));
            }
        }

        private static bool IsBullet(string t)
            => (t.StartsWith("- ") || t.StartsWith("* ") || t.StartsWith("• ") || t.StartsWith("· "));

        private static bool IsHorizontalRule(string t)
            => t == "---" || t == "***" || t == "___";

        private static Brush ThemeBrush(string key)
            => Application.Current?.Resources[key] as Brush ?? new SolidColorBrush(Microsoft.UI.Colors.Gray);

        private static RichTextBlock CreateTextBlock()
            => new RichTextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

        private static RichTextBlock BuildHeading(string text, int level)
        {
            var rtb = CreateTextBlock();
            rtb.FontSize = level == 1 ? 18 : level == 2 ? 15.5 : 13.5;
            rtb.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            rtb.Margin = new Thickness(0, level <= 2 ? 8 : 6, 0, 2);
            var p = new Paragraph();
            AddInlineRuns(p, text);
            rtb.Blocks.Add(p);
            return rtb;
        }

        private static RichTextBlock BuildBullet(string text)
        {
            var rtb = CreateTextBlock();
            rtb.Margin = new Thickness(10, 0, 0, 0);
            var p = new Paragraph();
            p.Inlines.Add(new Run { Text = "•  " });
            AddInlineRuns(p, text);
            rtb.Blocks.Add(p);
            return rtb;
        }

        private static RichTextBlock BuildParagraph(string text)
        {
            var rtb = CreateTextBlock();
            var p = new Paragraph();
            AddInlineRuns(p, text);
            rtb.Blocks.Add(p);
            return rtb;
        }

        private static Border BuildCodeBlock(string code)
        {
            return new Border
            {
                Background = ThemeBrush("ControlFillColorSecondaryBrush"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 8, 10, 8),
                Child = new TextBlock
                {
                    Text = code,
                    FontFamily = MonoFont,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true
                }
            };
        }

        private static void AddInlineRuns(Paragraph para, string text)
        {
            int i = 0;
            var sb = new StringBuilder();
            void Flush()
            {
                if (sb.Length > 0)
                {
                    para.Inlines.Add(new Run { Text = sb.ToString() });
                    sb.Clear();
                }
            }

            while (i < text.Length)
            {
                if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '*')
                {
                    int end = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                    if (end > i)
                    {
                        Flush();
                        var bold = new Bold();
                        bold.Inlines.Add(new Run { Text = StripInline(text.Substring(i + 2, end - i - 2)) });
                        para.Inlines.Add(bold);
                        i = end + 2;
                        continue;
                    }
                }

                if (text[i] == '`')
                {
                    int end = text.IndexOf('`', i + 1);
                    if (end > i)
                    {
                        Flush();
                        para.Inlines.Add(new Run { Text = text.Substring(i + 1, end - i - 1), FontFamily = MonoFont });
                        i = end + 1;
                        continue;
                    }
                }

                if (text[i] == '[')
                {
                    int close = text.IndexOf(']', i + 1);
                    if (close > i && close + 1 < text.Length && text[close + 1] == '(')
                    {
                        int parenEnd = text.IndexOf(')', close + 2);
                        if (parenEnd > close)
                        {
                            string label = text.Substring(i + 1, close - i - 1);
                            string url = text.Substring(close + 2, parenEnd - close - 2);
                            Flush();
                            try
                            {
                                var link = new Hyperlink();
                                link.Inlines.Add(new Run { Text = label });
                                if (Uri.TryCreate(url, UriKind.Absolute, out Uri? u)) link.NavigateUri = u;
                                para.Inlines.Add(link);
                            }
                            catch
                            {
                                para.Inlines.Add(new Run { Text = label });
                            }
                            i = parenEnd + 1;
                            continue;
                        }
                    }
                }

                sb.Append(text[i]);
                i++;
            }
            Flush();
        }

        private static string StripInline(string s)
        {
            s = Regex.Replace(s, @"\[([^\]]*)\]\(([^)]*)\)", "$1");
            return s.Replace("**", "").Replace("`", "").Replace("~~", "");
        }
    }
}