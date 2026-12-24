using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YFaster.Core.CapNuoc
{
    /// <summary>Nhận loại phụ kiện, thiết bị: loại người dùng đã gán → PartType → tên họ → mô tả. Không nhận ra thì Chưa phân loại.</summary>
    public static class CnClassifier
    {
        private static readonly (CnPartKind Kind, Regex Pattern)[] FittingPatterns =
        {
            (CnPartKind.Te, Rx("tee|wye|tê")),
            (CnPartKind.Thap, Rx("cross(?![- ]?link)|thập")),
            (CnPartKind.Cut, Rx("elbow|bend|cút")),
            (CnPartKind.Con, Rx("reducer|côn")),
            (CnPartKind.NutBit, Rx("cap(?! nuoc)|plug|blind flange|nút bịt|bịt")),
            (CnPartKind.MoiNoi, Rx("coupling|sleeve|union|măng sông|mối nối")),
        };

        private static readonly (CnPartKind Kind, Regex Pattern)[] DevicePatterns =
        {
            (CnPartKind.TruCuuHoa, Rx("hydrant|fire ?hydrant|trụ cứu hỏa|trụ cứu hoả|trụ chữa cháy")),
            (CnPartKind.DongHo, Rx("water ?meter|flow ?meter|meter|đồng hồ")),
            (CnPartKind.Van, Rx("valve|van")),
        };

        private static Regex Rx(string words) => new Regex(@"(?<!\p{L})(?:" + words.Normalize(NormalizationForm.FormC) + @")s?(?!\p{L})",
                                                           RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Khóa nhớ loại: "F|PartType|họ" cho phụ kiện, "A|PartType|họ" cho thiết bị; họ rỗng thì dùng mô tả.</summary>
        public static string Key(CnPart p)
        {
            string name = !string.IsNullOrWhiteSpace(p.Family) ? p.Family : p.Description;
            return (p.IsAppurtenance ? "A|" : "F|") + (p.PartType ?? string.Empty).Trim() + "|" + (name ?? string.Empty).Trim();
        }

        /// <summary>Loại tự nhận, chưa xét loại người dùng gán.</summary>
        public static CnPartKind Guess(CnPart p)
        {
            // Họ của Fitting và Appurtenance khác nhau nhưng catalog tự dựng có thể đặt lẫn: xét nhóm đúng trước, nhóm kia sau
            var first = p.IsAppurtenance ? DevicePatterns : FittingPatterns;
            var second = p.IsAppurtenance ? FittingPatterns : DevicePatterns;
            var texts = new[] { SplitCamel(p.PartType), p.Family, p.Description }.Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Normalize(NormalizationForm.FormC).Replace('_', ' ')).ToList();
            // Thiết bị: PartType có thể chỉ ghi chung là Valve, nên tìm trụ và đồng hồ trên mọi chuỗi trước khi kết luận là van
            if (p.IsAppurtenance)
                foreach (var (kind, pattern) in DevicePatterns)
                    if (texts.Any(pattern.IsMatch)) return kind;
            foreach (string t in texts)
                foreach (var set in new[] { first, second })
                    foreach (var (kind, pattern) in set)
                        if (pattern.IsMatch(t)) return kind;
            return CnPartKind.ChuaPhanLoai;
        }

        /// <summary>Loại cuối cùng: ưu tiên loại người dùng đã gán.</summary>
        public static CnPartKind Classify(CnPart p, IEnumerable<CnKindRule>? rules)
        {
            string key = Key(p);
            var r = rules?.LastOrDefault(x => x != null && string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
            return r != null ? r.Kind : Guess(p);
        }

        /// <summary>Van, trụ, đồng hồ là thiết bị; chưa phân loại thì theo nhóm gốc trong Civil 3D.</summary>
        public static bool IsDevice(CnPart p, CnPartKind kind)
            => kind == CnPartKind.ChuaPhanLoai ? p.IsAppurtenance : kind >= CnPartKind.Van;

        public static string KindText(CnPartKind k)
        {
            switch (k)
            {
                case CnPartKind.Te: return "Tê";
                case CnPartKind.Thap: return "Thập";
                case CnPartKind.Cut: return "Cút";
                case CnPartKind.Con: return "Côn";
                case CnPartKind.NutBit: return "Nút bịt";
                case CnPartKind.MoiNoi: return "Mối nối";
                case CnPartKind.Van: return "Van";
                case CnPartKind.TruCuuHoa: return "Trụ cứu hỏa";
                case CnPartKind.DongHo: return "Đồng hồ";
                default: return "Chưa phân loại";
            }
        }

        private static readonly Regex AngleText = new Regex(@"(\d+(?:[.,]\d+)?)(?:\s*°|\s*độ(?!\p{L})(?!\s*(?:dày|cứng|bền|sâu|dốc))|[\s-]*deg(?:ree)?s?(?!\p{L}))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Góc ghi trong mô tả catalog, ví dụ "110 mm x 90 deg"; không có → null.</summary>
        public static double? AngleFromText(string? text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var m = AngleText.Match(text!.Normalize(NormalizationForm.FormC));
            return m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0 && v <= 180
                ? v : (double?)null;
        }

        /// <summary>Cỡ theo các cổng: "DN110", hoặc "DN160x110" khi các cổng khác nhau (lớn trước).</summary>
        public static string SizeText(IEnumerable<int>? ports)
        {
            var d = (ports ?? Enumerable.Empty<int>()).Where(x => x > 0).Distinct().OrderByDescending(x => x).ToList();
            return d.Count == 0 ? string.Empty : "DN" + string.Join("x", d.Select(x => x.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>"FireHydrant" → "Fire Hydrant" để so theo từ.</summary>
        private static string SplitCamel(string? s) => string.IsNullOrEmpty(s) ? string.Empty : Regex.Replace(s!, "(?<=[a-z])(?=[A-Z])", " ");
    }
}
