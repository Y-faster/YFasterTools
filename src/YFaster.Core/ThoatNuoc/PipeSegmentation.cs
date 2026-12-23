using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;

namespace YFaster.Core.ThoatNuoc
{
    [Description("Chiều dài một đốt cống theo đường kính trong (catalogue nhà sản xuất).")]
    public sealed class TnSegmentBySize
    {
        [Description("Đường kính trong (mm).")] public int DiameterMm { get; set; }
        [Description("Chiều dài hữu dụng một đốt (m).")] public double Length { get; set; }
    }

    [Description("Quy tắc phân đốt cho một nhóm vật liệu: đốt cố định (Length) hoặc theo đường kính (BySize).")]
    public sealed class TnSegmentRule
    {
        [Description("Tên nhóm, ví dụ \"HDPE\", \"BTCT\".")] public string Name { get; set; } = string.Empty;
        [Description("Từ khóa nhận vật liệu, so nguyên từ (không dấu, không phân biệt hoa thường) với Vật liệu rồi tới Tên cỡ của cống.")]
        public List<string> Keywords { get; set; } = new List<string>();
        [Description("Chiều dài đốt cố định (m); null = tra theo BySize.")] public double? Length { get; set; }
        [Description("Bảng chiều dài đốt theo D: lấy dòng có D lớn nhất ≤ D cống (D nhỏ hơn dòng đầu thì lấy dòng đầu).")]
        public List<TnSegmentBySize> BySize { get; set; } = new List<TnSegmentBySize>();
    }

    [Description("Kết quả phân đốt một cống.")]
    public struct TnSegmentation
    {
        public TnSegmentation(string rule, double unit, int whole, double remainder)
        {
            Rule = rule;
            UnitLength = unit;
            WholeCount = whole;
            Remainder = remainder;
        }

        [Description("Nhóm vật liệu áp dụng.")] public string Rule { get; }
        [Description("Chiều dài một đốt (m).")] public double UnitLength { get; }
        [Description("Số đốt nguyên.")] public int WholeCount { get; }
        [Description("Đốt lẻ, chiều dài thật cắt tại công trình (m); 0 = không có.")] public double Remainder { get; }
        [Description("Tổng số đốt (đốt lẻ tính 1).")] public int TotalCount => WholeCount + (Remainder > 0 ? 1 : 0);
    }

    /// <summary>
    /// Phân đốt cống theo vật liệu (phục vụ mô hình IFC chia đốt): L = chiều dài thân cống (giữa hai đầu cống theo rule
    /// "Set pipe end location" của Civil 3D), số đốt nguyên = phần nguyên L / l, đốt lẻ = phần còn lại, chiều dài thật.
    /// </summary>
    public static class PipeSegmentation
    {
        /// <summary>Đốt lẻ ngắn hơn giá trị này (m) coi như không có (sai số làm tròn).</summary>
        public const double RemainderTolerance = 0.01;

        /// <summary>
        /// Quy tắc mặc định (Yan chốt 23/12): HDPE đốt 6 m; BTCT theo đường kính, catalogue nhà sản xuất cống
        /// (D200: 2 m; D300–D1000: 4 m; D1200–D2000: 3 m). Đoạn lẻ dùng chiều dài thật.
        /// </summary>
        public static List<TnSegmentRule> DefaultRules() => new List<TnSegmentRule>
        {
            new TnSegmentRule
            {
                Name = "HDPE",
                Keywords = new List<string> { "hdpe", "polyethylene", "pvc", "nhua", "plastic" },
                Length = 6.0,
            },
            new TnSegmentRule
            {
                Name = "BTCT",
                Keywords = new List<string> { "btct", "be tong", "betong", "concrete", "rcp" },
                BySize = new List<TnSegmentBySize>
                {
                    S(200, 2), S(300, 4), S(400, 4), S(500, 4), S(600, 4), S(700, 4), S(800, 4), S(900, 4), S(1000, 4),
                    S(1200, 3), S(1250, 3), S(1500, 3), S(1800, 3), S(2000, 3),
                },
            },
        };

        private static TnSegmentBySize S(int d, double l) => new TnSegmentBySize { DiameterMm = d, Length = l };

        /// <summary>Nhóm quy tắc khớp vật liệu (ưu tiên trường Vật liệu, sau đó Tên cỡ); null = không nhận ra.</summary>
        public static TnSegmentRule? Match(IEnumerable<TnSegmentRule>? rules, string? material, string? sizeName)
        {
            var list = (rules ?? DefaultRules()).Where(r => r != null).ToList();
            foreach (string src in new[] { material, sizeName })
            {
                string text = " " + Plain(src) + " ";
                if (text.Trim().Length == 0) continue;
                text = " " + string.Join(" ", text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) + " ";
                foreach (var r in list)
                    if (r.Keywords.Any(k => Word(k).Length > 2 && text.Contains(Word(k))))
                        return r;
            }
            return null;
        }

        /// <summary>Từ khóa so nguyên từ: " be tong " khớp "Bê tông cốt thép" nhưng "pe" không khớp "Pipe".</summary>
        private static string Word(string? k) => " " + string.Join(" ", Plain(k).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) + " ";

        /// <summary>Chiều dài một đốt theo quy tắc và D (mm); null = quy tắc không có số liệu.</summary>
        public static double? UnitLength(TnSegmentRule rule, int diameterMm)
        {
            if (rule == null) throw new ArgumentNullException(nameof(rule));
            if (rule.Length.HasValue) return rule.Length.Value > 0 ? rule.Length : null;
            var rows = rule.BySize.Where(x => x != null && x.Length > 0).OrderBy(x => x.DiameterMm).ToList();
            if (rows.Count == 0) return null;
            var hit = rows.LastOrDefault(x => x.DiameterMm <= diameterMm) ?? rows[0];
            return hit.Length;
        }

        /// <summary>Phân đốt chiều dài <paramref name="length"/> (m) theo quy tắc; null = không nhận ra vật liệu hoặc không có số liệu.</summary>
        public static TnSegmentation? Split(IEnumerable<TnSegmentRule>? rules, string? material, string? sizeName, int diameterMm, double length)
        {
            var rule = Match(rules, material, sizeName);
            if (rule == null) return null;
            double? unit = UnitLength(rule, diameterMm);
            if (!unit.HasValue || length <= 0) return null;
            int whole = (int)Math.Floor((length + 1e-9) / unit.Value);
            double rem = length - (whole * unit.Value);
            if (rem < RemainderTolerance) rem = 0;
            return new TnSegmentation(rule.Name, unit.Value, whole, Math.Round(rem, 3));
        }

        /// <summary>Chữ thường, bỏ dấu tiếng Việt (đ → d), ký tự khác chữ/số thành khoảng trắng.</summary>
        internal static string Plain(string? s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder(s!.Length);
            foreach (char ch in s.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                char c = char.ToLowerInvariant(ch == 'đ' || ch == 'Đ' ? 'd' : ch);
                sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
            }
            return sb.ToString();
        }
    }
}
