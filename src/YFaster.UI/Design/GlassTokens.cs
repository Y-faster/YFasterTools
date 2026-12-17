using System.Drawing;

namespace YFaster.UI.Design
{
    /// <summary>
    /// Token giao diện "Glass Liquid" (phương án A, Yan chọn 2026-12-17) dùng chung cho mọi form và palette.
    /// BẢN TẠM: giá trị do Claude diễn giải, chỉnh lại khi có token gốc của app kiểm toán KCAD.
    /// Quy ước: form và control KHÔNG dùng mã màu rời, chỉ dùng tên token ở đây.
    /// </summary>
    /// <remarks>
    /// Kính ở đây là kính giả lập: nền phía sau được vẽ (gradient + 2 vầng sáng), các lớp kính bán trong suốt vẽ chồng lên.
    /// Không dùng kính mờ thật của Windows trong vùng client vì control gốc (TextBox, ComboBox, DataGridView) vẽ bằng GDI
    /// sẽ bị thủng/nhòe; palette (cửa sổ con của AutoCAD) cũng không nhận được hiệu ứng nền của DWM.
    /// </remarks>
    public static class GlassTokens
    {
        // ---- Nền phía sau kính (backdrop) ----
        public static readonly Color BackdropTop = Color.FromArgb(0x10, 0x24, 0x36);
        public static readonly Color BackdropBottom = Color.FromArgb(0x0A, 0x15, 0x21);
        /// <summary>Vầng sáng xanh ngọc góc trên phải.</summary>
        public static readonly Color GlowA = Color.FromArgb(70, 0x38, 0xBD, 0xF8);
        /// <summary>Vầng sáng tím lam góc dưới trái.</summary>
        public static readonly Color GlowB = Color.FromArgb(50, 0x81, 0x8C, 0xF8);

        // ---- Lớp kính ----
        /// <summary>Thẻ/khối kính thường (≈ rgba(22,34,52,.40)).</summary>
        public static readonly Color GlassFill = Color.FromArgb(102, 0x16, 0x22, 0x34);
        /// <summary>Kính đậm cho vùng nhiều chữ (thân hộp thoại, bảng) để chữ 12px đạt tương phản 4.5:1.</summary>
        public static readonly Color GlassFillStrong = Color.FromArgb(170, 0x12, 0x1C, 0x2C);
        public static readonly Color GlassBorder = Color.FromArgb(41, 255, 255, 255);
        /// <summary>Vệt sáng 1px mép trên của kính.</summary>
        public static readonly Color GlassHighlight = Color.FromArgb(64, 255, 255, 255);

        // ---- Control gốc (không trong suốt được): màu đặc tương đương kính đặt trên nền ----
        public static readonly Color InputBack = Color.FromArgb(0x18, 0x29, 0x3B);
        public static readonly Color InputBorder = Color.FromArgb(0x35, 0x4B, 0x62);
        public static readonly Color InputHover = Color.FromArgb(0x20, 0x34, 0x4A);

        // ---- Chữ ----
        public static readonly Color Fore = Color.FromArgb(0xF1, 0xF6, 0xFB);
        public static readonly Color Muted = Color.FromArgb(0xA9, 0xBC, 0xCD);
        public static readonly Color Disabled = Color.FromArgb(0x6B, 0x7E, 0x90);

        // ---- Nhấn và trạng thái ----
        public static readonly Color Accent = Color.FromArgb(0x38, 0xBD, 0xF8);
        public static readonly Color AccentTop = Color.FromArgb(0x5C, 0xD0, 0xFF);
        public static readonly Color AccentBottom = Color.FromArgb(0x2E, 0xA8, 0xE6);
        public static readonly Color AccentFore = Color.FromArgb(0x04, 0x20, 0x2E);
        public static readonly Color Ok = Color.FromArgb(0x4A, 0xDE, 0x80);
        public static readonly Color Warn = Color.FromArgb(0xFB, 0xBF, 0x24);
        public static readonly Color Danger = Color.FromArgb(0xF8, 0x71, 0x71);
        /// <summary>Nền mờ của chip trạng thái: màu trạng thái ở 14%.</summary>
        public static Color Soft(Color c) => Color.FromArgb(36, c);

        // ---- Bảng ----
        public static readonly Color GridBack = Color.FromArgb(0x12, 0x20, 0x2F);
        public static readonly Color GridBackAlt = Color.FromArgb(0x15, 0x26, 0x37);
        public static readonly Color GridHeader = Color.FromArgb(0x17, 0x2B, 0x3E);
        public static readonly Color GridLine = Color.FromArgb(0x24, 0x38, 0x4C);
        public static readonly Color GridSelection = Color.FromArgb(0x1C, 0x4E, 0x6B);

        // ---- Hình khối (px ở 96 DPI) ----
        public const int RadiusDialog = 14;
        public const int RadiusCard = 12;
        public const int RadiusButton = 10;
        public const int RadiusControl = 8;
        public const int ControlHeight = 32;
        public const int ButtonHeight = 34;
        public const int Gap = 12;
        public const int Padding = 16;

        // ---- Chữ ----
        /// <summary>Segoe UI Variable có trên Windows 11, Windows 10 lùi về Segoe UI.</summary>
        public static readonly string[] FontFamilies = { "Segoe UI Variable Text", "Segoe UI" };
        public const float FontSize = 9F;
        public const float TitleSize = 10.5F;
        public const float CaptionSize = 8F;
    }
}
