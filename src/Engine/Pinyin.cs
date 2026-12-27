using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PinyinTelex
{
    static class PinyinTable
    {
        static readonly HashSet<string> All = new HashSet<string>();     // ü viết là v
        static readonly HashSet<string> Prefixes = new HashSet<string>();

        static PinyinTable()
        {
            foreach (var line in new[] {
                ":a o e ai ei ao ou an en ang eng er",
                "b:a o ai ei ao an en ang eng i ie iao ian in iang ing u",
                "p:a o ai ei ao ou an en ang eng i ie iao ian in ing u",
                "m:a o e ai ei ao ou an en ang eng i ie iao iu ian in ing u",
                "f:a o ei ou an en ang eng iao u",
                "d:a e ai ei ao ou an en ang eng ong i ia ie iao iu ian ing u uo ui uan un",
                "t:a e ai ei ao ou an ang eng ong i ie iao ian ing u uo ui uan un",
                "n:a e ai ei ao ou an en ang eng ong i ia ie iao iu ian in iang ing u uo uan un v ve",
                "l:a o e ai ei ao ou an ang eng ong i ia ie iao iu ian in iang ing u uo uan un v ve",
                "g:a e ai ei ao ou an en ang eng ong u ua uo uai ui uan un uang",
                "k:a e ai ei ao ou an en ang eng ong u ua uo uai ui uan un uang",
                "h:a e ai ei ao ou an en ang eng ong u ua uo uai ui uan un uang",
                "j:i ia ie iao iu ian in iang ing iong u ue uan un",
                "q:i ia ie iao iu ian in iang ing iong u ue uan un",
                "x:i ia ie iao iu ian in iang ing iong u ue uan un",
                "zh:a e ai ei ao ou an en ang eng ong i u ua uo uai ui uan un uang",
                "ch:a e ai ao ou an en ang eng ong i u ua uo uai ui uan un uang",
                "sh:a e ai ei ao ou an en ang eng i u ua uo uai ui uan un uang",
                "r:e ao ou an en ang eng ong i u ua uo ui uan un",
                "z:a e ai ei ao ou an en ang eng ong i u uo ui uan un",
                "c:a e ai ei ao ou an en ang eng ong i u uo ui uan un",
                "s:a e ai ei ao ou an en ang eng ong i u uo ui uan un",
                "y:a o e ao ou an in ang ing ong i ai u ue uan un",
                "w:a o ai ei an en ang eng u" })
            {
                var p = line.Split(':');
                foreach (var f in p[1].Split(' ')) All.Add(p[0] + f);
            }
            All.Add("v");
            foreach (var s in All.ToArray())
                if (s != "er") All.Add(s + "r");                         // âm cuốn lưỡi: wanr
            All.Add("i"); All.Add("u");                                  // nguyên âm đứng riêng: i1, u1
            foreach (var s in All)
                for (int i = 1; i <= s.Length; i++) Prefixes.Add(s.Substring(0, i));
        }

        static string Norm(string s)
        {
            s = s.ToLowerInvariant();
            return s.IndexOf('v') >= 0 ? "?" : s.Replace('ü', 'v');      // phím v không phải ü
        }

        // ü ngoài lü/nü (qüan, xün...) được xét như u
        static bool In(HashSet<string> set, string s)
        {
            s = Norm(s);
            return set.Contains(s) || set.Contains(s.Replace('v', 'u'));
        }

        public static bool Valid(string s) { return In(All, s); }
        public static bool ValidPrefix(string s) { return In(Prefixes, s); }

        /// <summary>Đổi chữ u cuối cùng thành ü, bất kể âm tiết nào; null nếu không có u.</summary>
        public static string Umlaut(string s)
        {
            int i = s.LastIndexOfAny(new[] { 'u', 'U' });
            return i < 0 ? null : s.Substring(0, i) + (s[i] == 'u' ? 'ü' : 'Ü') + s.Substring(i + 1);
        }

        /// <summary>Tách "buqi" thành bu|qi, ưu tiên âm tiết cuối dài nhất. Null nếu không tách được.</summary>
        public static List<string> Split(string s, System.Func<string, bool> lastOk)
        {
            for (int i = 0; i < s.Length; i++)
            {
                string tail = s.Substring(i);
                if (!lastOk(tail)) continue;
                if (i == 0) return new List<string> { tail };
                if ("aoeiuAOEIU".IndexOf(tail[0]) >= 0) continue;            // cần dấu ' nên không tự tách
                var head = Split(s.Substring(0, i), Valid);
                if (head != null) { head.Add(tail); return head; }
            }
            return null;
        }

        const string Vowels = "aeiouü";
        static readonly string[] Toned = { "āáǎà", "ēéěè", "īíǐì", "ōóǒò", "ūúǔù", "ǖǘǚǜ" };

        /// <summary>a, e nhận dấu trước; ou đặt ở o; còn lại đặt ở nguyên âm cuối.</summary>
        public static int TonePos(string s)
        {
            s = s.ToLowerInvariant();
            int i = s.IndexOfAny(new[] { 'a', 'e' });
            if (i < 0) i = s.IndexOf("ou", System.StringComparison.Ordinal);
            return i >= 0 ? i : s.LastIndexOfAny(Vowels.ToCharArray());
        }

        public static string Render(string s, int tone)
        {
            int i = tone == 0 ? -1 : TonePos(s);
            if (i < 0) return s;
            char c = Toned[Vowels.IndexOf(char.ToLowerInvariant(s[i]))][tone - 1];
            if (char.IsUpper(s[i])) c = char.ToUpperInvariant(c);
            return s.Substring(0, i) + c + s.Substring(i + 1);
        }
    }

    /// <summary>Từ đã có ít nhất một dấu pinyin. Từ đây s x r w j... là chữ thường.</summary>
    sealed class PinyinWord : Word
    {
        struct Syllable
        {
            public string S; public int Tone;
            public Syllable(string s, int tone) { S = s; Tone = tone; }
            public bool HasUmlaut { get { return S.IndexOfAny(new[] { 'ü', 'Ü' }) >= 0; } }
        }

        readonly InputMode mode;
        List<Syllable> done;        // các âm tiết đã chốt; cái cuối là cái phím số tác động
        string tail = "";           // chữ gõ tiếp, chưa có dấu
        Word before;                // trạng thái trước phím số đầu tiên của âm tiết cuối
        string digits = "";         // các phím số vừa gõ liền nhau
        bool open;                  // âm tiết cuối còn nhận thêm chữ (vừa xóa lùi, hoặc lü + e)

        PinyinWord(InputMode mode, IEnumerable<Syllable> done) { this.mode = mode; this.done = done.ToList(); }

        PinyinWord Clone()
        {
            return new PinyinWord(mode, done) { tail = tail, before = before, digits = digits, open = open };
        }

        Syllable Last
        {
            get { return done[done.Count - 1]; }
            set { done[done.Count - 1] = value; }
        }

        public override string Text
        {
            get
            {
                var sb = new StringBuilder();
                foreach (var s in done) sb.Append(PinyinTable.Render(s.S, s.Tone));
                return sb.Append(tail).ToString();
            }
        }

        /// <summary>Thử biến từ đang gõ Telex thành pinyin khi gặp phím 1-5.</summary>
        public static Word Convert(Word word, string raw, char digit, InputMode mode)
        {
            if (digit == '5' && word.Text.All(c => c < 128 && char.IsLetter(c)) && PinyinTable.Umlaut(word.Text) != null)
                return new PinyinWord(mode, UmlautLast(word.Text)) { before = word, digits = "5", open = true };
            string s = Fit(word.Text, digit);
            // Phím gốc: hair (hải) + 2 -> háir. Riêng "er" nhường Telex, phải gõ err2.
            if (s == null && raw != null && raw.ToLowerInvariant() != "er") s = Fit(raw, digit);
            if (s == null) return null;
            return new PinyinWord(mode, new[] { new Syllable(s, digit == '5' ? 0 : digit - '0') })
            { before = word, digits = digit.ToString(), open = digit == '5' };
        }

        static string Fit(string s, char digit)
        {
            if (!PinyinTable.Valid(s)) return null;
            return digit == '5' ? PinyinTable.Umlaut(s) : s;
        }

        /// <summary>Tách âm tiết rồi đổi u -> ü ở âm cuối; không tách được thì coi cả cụm là một âm.</summary>
        static IEnumerable<Syllable> UmlautLast(string s)
        {
            var parts = PinyinTable.Split(s, x => Fit(x, '5') != null) ?? new List<string> { s };
            return parts.Select((x, i) => new Syllable(i < parts.Count - 1 ? x : PinyinTable.Umlaut(x), 0));
        }

        public override Word Key(char ch)
        {
            if (ch >= '0' && ch <= '9') return tail == "" ? DigitOnLast(ch) : DigitOnTail(ch);
            var w = Clone();
            w.digits = "";
            if (tail == "" && open && PinyinTable.ValidPrefix(Last.S + ch))
            {
                w.Last = new Syllable(Last.S + ch, Last.Tone);
                w.before = null;
            }
            else w.tail += ch;
            return w;
        }

        Word DigitOnLast(char ch)
        {
            int t = ch - '0';
            var w = Clone();
            w.digits += ch;
            if (t >= 1 && t <= 4)
            {
                if (Last.Tone == t)
                {
                    if (!Last.HasUmlaut) return new LiteralWord(Stripped(), ch.ToString());
                    w.Last = new Syllable(Last.S, 0); w.digits = "5"; w.open = true;
                    return new LiteralWord(w, ch.ToString());
                }
                w.Last = new Syllable(Last.S, t); w.open = false;
                return w;
            }
            if (t == 5)
            {
                if (Last.HasUmlaut)
                {
                    if (Last.Tone == 0) return new LiteralWord(Stripped(), "5");
                    w.Last = new Syllable(Last.S.Replace('ü', 'u').Replace('Ü', 'U'), Last.Tone);
                    w.digits = Last.Tone.ToString();
                    return new LiteralWord(w, "5");
                }
                string u = PinyinTable.Umlaut(Last.S);
                if (u != null) { w.Last = new Syllable(u, Last.Tone); return w; }
            }
            // ban1 + 5 -> ban15: đang gõ một con số chứ không phải dấu
            return digits != "" ? new LiteralWord(Stripped(), digits + ch) : new LiteralWord(this, ch.ToString());
        }

        Word DigitOnTail(char ch)
        {
            int t = ch - '0';
            if (t < 1 || t > 5) return new LiteralWord(this, ch.ToString());
            var w = Clone();
            w.tail = ""; w.before = this; w.digits = ch.ToString(); w.open = t == 5;
            if (tail.ToLowerInvariant() == "r" && t <= 4 && t != Last.Tone && PinyinTable.Valid(Last.S + tail))
            {
                w.Last = new Syllable(Last.S + tail, t);
                return w;
            }
            if (t == 5 && PinyinTable.Umlaut(tail) != null) { w.done.AddRange(UmlautLast(tail)); return w; }
            var parts = PinyinTable.Split(tail, s => Fit(s, ch) != null);
            if (parts == null) return new LiteralWord(this, ch.ToString());
            for (int i = 0; i < parts.Count; i++)
                w.done.Add(i < parts.Count - 1 ? new Syllable(parts[i], 0)
                                               : new Syllable(Fit(parts[i], ch), t == 5 ? 0 : t));
            return w;
        }

        /// <summary>Từ hiện tại, bỏ hết dấu của âm tiết cuối.</summary>
        Word Stripped()
        {
            return before ?? Demote(Last.S.Replace('ü', 'u').Replace('Ü', 'U'));
        }

        Word Demote(string letters)
        {
            if (done.Count == 1) return VietWord.FromText(letters, mode);
            return new PinyinWord(mode, done.Take(done.Count - 1)) { tail = letters };
        }

        public override Word Back()
        {
            var w = Clone();
            w.digits = "";
            if (tail != "") { w.tail = tail.Substring(0, tail.Length - 1); return w; }
            var s = new Syllable(Last.S.Substring(0, Last.S.Length - 1), Last.Tone);
            if (PinyinTable.TonePos(s.S) < 0) s.Tone = 0;
            if (s.Tone == 0 && !s.HasUmlaut) return Demote(s.S);
            w.Last = s; w.before = null; w.open = true;
            return w;
        }
    }
}
