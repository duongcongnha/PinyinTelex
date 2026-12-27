using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static PinyinTelex.Native;

namespace PinyinTelex
{
    /// <summary>Bắt phím toàn hệ thống, đưa qua engine và gửi kết quả lại cho cửa sổ đang gõ.</summary>
    sealed class KeyboardHook : IDisposable
    {
        static readonly IntPtr Marker = new IntPtr(0x50594E54);     // đánh dấu phím do chính mình gửi
        const char Filler = '\u202F';
        const ushort UnusedKey = 0xE8;              // mã phím Windows không gán cho phím nào

        readonly KeyEngine engine;
        readonly HookProc keyProc, mouseProc;       // giữ tham chiếu để GC không dọn mất
        readonly WinEventProc focusProc;
        readonly IntPtr keyHook, mouseHook, focusHook;
        bool togglePending;
        Keys heldDigit;                             // số của phím tắt đang được giữ

        public bool FixAutocomplete = true;
        public bool WithSogou;                      // đứng yên khi đang gõ tiếng Trung
        public event Action ToggleRequested;
        public event Action<int> HotkeyPressed;     // Ctrl+Alt+Shift+1..5
        public event Action ImeUnreadable;
        int unreadable;                             // số phím liên tiếp không đọc được Anh/Trung

        public KeyboardHook(KeyEngine engine)
        {
            this.engine = engine;
            keyProc = OnKey; mouseProc = OnMouse;
            focusProc = (h, e, w, o, c, t, time) => engine.Reset();
            var module = GetModuleHandle(null);
            keyHook = SetWindowsHookEx(WH_KEYBOARD_LL, keyProc, module, 0);
            if (keyHook == IntPtr.Zero) throw new Win32Exception();
            mouseHook = SetWindowsHookEx(WH_MOUSE_LL, mouseProc, module, 0);
            focusHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, focusProc, 0, 0, 0);
        }

        public void Dispose()
        {
            UnhookWindowsHookEx(keyHook);
            UnhookWindowsHookEx(mouseHook);
            UnhookWinEvent(focusHook);
        }

        IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            int m = (int)w;
            if (code >= 0 && (m == WM_LBUTTONDOWN || m == WM_RBUTTONDOWN || m == WM_MBUTTONDOWN))
            {
                engine.Reset();
                togglePending = false;
            }
            return CallNextHookEx(mouseHook, code, w, l);
        }

        IntPtr OnKey(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                var k = (KbdHook)Marshal.PtrToStructure(l, typeof(KbdHook));
                int m = (int)w;
                if (k.Extra != Marker)
                {
                    bool down = m == WM_KEYDOWN || m == WM_SYSKEYDOWN;
                    CheckToggle((Keys)k.Vk, down);
                    if (CheckHotkey((Keys)k.Vk, down)) return new IntPtr(1);
                    if (down && engine.Mode != InputMode.English && Handle((Keys)k.Vk)) return new IntPtr(1);
                }
            }
            return CallNextHookEx(keyHook, code, w, l);
        }

        static bool Down(Keys k) { return (GetAsyncKeyState((int)k) & 0x8000) != 0; }
        static bool IsCtrl(Keys k) { return k == Keys.LControlKey || k == Keys.RControlKey || k == Keys.ControlKey; }
        static bool IsShift(Keys k) { return k == Keys.LShiftKey || k == Keys.RShiftKey || k == Keys.ShiftKey; }

        /// <summary>Ctrl+Shift (nhấn rồi thả, không kèm phím khác) để chuyển Việt/Anh.</summary>
        void CheckToggle(Keys k, bool down)
        {
            if (down)
                togglePending = (IsCtrl(k) && Down(Keys.ShiftKey) || IsShift(k) && Down(Keys.ControlKey))
                                && !Down(Keys.Menu) && !Down(Keys.LWin) && !Down(Keys.RWin);
            else if (togglePending && (IsCtrl(k) || IsShift(k)))
            {
                togglePending = false;
                ToggleRequested?.Invoke();
            }
        }

        /// <summary>Ctrl+Alt+Shift+1..5. True nếu phải chặn phím, kể cả lúc phím lặp và lúc thả.</summary>
        bool CheckHotkey(Keys k, bool down)
        {
            if (k == heldDigit && k != Keys.None)
            {
                if (!down) heldDigit = Keys.None;
                return true;
            }
            if (!down || k < Keys.D1 || k > Keys.D5 || !Down(Keys.ControlKey) || !Down(Keys.Menu) || !Down(Keys.ShiftKey) ||
                Down(Keys.LWin) || Down(Keys.RWin))
                return false;

            heldDigit = k;
            engine.Reset();
            // Số bị chặn nên Windows và Sogou tưởng chỉ có Ctrl, Alt, Shift được nhấn rồi thả, dễ đổi bàn phím
            // hoặc đổi Anh/Trung. Gửi một phím vô hại để chúng biết đây là tổ hợp phím.
            var list = new List<Input>();
            Add(list, UnusedKey, (char)0, 0);
            SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(Input)));
            HotkeyPressed?.Invoke(k - Keys.D0);
            return true;
        }

        /// <summary>True nếu đã xử lý xong và phải chặn phím gốc.</summary>
        bool Handle(Keys k)
        {
            if (IsCtrl(k) || IsShift(k) || k == Keys.CapsLock || k == Keys.NumLock || k == Keys.Scroll ||
                k == Keys.LMenu || k == Keys.RMenu || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin ||
                k == Keys.Packet)
                return false;

            if (Down(Keys.ControlKey) || Down(Keys.Menu) || Down(Keys.LWin) || Down(Keys.RWin))
            {
                engine.Reset();
                return false;
            }

            if (WithSogou && TypingChinese())
            {
                engine.Reset();
                return false;
            }

            bool shift = Down(Keys.ShiftKey);
            Edit edit = null;
            if (k >= Keys.A && k <= Keys.Z)
            {
                bool upper = shift ^ (GetKeyState((int)Keys.CapsLock) & 1) != 0;
                edit = engine.Key((char)((upper ? 'A' : 'a') + (k - Keys.A)));
            }
            else if (k >= Keys.D0 && k <= Keys.D9 && !shift) edit = engine.Key((char)('0' + (k - Keys.D0)));
            else if (k >= Keys.NumPad0 && k <= Keys.NumPad9) edit = engine.Literal((char)('0' + (k - Keys.NumPad0)));
            else if (k == Keys.Back) edit = engine.Backspace();
            else if (k == Keys.Space || k >= Keys.D0 && k <= Keys.D9 || k >= Keys.Multiply && k <= Keys.Divide ||
                     k >= Keys.Oem1 && k <= Keys.Oem3 || k >= Keys.Oem4 && k <= Keys.Oem7 || k == Keys.Oem102)
                engine.Break();
            else engine.Reset();            // Enter, Tab, Esc, mũi tên, F1...

            if (edit == null) return false;
            Send(edit);
            return true;
        }

        /// <summary>Không đọc được thì vẫn gõ như thường; hụt 3 phím liền mới báo, vì app đích có thể chỉ bận chốc lát.</summary>
        bool TypingChinese()
        {
            var state = InputMethod.Current();
            unreadable = state == ImeState.Unknown ? unreadable + 1 : 0;
            if (unreadable == 3) ImeUnreadable?.Invoke();
            return state == ImeState.Chinese;
        }

        void Send(Edit e)
        {
            var list = new List<Input>();
            int backs = e.Backs;
            if (FixAutocomplete && backs > 0)
            {
                // Ký tự đệm đè lên phần gợi ý đang bôi đen, để Backspace không xóa hụt (Chrome, Excel)
                Add(list, 0, Filler, 4);
                backs++;
            }
            for (int i = 0; i < backs; i++) Add(list, (ushort)Keys.Back, (char)0x0E, 0);
            foreach (char c in e.Insert) Add(list, 0, c, 4);
            SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(Input)));
        }

        static void Add(List<Input> list, ushort vk, char scan, uint flags)
        {
            for (uint up = 0; up <= 2; up += 2)
                list.Add(new Input
                {
                    Type = 1,
                    U = new InputUnion { Key = new KeyInput { Vk = vk, Scan = scan, Flags = flags | up, Extra = Marker } }
                });
        }
    }
}
