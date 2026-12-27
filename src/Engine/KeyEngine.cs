using System.Collections.Generic;

namespace PinyinTelex
{
    /// <summary>Kết quả một phím: xóa lùi Backs ký tự rồi chèn Insert. Null = để phím đi qua bình thường.</summary>
    sealed class Edit
    {
        public int Backs; public string Insert;
    }

    sealed class KeyEngine
    {
        const int MaxWords = 20, MaxWordLength = 64;
        readonly List<Word> previous = new List<Word>();    // từ trước đó, để xóa lùi qua dấu cách vẫn sửa được
        Word current;
        InputMode mode;

        public KeyEngine(InputMode mode) { Mode = mode; }

        public InputMode Mode
        {
            get { return mode; }
            set { mode = value; Reset(); }
        }

        public void Reset() { previous.Clear(); current = new VietWord(mode); }

        public Edit Key(char ch) { return Apply(current.Key(ch), ch.ToString()); }

        public Edit Literal(char ch) { return Apply(current.Literal(ch), ch.ToString()); }

        /// <summary>Dấu cách, dấu câu: kết thúc từ.</summary>
        public void Break()
        {
            previous.Add(current.Closed());
            if (previous.Count > MaxWords) previous.RemoveAt(0);
            current = new VietWord(mode);
        }

        public Edit Backspace()
        {
            string old = current.Text;
            if (old == "")
            {
                if (previous.Count == 0) { Reset(); return null; }
                current = previous[previous.Count - 1];
                previous.RemoveAt(previous.Count - 1);
                return null;
            }
            current = current.Back();
            return Diff(old, current.Text, old.Substring(0, old.Length - 1));
        }

        Edit Apply(Word next, string typed)
        {
            string old = current.Text;
            current = next;
            var e = Diff(old, next.Text, old + typed);
            if (next.Text.Length > MaxWordLength) Reset();
            return e;
        }

        static Edit Diff(string old, string now, string natural)
        {
            if (now == natural) return null;
            int i = 0;
            while (i < old.Length && i < now.Length && old[i] == now[i]) i++;
            return new Edit { Backs = old.Length - i, Insert = now.Substring(i) };
        }
    }
}
