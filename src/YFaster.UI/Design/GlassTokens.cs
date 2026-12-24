using System.Drawing;

namespace YFaster.UI.Design
{
    /// <summary>
    /// Token giao diện "Glass Liquid" (phương án A, Yan chọn 2026-12-17) dùng chung cho mọi form và palette.
    /// Nguồn: design system app kiểm toán áo đường KCAD (duyệt 10/12/2026: nền than chì, kính mờ, nhấn cam đất),
    /// đã chỉnh cho WinForms trong AutoCAD/Civil 3D (xem docs/design/GIAO-DIEN-PHUONG-AN.md, mục đối chiếu tương phản).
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
        public static readonly Color BackdropTop = Color.FromArgb(0x16, 0x19, 0x1D);
        public static readonly Color BackdropBottom = Color.FromArgb(0x11, 0x13, 0x16);
        /// <summary>Vầng sáng xám xanh góc trên phải; điểm sáng nhất ≈ #36404D (mốc đo tương phản của KCAD).</summary>
        public static readonly Color GlowA = Color.FromArgb(150, 0x36, 0x40, 0x4D);
        /// <summary>Vệt ấm cam đất góc dưới trái (rất nhạt).</summary>
        public static readonly Color GlowB = Color.FromArgb(26, 0xB9, 0x52, 0x1A);

        // ---- Lớp kính ----
        /// <summary>Kính KCAD rgba(30,33,38,.40): độ đục tối thiểu cho panel chứa số.</summary>
        public static readonly Color GlassFill = Color.FromArgb(102, 0x1E, 0x21, 0x26);
        /// <summary>Kính đậm cho vùng nhiều chữ (thân hộp thoại, bảng) để chữ 12px đạt tương phản 4.5:1.</summary>
        public static readonly Color GlassFillStrong = Color.FromArgb(191, 0x1E, 0x21, 0x26);
        public static readonly Color GlassBorder = Color.FromArgb(36, 255, 255, 255);
        /// <summary>Vệt sáng 1px mép trên của kính.</summary>
        public static readonly Color GlassHighlight = Color.FromArgb(56, 255, 255, 255);
        /// <summary>Viền cửa sổ (Windows 11): ≥3:1 với vùng vẽ tối #212830 của AutoCAD để form nổi không chìm vào bản vẽ.</summary>
        public static readonly Color WindowBorder = Color.FromArgb(0x6B, 0x74, 0x80);
        /// <summary>Tấm nền đặc KCAD (plate) cho bảng số, biểu đồ, sơ đồ.</summary>
        public static readonly Color Plate = Color.FromArgb(0x1B, 0x1E, 0x22);

        // ---- Control gốc (không trong suốt được): màu đặc tương đương kính đặt trên nền ----
        public static readonly Color InputBack = Color.FromArgb(0x23, 0x27, 0x2D);
        public static readonly Color InputBorder = Color.FromArgb(0x66, 0x70, 0x7C);
        public static readonly Color InputHover = Color.FromArgb(0x2A, 0x2F, 0x36);

        // ---- Chữ ----
        public static readonly Color Fore = Color.FromArgb(0xEE, 0xF1, 0xF4);
        public static readonly Color Muted = Color.FromArgb(0xAA, 0xB3, 0xBD);
        public static readonly Color Disabled = Color.FromArgb(0x7F, 0x87, 0x92);

        // ---- Nhấn và trạng thái ----
        /// <summary>Cam đất KCAD: CHỈ cho thao tác (nút chính, mục đang mở, tiến trình). Không dùng cho trạng thái.</summary>
        public static readonly Color Accent = Color.FromArgb(0xB9, 0x52, 0x1A);
        /// <summary>Chữ cam: liên kết, viền focus (6,8:1 trên ô nhập).</summary>
        public static readonly Color AccentText = Color.FromArgb(0xF2, 0x9A, 0x5E);
        /// <summary>Nút chính khi rê chuột / nhấn: TỐI dần để chữ trắng luôn ≥ 4,5:1 (4,9 → 5,7 → 6,9; review 24/12).</summary>
        public static readonly Color AccentHover = Color.FromArgb(0xA8, 0x4A, 0x17);
        public static readonly Color AccentPressed = Color.FromArgb(0x94, 0x41, 0x1A);
        /// <summary>Viền focus bàn phím (ô nhập, nút phụ): 2 px, 7,5:1 trên kính.</summary>
        public static readonly Color FocusRing = Color.FromArgb(0xF2, 0x9A, 0x5E);
        /// <summary>Vạch trái 3 px đánh dấu dòng đang chọn trong bảng (nền chọn tối chỉ 1,3:1 nên cần vạch).</summary>
        public static readonly Color SelectionBar = Color.FromArgb(0xE0, 0x77, 0x3A);
        /// <summary>Bo góc khung ô nhập vẽ quanh TextBox/ComboBox gốc.</summary>
        public const int RadiusInput = 4;
        public static readonly Color AccentTop = Color.FromArgb(0xC4, 0x5C, 0x22);
        public static readonly Color AccentBottom = Color.FromArgb(0xB9, 0x52, 0x1A);
        public static readonly Color AccentFore = Color.White;
        public static readonly Color Ok = Color.FromArgb(0x4A, 0xDE, 0x80);
        public static readonly Color Warn = Color.FromArgb(0xFB, 0xBF, 0x24);
        public static readonly Color Danger = Color.FromArgb(0xF8, 0x71, 0x71);
        // Trạng thái: luôn kèm chữ/biểu tượng. Đây là màu GIAO DIỆN; màu đào/đắp trên bản vẽ là màu ACI riêng, không dùng chung.
        /// <summary>Nền mờ của chip trạng thái: màu trạng thái ở 14%.</summary>
        public static Color Soft(Color c) => Color.FromArgb(36, c);

        // ---- Bảng ----
        public static readonly Color GridBack = Color.FromArgb(0x1B, 0x1E, 0x22);
        public static readonly Color GridBackAlt = Color.FromArgb(0x1F, 0x22, 0x27);
        public static readonly Color GridHeader = Color.FromArgb(0x23, 0x27, 0x2D);
        public static readonly Color GridLine = Color.FromArgb(0x2C, 0x31, 0x38);
        public static readonly Color GridSelection = Color.FromArgb(0x47, 0x2D, 0x20);

        // ---- Hình khối (px ở 96 DPI) ----
        public const int RadiusDialog = 16;
        public const int RadiusCard = 14;
        /// <summary>Nút dạng viên thuốc (KCAD 99): bán kính tự kẹp bằng nửa chiều cao.</summary>
        public const int RadiusButton = 99;
        public const int RadiusControl = 10;
        public const int ControlHeight = 32;
        public const int ButtonHeight = 32;
        public const int Gap = 12;
        public const int Padding = 16;

        // ---- Chữ ----
        /// <summary>Plus Jakarta Sans (font KCAD) nếu máy đã cài, không thì Segoe UI Variable (Windows 11) rồi Segoe UI.</summary>
        // Không tự dò "Plus Jakarta Sans": máy có cài và máy không cài sẽ ra hai giao diện khác nhau (review 24/12).
        // Muốn dùng font KCAD thì phải nhúng font vào bundle rồi nạp bằng PrivateFontCollection.
        public static readonly string[] FontFamilies = { "Segoe UI Variable Text", "Segoe UI" };
        public const float FontSize = 9F;
        public const float TitleSize = 10.5F;
        public const float CaptionSize = 8F;
    }
}
