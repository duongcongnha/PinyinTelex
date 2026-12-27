using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PinyinTelex
{
    /// <summary>Theo đúng thứ tự xoay vòng khi bấm icon. English: không xử lý phím.</summary>
    enum InputMode { Viet, English, Mixed, Pinyin }

    /// <summary>Trạng thái của một từ đang gõ. Bất biến: mỗi phím trả về một trạng thái mới.</summary>
    abstract class Word
    {
        public abstract string Text { get; }
        public abstract Word Key(char ch);
        public abstract Word Back();
        /// <summary>Thêm ký tự nguyên văn, không coi là phím dấu (số ở numpad).</summary>
        public virtual Word Literal(char ch) { return new LiteralWord(this, ch.ToString()); }
        public virtual Word Closed() { return this; }
    }

    /// <summary>Từ đã bị hủy dấu (ma11 -> ma1): phần gõ thêm giữ nguyên văn cho tới hết từ.</summary>
    sealed class LiteralWord : Word
    {
        readonly Word origin; readonly string extra;
        public LiteralWord(Word origin, string extra) { this.origin = origin; this.extra = extra; }
        public override string Text { get { return origin.Text + extra; } }
        public override Word Key(char ch) { return new LiteralWord(origin, extra + ch); }
        public override Word Literal(char ch) { return Key(ch); }
        public override Word Back()
        {
            return extra.Length > 1 ? new LiteralWord(origin, extra.Substring(0, extra.Length - 1)) : origin;
        }
    }

    /// <summary>Từ gõ theo Telex giản lược (w không tự thành ư, [ ] không thành ơ ư).</summary>
    sealed class VietWord : Word
    {
        enum Kind : byte { Dead, Initial, Vowel, Final }

        struct Cell
        {
            public char C; public int Tone; public bool Upper, Start; public Kind Kind;
        }

        readonly InputMode mode;
        List<Cell> cells = new List<Cell>();
        bool abbreviation;      // có đ: cho phép bắt đầu lại âm tiết giữa từ (QĐND)
        string raw = "";        // các phím đã gõ; null khi không còn khớp

        public VietWord(InputMode mode) { this.mode = mode; }

        public static VietWord FromText(string s, InputMode mode)
        {
            var w = new VietWord(mode);
            foreach (char c in s) w.Append(c);
            w.raw = s;
            return w;
        }

        VietWord Clone()
        {
            var w = new VietWord(mode);
            w.cells.AddRange(cells); w.abbreviation = abbreviation; w.raw = raw;
            return w;
        }

        public override string Text
        {
            get
            {
                var sb = new StringBuilder();
                foreach (var c in cells) sb.Append(VietRules.Compose(c.C, c.Tone, c.Upper));
                return sb.ToString();
            }
        }

        public override Word Closed()
        {
            var w = Clone(); w.abbreviation = false; return w;
        }

        public override Word Literal(char ch)
        {
            var w = Clone(); w.raw = null; w.Append(ch); return w;
        }

        public override Word Key(char ch)
        {
            if (mode != InputMode.Viet && ch >= '1' && ch <= '5')
            {
                var p = PinyinWord.Convert(this, raw, ch, mode);
                if (p != null) return p;
            }
            var w = Clone();
            if (w.raw != null) w.raw += ch;
            if (mode == InputMode.Pinyin) w.Append(ch); else w.Telex(ch);
            return w;
        }

        // ----- phân tích âm tiết cuối -----

        int cs, vs, fs;         // vị trí bắt đầu âm đầu, vần, âm cuối
        string c1, v, c2;

        void Parse()
        {
            int i = cells.Count;
            c1 = v = c2 = "";
            fs = vs = cs = i;
            if (i == 0 || cells[i - 1].Kind == Kind.Dead) return;
            Kind[] order = { Kind.Final, Kind.Vowel, Kind.Initial };
            int[] at = new int[3];
            bool stop = false;
            for (int k = 0; k < 3; k++)
            {
                while (!stop && i > 0 && cells[i - 1].Kind == order[k]) { i--; stop = cells[i].Start; }
                at[k] = i;
            }
            fs = at[0]; vs = at[1]; cs = at[2];
            c1 = Str(cs, vs); v = Str(vs, fs); c2 = Str(fs, cells.Count);
        }

        string Str(int a, int b)
        {
            var sb = new StringBuilder();
            for (; a < b; a++) sb.Append(cells[a].C);
            return sb.ToString();
        }

        void SetTone(int i, int t) { var c = cells[i]; c.Tone = t; cells[i] = c; }

        int ToneIndex() { return vs + VietRules.TonePos(v, fs == cells.Count); }

        /// <summary>Thay vần hiện tại (cùng độ dài) và dời dấu thanh nếu cần.</summary>
        void ReplaceVowels(string nv)
        {
            int old = ToneIndex(), tone = cells[old].Tone;
            for (int i = 0; i < nv.Length; i++) { var c = cells[vs + i]; c.C = nv[i]; cells[vs + i] = c; }
            v = nv;
            int now = ToneIndex();
            if (now != old && tone != 0) { SetTone(old, 0); SetTone(now, tone); }
        }

        // ----- xử lý phím -----

        void Telex(char ch)
        {
            char k = char.ToLowerInvariant(ch);
            Parse();
            bool done;
            switch (k)
            {
                case 'z': done = Tone(ch, 0); break;
                case 's': done = Tone(ch, 1); break;
                case 'f': done = Tone(ch, 2); break;
                case 'r': done = Tone(ch, 3); break;
                case 'x': done = Tone(ch, 4); break;
                case 'j': done = Tone(ch, 5); break;
                case 'a': done = Roof(ch, 'â'); break;
                case 'e': done = Roof(ch, 'ê'); break;
                case 'o': done = Roof(ch, 'ô'); break;
                case 'w': done = Hook(ch); break;
                case 'd': done = Stroke(ch); break;
                default: done = false; break;
            }
            if (!done) Append(ch);
        }

        void Undo(char ch) { abbreviation = false; Append(ch); }

        bool Tone(char ch, int t)
        {
            int at;
            if (v == "")
            {
                if (c1 != "gi" && c1 != "gin") return false;
                at = cs + 1;
            }
            else
            {
                if (t >= 2 && t <= 4 && (c2 == "c" || c2 == "ch" || c2 == "p" || c2 == "t")) return false;
                at = ToneIndex();
            }
            int cur = cells[at].Tone;
            if (cur == 0 && t == 0) return false;
            if (cur == t) { SetTone(at, 0); Undo(ch); }
            else SetTone(at, t);
            return true;
        }

        bool Roof(char ch, char target)
        {
            if (v == "") return false;
            char plain = target == 'â' ? 'a' : target == 'ê' ? 'e' : 'o';
            int has = v.IndexOf(target);
            if (has >= 0) { ReplaceVowels(Set(v, has, plain)); Undo(ch); return true; }

            string nv = null;
            if (target == 'ô' && (v.StartsWith("ưo") || v.StartsWith("ươ"))) nv = "uô" + v.Substring(2);
            else
                for (int i = 0; i < v.Length && nv == null; i++)
                {
                    char c = v[i];
                    if (c == plain || target == 'â' && c == 'ă' || target == 'ô' && c == 'ơ')
                    {
                        nv = Set(v, i, target);
                        if (!VietRules.IsVowelSeq(nv)) nv = null;
                    }
                }
            if (nv == null || !VietRules.IsVowelSeq(nv) || !VietRules.ValidSyllable(c1, nv, c2)) return false;
            ReplaceVowels(nv);
            return true;
        }

        bool Hook(char ch)
        {
            if (v == "") return false;
            if (v.Length > 1 && (v[0] == 'u' || v[0] == 'ư') && "oôơ".IndexOf(v[1]) >= 0)
            {
                string rest = v.Substring(2);
                if (v[0] == 'ư' && v[1] == 'ơ') { ReplaceVowels("uo" + rest); Undo(ch); }
                else if (v[0] == 'u' && v[1] != 'ơ' && rest == "" && c2 == "" && c1 == "th") ReplaceVowels("uơ");
                else ReplaceVowels("ươ" + rest);
                return true;
            }
            for (int i = 0; i < v.Length; i++)
            {
                char h = v[i] == 'a' || v[i] == 'â' ? 'ă' : v[i] == 'o' || v[i] == 'ô' ? 'ơ' : v[i] == 'u' ? 'ư' : '\0';
                if (h == '\0') continue;
                string nv = Set(v, i, h);
                if (!VietRules.IsVowelSeq(nv)) continue;
                if (!VietRules.ValidSyllable(c1, nv, c2)) return false;
                ReplaceVowels(nv);
                return true;
            }
            int at = v.IndexOfAny(new[] { 'ă', 'ơ', 'ư' });
            if (at < 0) return false;
            ReplaceVowels(Set(v, at, v[at] == 'ă' ? 'a' : v[at] == 'ơ' ? 'o' : 'u'));
            Undo(ch);
            return true;
        }

        bool Stroke(char ch)
        {
            int n = cells.Count - 1;
            if (n < 0) return false;
            var last = cells[n];
            if (last.Kind == Kind.Dead && last.C == 'd' && (n == 0 || !VietRules.IsVowel(cells[n - 1].C)))
            {
                last.C = 'đ'; last.Kind = Kind.Initial; last.Start = true;
                cells[n] = last;
                return abbreviation = true;
            }
            if (c1 != "d" && c1 != "đ") return false;
            var d = cells[cs];
            bool undo = d.C == 'đ';
            d.C = undo ? 'd' : 'đ';
            cells[cs] = d;
            if (undo) Undo(ch); else abbreviation = true;
            return true;
        }

        static string Set(string s, int i, char c) { return s.Substring(0, i) + c + s.Substring(i + 1); }

        /// <summary>Thêm một ký tự thường và cập nhật cấu trúc âm tiết.</summary>
        void Append(char ch)
        {
            Parse();
            var cell = new Cell { C = char.ToLowerInvariant(ch), Upper = char.IsUpper(ch) };
            bool letter = cell.C >= 'a' && cell.C <= 'z' && "jfw".IndexOf(cell.C) < 0;
            if (letter && mode != InputMode.Pinyin) cell.Kind = Classify(ref cell);
            if (cell.Kind == Kind.Dead && letter && abbreviation)
            {
                cell.Start = true;
                cell.Kind = VietRules.IsVowel(cell.C) ? Kind.Vowel : Kind.Initial;
            }
            cells.Add(cell);
        }

        Kind Classify(ref Cell cell)
        {
            char k = cell.C;
            bool vowel = VietRules.IsVowel(k);
            if (cells.Count == 0) { cell.Start = true; return vowel ? Kind.Vowel : Kind.Initial; }
            if (cells[cells.Count - 1].Kind == Kind.Dead) return Kind.Dead;

            if (c2 != "")
                return !vowel && VietRules.IsConsonant(c2 + k) && VietRules.ValidSyllable(c1, v, c2 + k)
                    ? Kind.Final : Kind.Dead;

            if (v == "")
            {
                if (!vowel || c1 == "q" && k == 'u' || c1 == "g" && k == 'i')
                    return VietRules.IsConsonant(c1 + k) ? Kind.Initial : Kind.Dead;
                if (!VietRules.ValidSyllable(c1, k.ToString(), "")) return Kind.Dead;
                if (c1 == "gi" && cells[cs + 1].Tone != 0)
                {
                    cell.Tone = cells[cs + 1].Tone;
                    SetTone(cs + 1, 0);
                }
                return Kind.Vowel;
            }

            int old = vs + VietRules.TonePos(v, true), tone = cells[old].Tone, now;
            if (vowel)
            {
                string nv = v + k;
                if (!VietRules.IsVowelSeq(nv) || !VietRules.ValidSyllable(c1, nv, "")) return Kind.Dead;
                now = vs + VietRules.TonePos(nv, true);
                if (tone != 0 && now != old)
                {
                    SetTone(old, 0);
                    if (now == cells.Count) cell.Tone = tone; else SetTone(now, tone);
                }
                return Kind.Vowel;
            }

            string cv = v == "uơ" || v == "ưo" ? "ươ" : v;      // thuơ + ng -> thương
            if (!VietRules.ValidSyllable(c1, cv, k.ToString())) return Kind.Dead;
            for (int i = 0; i < cv.Length; i++) { var c = cells[vs + i]; c.C = cv[i]; cells[vs + i] = c; }
            now = vs + VietRules.TonePos(cv, false);
            if (tone != 0 && now != old) { SetTone(old, 0); SetTone(now, tone); }
            return Kind.Final;
        }

        public override Word Back()
        {
            var w = Clone();
            int n = w.cells.Count - 1;
            if (n < 0) return w;
            w.raw = null;
            w.Parse();
            // Xóa 1 chữ trong vần / âm cuối đầu tiên: dấu có thể phải dời chỗ (hoàn -> hòa)
            if (w.v != "" && n > w.vs && n <= w.fs)
            {
                int old = w.ToneIndex(), tone = w.cells[old].Tone;
                int now = w.vs + VietRules.TonePos(w.Str(w.vs, n), true);
                if (tone != 0 && old != now && old != n) { w.SetTone(old, 0); w.SetTone(now, tone); }
            }
            w.cells.RemoveAt(n);
            return w;
        }
    }
}
