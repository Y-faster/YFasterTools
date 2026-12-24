using System.Drawing;

namespace YFaster.UI.Design
{
    /// <summary>
    /// Token giao diện chung YFaster, bản "Graphite" (Glass + Fluent, Yan chọn 2026-12-24 sau review giao diện).
    /// Giữ than chì và cam đất của design system KCAD nhưng bỏ kính trang trí: các tầng nền đặc kiểu Windows 11,
    /// viền rõ, bo 4, nút chính cam sáng chữ tối (chế độ tối). Có bộ sáng theo COLORTHEME của AutoCAD
    /// (<see cref="ThemeHelper.IsDark"/>). Tên lớp giữ "Glass" để mã cũ không phải đổi.
    /// Quy ước: form và control KHÔNG dùng mã màu rời, chỉ dùng tên token ở đây (test UiSourceRulesTests).
    /// </summary>
    /// <remarks>
    /// Tỷ lệ tương phản (WCAG) ghi trong docs/design/GIAO-DIEN-PHUONG-AN.md và báo cáo review 24/12.
    /// Màu vùng vẽ AutoCAD dùng để đo là ước lượng; đo trên máy thật rồi chỉnh Layer0 nếu cần.
    /// </remarks>
    public static class GlassTokens
    {
        private static Set T => ThemeHelper.IsDark ? Dark : Light;

        // ---- Tầng nền ----
        /// <summary>Tầng 0: nền cửa sổ/palette.</summary>
        public static Color Layer0 => T.Layer0;
        /// <summary>Tầng 1: thẻ, nền bảng.</summary>
        public static Color Layer1 => T.Layer1;
        public static Color Layer1Border => T.Layer1Border;
        /// <summary>Dải nút đáy hộp thoại.</summary>
        public static Color Footer => T.Footer;
        public static Color FooterBorder => T.FooterBorder;
        /// <summary>Viền cửa sổ (DWM Windows 11; Windows 10 form tự vẽ): ≥ 3:1 với vùng vẽ.</summary>
        public static Color WindowBorder => T.WindowBorder;

        // ---- Tên cũ (bản Glass 17/12) ánh xạ sang tầng đặc ----
        public static Color BackdropTop => T.Layer0;
        public static Color BackdropBottom => T.Layer0;
        public static Color GlowA => Color.Transparent;
        public static Color GlowB => Color.Transparent;
        public static Color GlassFill => T.Layer1;
        public static Color GlassFillStrong => T.Layer1;
        public static Color GlassBorder => T.Layer1Border;
        public static Color GlassHighlight => Color.Transparent;
        public static Color Plate => T.Layer1;

        // ---- Ô nhập ----
        public static Color InputBack => T.InputBack;
        /// <summary>Viền ô nhập ≥ 3:1 với thẻ.</summary>
        public static Color InputBorder => T.InputBorder;
        public static Color InputHover => T.InputHover;

        // ---- Chữ ----
        public static Color Fore => T.Fore;
        public static Color Muted => T.Muted;
        /// <summary>Chữ gợi ý / control bị khóa.</summary>
        public static Color Disabled => T.Disabled;

        // ---- Nhấn (CHỈ cho thao tác) ----
        public static Color Accent => T.Accent;
        public static Color AccentHover => T.AccentHover;
        public static Color AccentPressed => T.AccentPressed;
        /// <summary>Chữ trên nút chính: tối trên cam sáng (chế độ tối), trắng trên cam đậm (chế độ sáng).</summary>
        public static Color AccentFore => T.AccentFore;
        /// <summary>Chữ cam: liên kết, mục đang mở.</summary>
        public static Color AccentText => T.AccentText;
        public static Color AccentTop => T.Accent;
        public static Color AccentBottom => T.Accent;
        /// <summary>Viền/gạch đáy focus 2 px.</summary>
        public static Color FocusRing => T.Focus;

        // ---- Nút phụ ----
        public static Color Secondary => T.Secondary;
        public static Color SecondaryHover => T.SecondaryHover;
        public static Color SecondaryPressed => T.SecondaryPressed;

        // ---- Trạng thái (luôn kèm chữ/biểu tượng; không dùng cho đào/đắp — đó là màu ACI) ----
        public static Color Ok => T.Ok;
        public static Color Warn => T.Warn;
        public static Color Danger => T.Danger;
        /// <summary>Nền mờ của chip trạng thái.</summary>
        public static Color Soft(Color c) => Color.FromArgb(ThemeHelper.IsDark ? 36 : 28, c);

