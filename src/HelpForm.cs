using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PinyinTelex
{
    /// <summary>Cửa sổ hướng dẫn: mục lục bên trái, nội dung Instruction.md bên phải.</summary>
    sealed class HelpForm : Form
    {
        readonly WebBrowser page = new WebBrowser();
        readonly ListBox contents = new ListBox();

        public HelpForm()
        {
            float scale = DeviceDpi / 96f;
            Text = "Hướng dẫn sử dụng PinyinTelex";
            Font = new Font("Segoe UI", 10f);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            var area = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min((int)(940 * scale), area.Width), Math.Min((int)(700 * scale), area.Height));
            MinimumSize = new Size((int)(600 * scale), (int)(400 * scale));

            var headings = new List<string>();
            string html = ToHtml(ReadGuide(), headings, scale);

            contents.Items.AddRange(headings.ToArray());
            contents.Dock = DockStyle.Fill;
            contents.BorderStyle = BorderStyle.None;
            contents.IntegralHeight = false;
            contents.BackColor = Color.FromArgb(245, 245, 247);
            contents.DrawMode = DrawMode.OwnerDrawFixed;
            contents.ItemHeight = (int)(34 * scale);
            contents.DrawItem += DrawHeading;
            contents.SelectedIndexChanged += (s, e) =>
            {
                var h = page.Document == null ? null : page.Document.GetElementById("s" + contents.SelectedIndex);
                if (h != null) h.ScrollIntoView(true);
            };

            page.Dock = DockStyle.Fill;
            page.AllowWebBrowserDrop = false;
            page.IsWebBrowserContextMenuEnabled = false;
            page.ScriptErrorsSuppressed = true;
            page.DocumentText = html;

            var side = new Panel
            {
                Dock = DockStyle.Left, Width = (int)(210 * scale),
                BackColor = contents.BackColor, Padding = new Padding(0, (int)(12 * scale), 0, 0)
            };
            side.Controls.Add(contents);
            Controls.Add(page);
            Controls.Add(side);
        }

        void DrawHeading(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var back = new SolidBrush(selected ? Color.FromArgb(178, 34, 34) : contents.BackColor))
                e.Graphics.FillRectangle(back, e.Bounds);
            var text = e.Bounds;
            text.X += e.Bounds.Height / 2; text.Width -= e.Bounds.Height / 2;
            TextRenderer.DrawText(e.Graphics, (string)contents.Items[e.Index], contents.Font, text,
                selected ? Color.White : Color.FromArgb(40, 40, 40),
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        static string ReadGuide()
        {
            using (var r = new StreamReader(typeof(HelpForm).Assembly.GetManifestResourceStream("Instruction.md"), Encoding.UTF8))
                return r.ReadToEnd();
        }

        const string Style = @"
body{font-family:'Segoe UI',sans-serif;font-size:15px;line-height:1.6;color:#222;margin:0;padding:18px 34px 60px 34px}
h1{font-size:28px;margin:0 0 6px 0;color:#b22222}
h2{font-size:21px;margin:36px 0 10px 0;padding-bottom:6px;border-bottom:2px solid #eee;color:#b22222}
h3{font-size:16px;margin:24px 0 6px 0}
p{margin:8px 0} li{margin:5px 0} ul,ol{margin:8px 0;padding-left:26px}
table{border-collapse:collapse;margin:10px 0 14px 0;min-width:300px}
th,td{border:1px solid #ddd;padding:6px 14px;text-align:left;vertical-align:top}
th{background:#f5f5f7;font-weight:600}
code{font-family:Consolas,monospace;font-size:14px;background:#f1f1f4;border:1px solid #ddd;border-radius:4px;padding:1px 6px}
blockquote{margin:12px 0;padding:8px 14px;background:#fff8e6;border-left:4px solid #e0a800}";

        /// <summary>Đổi phần Markdown mà Instruction.md dùng (tiêu đề, bảng, danh sách, trích dẫn) sang HTML.</summary>
        static string ToHtml(string md, List<string> headings, float scale)
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html><head><meta http-equiv='X-UA-Compatible' content='IE=edge'><meta charset='utf-8'><style>")
              .Append(Style).Append("</style></head><body style='zoom:").Append((int)(scale * 100)).Append("%'>");
            string block = "";      // thẻ đang mở: table, ul, ol
            bool header = false;
            foreach (var raw in md.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                string kind = line.StartsWith("|") ? "table" : line.StartsWith("- ") ? "ul"
                            : Regex.IsMatch(line, @"^\d+\. ") ? "ol" : "";
                if (kind != block)
                {
                    if (block != "") sb.Append("</").Append(block).Append(">");
                    if (kind != "") sb.Append("<").Append(kind).Append(">");
                    block = kind;
                    header = true;
                }
                if (line == "" || line.StartsWith("<!--")) continue;
                if (kind == "table")
                {
                    if (line.StartsWith("|---")) continue;
                    string tag = header ? "th" : "td";
                    header = false;
                    sb.Append("<tr>");
                    foreach (var cell in line.Trim('|').Split('|'))
                        sb.Append("<" + tag + ">").Append(Inline(cell.Trim())).Append("</" + tag + ">");
                    sb.Append("</tr>");
                }
                else if (kind != "") sb.Append("<li>").Append(Inline(line.Substring(line.IndexOf(' ') + 1))).Append("</li>");
                else if (line.StartsWith("### ")) sb.Append("<h3>").Append(Inline(line.Substring(4))).Append("</h3>");
                else if (line.StartsWith("## "))
                {
                    sb.Append("<h2 id='s").Append(headings.Count).Append("'>").Append(Inline(line.Substring(3))).Append("</h2>");
                    headings.Add(line.Substring(3));
                }
                else if (line.StartsWith("# ")) sb.Append("<h1>").Append(Inline(line.Substring(2))).Append("</h1>");
                else if (line.StartsWith("> ")) sb.Append("<blockquote>").Append(Inline(line.Substring(2))).Append("</blockquote>");
                else sb.Append("<p>").Append(Inline(line)).Append("</p>");
            }
            if (block != "") sb.Append("</").Append(block).Append(">");
            return sb.Append("</body></html>").ToString();
        }

        static string Inline(string s)
        {
            s = WebUtility.HtmlEncode(s);
            s = Regex.Replace(s, "`([^`]+)`", "<code>$1</code>");
            return Regex.Replace(s, @"\*\*([^*]+)\*\*", "<b>$1</b>");
        }
    }
}
