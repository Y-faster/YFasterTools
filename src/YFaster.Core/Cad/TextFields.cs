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
        /// <summary>Hệ số nới khung bao chữ mẫu, tính theo chiều cao chữ.</summary>
        public const double GrowHeights = 1.5;

        /// <summary>
        /// Với mỗi ô: chọn chữ có điểm neo nằm trong khung bao chữ mẫu (nới <see cref="GrowHeights"/> lần chiều cao chữ)
        /// và gần điểm neo mẫu nhất. Mỗi chữ chỉ thuộc một ô (ô gần hơn được ưu tiên). Ô không có chữ → không có khóa.
        /// </summary>
        public static Dictionary<string, TextCandidate> Match(TextFrameTemplate template, IEnumerable<TextCandidate> candidates)
        {
            var cands = candidates.ToList();
            var pairs = new List<(TextFieldDef Field, TextCandidate Cand, double Dist)>();
            foreach (var f in template.Fields)
            {
                double g = Math.Max(f.Height, 1e-9) * GrowHeights;
                foreach (var c in cands)
                {
                    if (c.AnchorX < f.MinX - g || c.AnchorX > f.MaxX + g || c.AnchorY < f.MinY - g || c.AnchorY > f.MaxY + g) continue;
                    double dx = c.AnchorX - f.AnchorX, dy = c.AnchorY - f.AnchorY;
                    pairs.Add((f, c, Math.Sqrt(dx * dx + dy * dy)));
                }
            }

            var result = new Dictionary<string, TextCandidate>(StringComparer.OrdinalIgnoreCase);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in pairs.OrderBy(p => p.Dist))
            {
                if (result.ContainsKey(p.Field.Name) || used.Contains(p.Cand.Handle)) continue;
                result[p.Field.Name] = p.Cand;
                used.Add(p.Cand.Handle);
            }
            return result;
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