        // ---- Bảng ----
        public static Color GridBack => T.GridBack;
        public static Color GridBackAlt => T.GridBackAlt;
        public static Color GridHeader => T.GridHeader;
        public static Color GridLine => T.GridLine;
        public static Color GridSelection => T.Selection;
        /// <summary>Vạch trái 3 px của dòng đang chọn.</summary>
        public static Color SelectionBar => T.SelectionBar;

        // ---- Hình khối (px ở 96 DPI, lưới 4) ----
        public const int RadiusDialog = 8;
        public const int RadiusCard = 8;
        public const int RadiusButton = 4;
        public const int RadiusControl = 4;
        public const int RadiusInput = 4;
        public const int ControlHeight = 28;
        public const int ButtonHeight = 28;
        public const int Gap = 12;
        public const int Padding = 16;

        // ---- Chữ ----
        // Không tự dò "Plus Jakarta Sans": máy có cài và máy không cài sẽ ra hai giao diện khác nhau (review 24/12).
        public static readonly string[] FontFamilies = { "Segoe UI Variable Text", "Segoe UI" };
        /// <summary>Font tiêu đề Semibold (GDI coi là họ riêng); không có thì dùng Bold của font thường.</summary>
        public static readonly string[] TitleFamilies = { "Segoe UI Variable Display Semib", "Segoe UI Semibold" };
        public const float FontSize = 9F;
        public const float TitleSize = 11F;
        public const float CaptionSize = 8.5F;

        private static readonly Set Dark = new Set
        {
            Layer0 = Hex(0x1B1D21), Layer1 = Hex(0x232629), Layer1Border = Hex(0x3A3E45),
            Footer = Hex(0x202327), FooterBorder = Hex(0x33373D), WindowBorder = Hex(0x7A828D),
            InputBack = Hex(0x2A2D31), InputBorder = Hex(0x737B86), InputHover = Hex(0x30343A),
            Fore = Hex(0xF0F2F4), Muted = Hex(0xB4BCC6), Disabled = Hex(0x8D96A1),
            Accent = Hex(0xE07A3A), AccentHover = Hex(0xE8834A), AccentPressed = Hex(0xC96A2F),
            AccentFore = Hex(0x141518), AccentText = Hex(0xF29A5E), Focus = Hex(0xE07A3A),
            Secondary = Hex(0x2E3236), SecondaryHover = Hex(0x363A40), SecondaryPressed = Hex(0x3E434A),
            Ok = Hex(0x5BD68A), Warn = Hex(0xF2C14E), Danger = Hex(0xF47C7C),
            GridBack = Hex(0x232629), GridBackAlt = Hex(0x26292D), GridHeader = Hex(0x2A2D31), GridLine = Hex(0x33373D),
            Selection = Hex(0x4A3426), SelectionBar = Hex(0xE07A3A),
        };

        private static readonly Set Light = new Set
        {
            Layer0 = Hex(0xF3F4F6), Layer1 = Hex(0xFFFFFF), Layer1Border = Hex(0xD6D9DE),
            Footer = Hex(0xEEF0F2), FooterBorder = Hex(0xD6D9DE), WindowBorder = Hex(0x8A9099),
            InputBack = Hex(0xFFFFFF), InputBorder = Hex(0x868D97), InputHover = Hex(0xF5F6F8),
            Fore = Hex(0x1B1D21), Muted = Hex(0x5B636E), Disabled = Hex(0x646C78),
            Accent = Hex(0xA9481A), AccentHover = Hex(0x96401A), AccentPressed = Hex(0x84381A),
            AccentFore = Hex(0xFFFFFF), AccentText = Hex(0xA9481A), Focus = Hex(0xA9481A),
            Secondary = Hex(0xFFFFFF), SecondaryHover = Hex(0xF0F1F3), SecondaryPressed = Hex(0xE4E6E9),
            Ok = Hex(0x1E7B45), Warn = Hex(0x8A5A00), Danger = Hex(0xB42318),
            GridBack = Hex(0xFFFFFF), GridBackAlt = Hex(0xF8F9FA), GridHeader = Hex(0xEEF0F2), GridLine = Hex(0xE3E6EA),
            Selection = Hex(0xF6E3D6), SelectionBar = Hex(0xA9481A),
        };

        private static Color Hex(int rgb) => Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

        private sealed class Set
        {
            public Color Layer0, Layer1, Layer1Border, Footer, FooterBorder, WindowBorder;
            public Color InputBack, InputBorder, InputHover;
            public Color Fore, Muted, Disabled;
            public Color Accent, AccentHover, AccentPressed, AccentFore, AccentText, Focus;
            public Color Secondary, SecondaryHover, SecondaryPressed;
            public Color Ok, Warn, Danger;
            public Color GridBack, GridBackAlt, GridHeader, GridLine, Selection, SelectionBar;
        }
    }
}
