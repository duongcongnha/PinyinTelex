using System;
using System.Runtime.InteropServices;
using static PinyinTelex.Native;

namespace PinyinTelex
{
    enum ImeState { NotChinese, Chinese, Unknown }

    /// <summary>Phương thức nhập liệu của Windows: Sogou đã thêm chưa, đang chọn chưa, đang ở Trung hay Anh.</summary>
    static class InputMethod
    {
        const int WM_IME_CONTROL = 0x283, IMC_GETCONVERSIONMODE = 1, IMC_GETOPENSTATUS = 5;
        const uint SMTO_ABORTIFHUNG = 2, QueryTimeout = 50;     // hook bàn phím phải trả lời nhanh
        const int LangChinese = 4;
        const uint ProfileTip = 1, ProfileEnabled = 2;
        const ushort ChineseSimplified = 0x0804;

        static readonly Guid SogouClsid = new Guid("E7EA138E-69F8-11D7-A6EA-00065B844310");
        static readonly Guid SogouProfile = new Guid("E7EA138F-69F8-11D7-A6EA-00065B844311");
        static readonly Guid KeyboardCategory = new Guid("34745C63-B2F0-4784-8B67-5E12C8701A31");

        /// <summary>Trạng thái ở cửa sổ đang gõ. Unknown: đang chọn tiếng Trung nhưng không đọc được Anh/Trung.</summary>
        public static ImeState Current()
        {
            IntPtr window = FocusedWindow();
            return window == IntPtr.Zero ? ImeState.NotChinese : Of(window);
        }

        /// <summary>Cửa sổ đang gõ có đang chọn bộ gõ tiếng Trung không, dù ở Trung hay Anh.</summary>
        public static bool ChineseSelected
        {
            get
            {
                IntPtr window = FocusedWindow();
                return window != IntPtr.Zero && HasChineseLayout(window);
            }
        }

        static IntPtr FocusedWindow()
        {
            var info = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
            return GetGUIThreadInfo(0, ref info) && info.Focus != IntPtr.Zero ? info.Focus : GetForegroundWindow();
        }

        static bool HasChineseLayout(IntPtr window)
        {
            uint pid;
            long layout = GetKeyboardLayout(GetWindowThreadProcessId(window, out pid)).ToInt64();
            return (layout & 0x3FF) == LangChinese;
        }

        public static ImeState Of(IntPtr window)
        {
            if (!HasChineseLayout(window)) return ImeState.NotChinese;

            IntPtr ime = ImmGetDefaultIMEWnd(window), conversion, open;
            if (ime == IntPtr.Zero || !Query(ime, IMC_GETCONVERSIONMODE, out conversion)) return ImeState.Unknown;
            if ((conversion.ToInt64() & 1) == 0) return ImeState.NotChinese;
            if (!Query(ime, IMC_GETOPENSTATUS, out open)) return ImeState.Unknown;
            return open == IntPtr.Zero ? ImeState.NotChinese : ImeState.Chinese;
        }

        static bool Query(IntPtr ime, int command, out IntPtr result)
        {
            return SendMessageTimeout(ime, WM_IME_CONTROL, new IntPtr(command), IntPtr.Zero,
                SMTO_ABORTIFHUNG, QueryTimeout, out result) != IntPtr.Zero;
        }

        public static bool SogouAdded
        {
            get
            {
                Profile p;
                Guid clsid = SogouClsid, profile = SogouProfile;
                return Manager().GetProfile(ProfileTip, ChineseSimplified, ref clsid, ref profile, IntPtr.Zero, out p) == 0
                    && (p.Flags & ProfileEnabled) != 0;
            }
        }

        /// <summary>Sogou đang được chọn trong cửa sổ của chính app này (gọi từ luồng giao diện).</summary>
        public static bool SogouSelected
        {
            get
            {
                Profile p;
                Guid category = KeyboardCategory;
                return Manager().GetActiveProfile(ref category, out p) == 0 && p.Clsid == SogouClsid;
            }
        }

        static IProfileManager Manager() { return (IProfileManager)new InputProcessorProfiles(); }

        [StructLayout(LayoutKind.Sequential)]
        struct Profile
        {
            public uint Type; public ushort Language; public Guid Clsid, Id, Category;
            public IntPtr Substitute; public uint Caps; public IntPtr Layout; public uint Flags;
        }

        [ComImport, Guid("33C53A50-F456-4884-B049-85FD643ECFED")]
        class InputProcessorProfiles { }

        // ITfInputProcessorProfileMgr; các hàm không dùng chỉ để giữ đúng thứ tự
        [ComImport, Guid("71C6E74C-0F28-11D8-A82A-00065B84435C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IProfileManager
        {
            void ActivateProfile();
            void DeactivateProfile();
            [PreserveSig]
            int GetProfile(uint type, ushort language, ref Guid clsid, ref Guid id, IntPtr layout, out Profile profile);
            void EnumProfiles();
            void ReleaseInputProcessor();
            void RegisterProfile();
            void UnregisterProfile();
            [PreserveSig]
            int GetActiveProfile(ref Guid category, out Profile profile);
        }
    }
}
