using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace YFaster.Core.Cad
{
    /// <summary>
    /// Một ô chữ của khung tên dạng "khung XREF/block không thuộc tính + chữ TEXT/MTEXT gõ đè lên ô".
    /// Tọa độ trong hệ tọa độ của khung (đã bỏ tỉ lệ, xoay, vị trí chèn) nên dùng được cho khung A1, A3 khác tỉ lệ.
    /// </summary>
    [Description("Một ô chữ trong mẫu khung tên (tọa độ theo hệ của khung).")]
    public sealed class TextFieldDef
    {
        [Description("Tên cột trên bảng, ví dụ TEN_BAN_VE.")]
        public string Name { get; set; } = string.Empty;
        [Description("Điểm neo của chữ mẫu (điểm chèn/căn lề).")]
        public double AnchorX { get; set; }
        public double AnchorY { get; set; }
        [Description("Khung bao chữ mẫu.")]
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }
        [Description("Chiều cao chữ mẫu (hệ khung), dùng làm dung sai.")]
        public double Height { get; set; }
    }

    [Description("Mẫu ô chữ của một khung tên (theo tên block/XREF khung).")]
    public sealed class TextFrameTemplate
    {
        [Description("Tên block hoặc XREF khung tên.")]
        public string FrameName { get; set; } = string.Empty;
        [Description("Kích thước khung lúc lập mẫu, để không áp nhầm cho khung khác bố cục nhưng cùng tên.")]
        public double FrameWidth { get; set; }
        public double FrameHeight { get; set; }
        public List<TextFieldDef> Fields { get; set; } = new List<TextFieldDef>();
    }

    /// <summary>Chữ ứng viên đã đổi về hệ tọa độ khung.</summary>
    public sealed class TextCandidate
    {
        public TextCandidate(string handle, double anchorX, double anchorY, string text)
        {
            Handle = handle;
            AnchorX = anchorX;
            AnchorY = anchorY;
            Text = text;
        }

        public string Handle { get; }
        public double AnchorX { get; }
        public double AnchorY { get; }
        public string Text { get; }
    }

    /// <summary>Ghép chữ vào ô chữ của mẫu.</summary>
    public static class TextFieldMatcher
    {
        /// <summary>Độ nới vùng dò theo phương ngang, tính theo chiều cao chữ.</summary>
        public const double GrowX = 1.5;

        /// <summary>Độ nới theo phương đứng: nhỏ hơn, để ô trống không nhận nhầm chữ của hàng trên/dưới.</summary>
        public const double GrowY = 0.5;

        /// <summary>
        /// Với mỗi ô: chọn chữ có điểm neo nằm trong khung bao chữ mẫu (đã nới) và gần điểm neo mẫu nhất.
        /// Mỗi chữ chỉ thuộc một ô. Ô không có chữ → không có khóa.
        /// </summary>
        public static Dictionary<string, TextCandidate> Match(TextFrameTemplate template, IEnumerable<TextCandidate> candidates) =>
            MatchAll(new[] { new KeyValuePair<TextFrameTemplate, IEnumerable<TextCandidate>>(template, candidates) })[0];

        /// <summary>
        /// Ghép cho mọi khung trong cùng một không gian: mỗi chữ (theo handle) chỉ thuộc một ô của một khung,
        /// kể cả khi hai khung chồng nhau. Kết quả cùng thứ tự với <paramref name="frames"/>.
        /// </summary>
        public static List<Dictionary<string, TextCandidate>> MatchAll(
            IReadOnlyList<KeyValuePair<TextFrameTemplate, IEnumerable<TextCandidate>>> frames)
        {
            var pairs = new List<(int Frame, TextFieldDef Field, TextCandidate Cand, double Dist)>();
            var result = new List<Dictionary<string, TextCandidate>>();
            for (int i = 0; i < frames.Count; i++)
            {
                result.Add(new Dictionary<string, TextCandidate>(StringComparer.OrdinalIgnoreCase));
                foreach (var c in frames[i].Value)
                    foreach (var f in frames[i].Key.Fields)
                    {
                        double h = Math.Max(f.Height, 1e-9), gx = h * GrowX, gy = h * GrowY;
                        if (c.AnchorX < f.MinX - gx || c.AnchorX > f.MaxX + gx || c.AnchorY < f.MinY - gy || c.AnchorY > f.MaxY + gy) continue;
                        double dx = c.AnchorX - f.AnchorX, dy = c.AnchorY - f.AnchorY;
                        pairs.Add((i, f, c, Math.Sqrt(dx * dx + dy * dy)));
                    }
            }

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in pairs.OrderBy(p => p.Dist))
            {
                if (result[p.Frame].ContainsKey(p.Field.Name) || used.Contains(p.Cand.Handle)) continue;
                result[p.Frame][p.Field.Name] = p.Cand;
                used.Add(p.Cand.Handle);
            }
            return result;
        }

        /// <summary>Ô đã có trong mẫu trùng vị trí với ô mới (điểm neo cách nhau dưới nửa chiều cao chữ), null nếu không có.</summary>
        public static TextFieldDef? FindSameCell(TextFrameTemplate template, TextFieldDef field) =>
            template.Fields.FirstOrDefault(f =>
                Math.Abs(f.AnchorX - field.AnchorX) < 0.5 * Math.Max(f.Height, field.Height)
                && Math.Abs(f.AnchorY - field.AnchorY) < 0.5 * Math.Max(f.Height, field.Height));

        /// <summary>
        /// Kích thước khung trên bản vẽ có khớp khung lúc lập mẫu không (sai lệch tới 2 %, không kể xoay 90°).
        /// Mẫu cũ chưa lưu kích thước → coi là khớp.
        /// </summary>
        public static bool SameFrameSize(TextFrameTemplate template, double width, double height)
        {
            if (template.FrameWidth <= 0 || template.FrameHeight <= 0) return true;
            double a = Math.Max(template.FrameWidth, template.FrameHeight), b = Math.Min(template.FrameWidth, template.FrameHeight);
            return Math.Abs(Math.Max(width, height) - a) <= 0.02 * a && Math.Abs(Math.Min(width, height) - b) <= 0.02 * b;
        }

        /// <summary>Tên cột hợp lệ, không trùng trong mẫu: chữ hoa, khoảng trắng → "_".</summary>
        public static string NormalizeName(string? name, IEnumerable<string> existing, int index)
        {
            string n = (name ?? string.Empty).Trim().ToUpperInvariant().Replace(' ', '_');
            if (n.Length == 0) n = "O" + index;
            var set = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
            string baseName = n;
            for (int i = 2; set.Contains(n); i++) n = baseName + "_" + i;
            return n;
        }
    }
}
