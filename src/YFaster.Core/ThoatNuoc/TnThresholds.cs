using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using YFaster.Core.Standards;

namespace YFaster.Core.ThoatNuoc
{
    [Description("Một ngưỡng theo đường kính.")]
    public sealed class TnDiameterValue
    {
        [Description("Đường kính (mm) ghi trong mã ngưỡng.")] public int DiameterMm { get; set; }
        public double Value { get; set; }
        [Description("Mã ngưỡng trong standards.vi.json.")] public string Id { get; set; } = string.Empty;
    }

    /// <summary>Vị trí đặt cống để chọn ngưỡng độ sâu chôn.</summary>
    public enum CoverLocation
    {
        [Description("Dưới lòng đường xe chạy")] DuoiDuong = 0,
        [Description("Dưới vỉa hè")] ViaHe = 1,
    }

    /// <summary>
    /// Bộ ngưỡng Thoát nước đọc từ cấu hình tiêu chuẩn. Không có số mặc định trong code: thiếu giá trị thì
    /// bước kiểm tra tương ứng bị bỏ qua (xem <see cref="PipeNetworkChecker"/>).
    /// </summary>
    [Description("Ngưỡng TCVN 7957 dùng khi soát mạng cống.")]
    public sealed class TnThresholds
    {
        public const string MinSlopePrefix = "tn.doc_toi_thieu_d";
        public const string MaxSpacingPrefix = "tn.kc_gieng_tham_toi_da_d";
        public const string CoverRoadId = "tn.do_sau_chon_duoi_duong";
        public const string CoverSidewalkId = "tn.do_sau_chon_via_he";
        public const string DropMaxId = "tn.chenh_cao_giat_cap_toi_da";

        [Description("Độ dốc tối thiểu (‰) theo đường kính.")] public List<TnDiameterValue> MinSlope { get; set; } = new List<TnDiameterValue>();
        [Description("Khoảng cách giếng tối đa (m) theo đường kính.")] public List<TnDiameterValue> MaxSpacing { get; set; } = new List<TnDiameterValue>();
        [Description("Độ sâu chôn tối thiểu dưới đường (m).")] public double? CoverRoad { get; set; }
        [Description("Độ sâu chôn tối thiểu dưới vỉa hè (m).")] public double? CoverSidewalk { get; set; }
        [Description("Chênh cao giật cấp tối đa tại giếng thường (m); vượt thì cảnh báo cần giếng chuyển bậc.")] public double? DropMax { get; set; }
        [Description("Ghi chú khi đọc cấu hình (ngưỡng chưa nhập, chưa đối chiếu).")] public List<string> Notes { get; set; } = new List<string>();

        /// <summary>
        /// Đọc các mục tn.* từ cấu hình. Mục có Value = null ghi vào Notes ("chưa nhập"); mục ChuaDoiChieu có giá trị
        /// ghi vào Notes ("chưa đối chiếu"). cfg null → bộ ngưỡng rỗng kèm ghi chú.
        /// </summary>
        public static TnThresholds FromConfig(StandardsConfig? cfg)
        {
            var t = new TnThresholds();
            if (cfg == null)
            {
                t.Notes.Add("Không có tệp ngưỡng tiêu chuẩn standards.vi.json: mọi bước kiểm tra cần ngưỡng bị bỏ qua.");
                return t;
            }
            var missing = new List<string>();
            var unverified = new List<string>();
            foreach (var item in cfg.Items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Id)) continue;
                string id = item.Id.Trim();
                bool used = false;
                if (TryDiameter(id, MinSlopePrefix, out int d1))
                {
                    used = true;
                    if (item.Value.HasValue) t.MinSlope.Add(new TnDiameterValue { DiameterMm = d1, Value = item.Value.Value, Id = id });
                }
                else if (TryDiameter(id, MaxSpacingPrefix, out int d2))
                {
                    used = true;
                    if (item.Value.HasValue) t.MaxSpacing.Add(new TnDiameterValue { DiameterMm = d2, Value = item.Value.Value, Id = id });
                }
                else if (id.Equals(CoverRoadId, StringComparison.OrdinalIgnoreCase))
                {
                    used = true;
                    t.CoverRoad = item.Value;
                }
                else if (id.Equals(CoverSidewalkId, StringComparison.OrdinalIgnoreCase))
                {
                    used = true;
                    t.CoverSidewalk = item.Value;
                }
                else if (id.Equals(DropMaxId, StringComparison.OrdinalIgnoreCase))
                {
                    used = true;
                    t.DropMax = item.Value;
                }
                if (!used) continue;
                if (!item.Value.HasValue) missing.Add(id);
                else if (item.Status == VerificationStatus.ChuaDoiChieu) unverified.Add(id);
            }
            t.MinSlope = t.MinSlope.OrderBy(v => v.DiameterMm).ToList();
            t.MaxSpacing = t.MaxSpacing.OrderBy(v => v.DiameterMm).ToList();
            if (missing.Count > 0)
                t.Notes.Add("Chưa nhập giá trị (TCVN 7957:2023): " + string.Join(", ", missing) + ".");
            if (unverified.Count > 0)
                t.Notes.Add("Ngưỡng chưa đối chiếu toàn văn tiêu chuẩn: " + string.Join(", ", unverified) + ".");
            return t;
        }

        /// <summary>Độ sâu chôn tối thiểu theo vị trí; null nếu chưa nhập.</summary>
        public double? CoverFor(CoverLocation location) => location == CoverLocation.ViaHe ? CoverSidewalk : CoverRoad;

        /// <summary>
        /// Tra ngưỡng theo đường kính: đúng D; không có thì mục D lớn nhất ≤ D thực (phía an toàn cho cả độ dốc tối thiểu
        /// và khoảng cách giếng tối đa); D nhỏ hơn mọi mục → mục nhỏ nhất. Danh sách rỗng → null.
        /// </summary>
        public static TnDiameterValue? Lookup(IReadOnlyList<TnDiameterValue> table, int diameterMm, out bool exact)
        {
            exact = false;
            if (table == null || table.Count == 0) return null;
            var sorted = table.OrderBy(v => v.DiameterMm).ToList();
            var hit = sorted.LastOrDefault(v => v.DiameterMm <= diameterMm);
            if (hit == null) hit = sorted[0];
            exact = hit.DiameterMm == diameterMm;
            return hit;
        }

        private static readonly Regex DiameterSuffix = new Regex(@"^(\d{2,5})$", RegexOptions.CultureInvariant);

        private static bool TryDiameter(string id, string prefix, out int mm)
        {
            mm = 0;
            if (!id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            var m = DiameterSuffix.Match(id.Substring(prefix.Length));
            return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out mm) && mm > 0;
        }

        /// <summary>Danh sách dòng mô tả ngưỡng để hiển thị trên form (mã, giá trị hoặc "chưa nhập").</summary>
        public static List<string[]> Describe(StandardsConfig? cfg)
        {
            var rows = new List<string[]>();
            if (cfg == null) return rows;
            foreach (var item in cfg.Items)
            {
                if (item == null || item.Id == null || !item.Id.StartsWith("tn.", StringComparison.OrdinalIgnoreCase)) continue;
                rows.Add(new[]
                {
                    item.Id,
                    item.Description ?? string.Empty,
                    item.Value.HasValue ? item.Value.Value.ToString("0.####", CultureInfo.CurrentCulture) + " " + item.Unit : "chưa nhập",
                    item.Status == VerificationStatus.DaDoiChieu ? "Đã đối chiếu" : "Chưa đối chiếu",
                });
            }
            return rows;
        }
    }
}
