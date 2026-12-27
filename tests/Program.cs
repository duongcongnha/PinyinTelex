using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PinyinTelex;

static class Program
{
    // '<' = Backspace, '_' = dấu cách, '#d' = số trên numpad
    static string Run(InputMode mode, string keys)
    {
        var e = new KeyEngine(mode);
        var s = new StringBuilder();
        for (int i = 0; i < keys.Length; i++)
        {
            char c = keys[i]; Edit d; string natural = null;
            if (c == '<') { d = e.Backspace(); if (d == null && s.Length > 0) s.Length--; }
            else
            {
                if (c == '_' || c == '\'') { e.Break(); d = null; if (c == '_') c = ' '; }
                else if (c == '#') { c = keys[++i]; d = e.Literal(c); }
                else d = e.Key(c);
                natural = c.ToString();
                if (d == null) s.Append(natural);
            }
            if (d != null) { s.Length -= d.Backs; s.Append(d.Insert); }
        }
        return s.ToString();
    }

    /// <summary>Lấy các ví dụ Gõ / Ra trong bảng của Instruction.md để chạy thử.</summary>
    static string[] GuideExamples(string file)
    {
        var list = new System.Collections.Generic.List<string>();
        string mode = null; int type = -1, result = -1;
        foreach (var raw in File.ReadAllLines(file, Encoding.UTF8))
        {
            string line = raw.Trim();
            if (line.StartsWith("<!--")) { mode = line.Substring(4, 2).Trim(); type = -1; continue; }
            if (!line.StartsWith("|")) { if (type >= 0) mode = null; continue; }
            if (mode == null || line.StartsWith("|---")) continue;
            var c = Array.ConvertAll(line.Trim('|').Split('|'), x => x.Trim());
            if (type < 0) { type = Array.IndexOf(c, "Gõ"); result = Array.IndexOf(c, "Ra"); continue; }
            // một ô có thể ghi nhiều cách gõ cùng ra một kết quả: `hai2r`, `hairr2`
            var ways = Regex.Matches(c[type], "`([^`]+)`");
            if (ways.Count == 0) throw new FormatException("Cot Go phai dat phim trong dau `: " + line);
            foreach (Match way in ways)
                list.Add(mode + "\t" + way.Groups[1].Value.Replace(' ', '_') + "\t" + c[result]);
        }
        Console.WriteLine("{0} vi du trong huong dan", list.Count);
        return list.ToArray();
    }

    static int Main(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        int bad = 0, n = 0;
        foreach (var file in a)
            foreach (var line in file.EndsWith(".md") ? GuideExamples(file) : File.ReadAllLines(file, Encoding.UTF8))
            {
                if (line.Trim() == "" || line.StartsWith("//")) continue;
                var p = line.Split('\t');           // chế độ, phím, kết quả
                var mode = p[0] == "V" ? InputMode.Viet : p[0] == "M" ? InputMode.Mixed : InputMode.Pinyin;
                string got = Run(mode, p[1]);
                n++;
                if (got == p[2]) continue;
                if (++bad <= 40) Console.WriteLine("SAI [{0}] {1}: mong {2}, ra {3}", p[0], p[1], p[2], got);
            }
        Console.WriteLine("{0}/{1} dung", n - bad, n);
        return bad == 0 ? 0 : 1;
    }
}
