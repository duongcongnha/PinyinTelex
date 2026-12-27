using System;
using System.Collections.Generic;

namespace PinyinTelex
{
    /// <summary>Luật ghép vần tiếng Việt: vần nào hợp lệ, âm cuối nào đi được với nó, dấu đặt ở đâu.</summary>
    static class VietRules
    {
        // vần -> các âm cuối cho phép (null: không có âm cuối)
        static readonly Dictionary<string, string[]> Finals = new Dictionary<string, string[]>();
        static readonly HashSet<string> Consonants = new HashSet<string>(
            "b c ch d đ dz g gh gi gin h k kh l m n ng ngh nh p ph q qu r s t th tr v x".Split(' '));
        static readonly HashSet<string> AfterK = new HashSet<string>(
            "e i y ê eo eu êu ia ie iê ieu iêu".Split(' '));

        static VietRules()
        {
            foreach (var line in new[] {
                "a:c ch m n ng nh p t", "â:c m n ng p t", "ă:c m n ng p t",
                "e:c ch m n ng nh p t", "ê:c ch m n nh p t", "i:c ch m n nh p t",
                "o:c m n ng p t", "ô:c m n ng p t", "ơ:m n p t",
                "u:c m n ng p t", "ư:c m n ng t", "y:t",
                "ie:c m n ng p t", "iê:c m n ng p t",
                "oa:c ch m n ng nh p t", "oă:c m n ng t", "oe:n t",
                "ua:n ng t", "uâ:n ng t", "ue:c ch n nh", "uê:c ch n nh",
                "uo:c m n ng p t", "uô:c m n ng t", "uơ:", "ưo:c m n ng p t", "ươ:c m n ng p t",
                "uy:c ch n nh p t", "ye:m n ng p t", "yê:m n ng t", "uye:n t", "uyê:n t" })
            {
                var p = line.Split(':');
                Finals[p[0]] = p[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }
            foreach (var v in ("ai ao au ay âu ây eo eu êu ia iu oi ôi ơi ui uu ưa ưi ưu ieu iêu oai oay oeo " +
                               "uay uây uoi uou uôi uơi uơu uya uyu ưoi ưou ươi ươu yeu yêu").Split(' '))
                Finals[v] = new string[0];
        }

        public static bool IsVowel(char c) { return "aăâeêioôơuưy".IndexOf(c) >= 0; }
        public static bool IsVowelSeq(string v) { return Finals.ContainsKey(v); }
        public static bool IsConsonant(string c) { return Consonants.Contains(c); }

        static bool ValidCV(string c, string v)
        {
            if (!IsConsonant(c)) return true;
            if (c == "gi" && v[0] == 'i' || c == "qu" && v[0] == 'u') return false;
            return c != "k" || AfterK.Contains(v);
        }

        /// <summary>c1/c2 rỗng hoặc lạ (vd "z") thì coi như không ràng buộc.</summary>
        public static bool ValidSyllable(string c1, string v, string c2)
        {
            if (!ValidCV(c1, v)) return false;
            if (!IsConsonant(c2)) return true;
            if (Array.IndexOf(Finals[v], c2) >= 0) return true;
            return c1 == "qu" && v == "y" && (c2 == "n" || c2 == "nh")
                || c1 == "gi" && (v == "e" || v == "ê") && (c2 == "n" || c2 == "ng");
        }

        /// <summary>Vị trí đặt dấu trong vần (kiểu cũ: hòa, thúy).</summary>
        public static int TonePos(string v, bool open)
        {
            if (v.Length == 1) return 0;
            int i = v.IndexOfAny(new[] { 'â', 'ê', 'ô' });
            if (i >= 0) return i;
            if (v.StartsWith("ươ")) return 1;
            i = v.IndexOfAny(new[] { 'ă', 'ơ', 'ư' });
            if (i >= 0) return i;
            return v.Length == 3 || !open ? 1 : 0;
        }

        static readonly string[] Toned = {
            "aáàảãạ", "ăắằẳẵặ", "âấầẩẫậ", "eéèẻẽẹ", "êếềểễệ", "iíìỉĩị",
            "oóòỏõọ", "ôốồổỗộ", "ơớờởỡợ", "uúùủũụ", "ưứừửữự", "yýỳỷỹỵ" };

        public static char Compose(char c, int tone, bool upper)
        {
            if (tone > 0)
                foreach (var row in Toned)
                    if (row[0] == c) { c = row[tone]; break; }
            return upper ? char.ToUpperInvariant(c) : c;
        }
    }
}
