using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using YFaster.Core.Export;

namespace YFaster.Core.CapDien
{
    /// <summary>Một block đọc từ bản vẽ.</summary>
    public sealed class CdBlock
    {
        public string Handle { get; set; } = string.Empty;
        public string BlockName { get; set; } = string.Empty;
        public string Layer { get; set; } = string.Empty;
        /// <summary>Tên thiết bị (từ YT_CD_COT hoặc thuộc tính của block).</summary>
        public string Name { get; set; } = string.Empty;
        public string AlignmentName { get; set; } = string.Empty;
        /// <summary>Lý trình (m), null nếu không biết.</summary>
        public double? Station { get; set; }
        /// <summary>Tọa độ bản vẽ: X = Đông.</summary>
        public double X { get; set; }
        /// <summary>Tọa độ bản vẽ: Y = Bắc.</summary>
        public double Y { get; set; }
        public string Note { get; set; } = string.Empty;
    }

    [Description("Tham số YT_CD_THONGKE: thống kê cột, đèn, tủ, móng, tiếp địa, công suất đặt.")]
    public sealed class DeviceScheduleInput
    {
        [Description("Handle các block cần thống kê. Rỗng = mọi block trong Model Space.")] public List<string> Handles { get; set; } = new List<string>();
        [Description("Khai báo thiết bị bổ sung. Bảng khai báo đã lưu trên máy luôn được dùng; mục trùng tên block thì lấy ở đây.")] public List<CdDevice> Devices { get; set; } = new List<CdDevice>();
        [Description("Khoảng cách lớn nhất tới tim tuyến (m) để ghi tuyến, lý trình cho block không do YT_CD_COT rải. Chỉ có tác dụng trong Civil 3D.")] public double MaxRouteDistance { get; set; } = 30;
        [Description("Kèm bảng cáp, tính theo Cable.")] public bool IncludeCables { get; set; }
        [Description("Tham số tính cáp, dùng khi IncludeCables = true.")] public CableInput Cable { get; set; } = new CableInput();
        [Description("Đường dẫn .xlsx để ghi kết quả. Rỗng = không ghi.")] public string? ExcelPath { get; set; }
    }

    [Description("Một thiết bị.")]
    public sealed class DeviceRow
    {
        public CdKind Kind { get; set; }
        public string Name { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public string AlignmentName { get; set; } = string.Empty;
        public double? Station { get; set; }
        [Description("X (Bắc).")] public double Northing { get; set; }
        [Description("Y (Đông).")] public double Easting { get; set; }
        [Description("Số đèn của block.")] public int Lamps { get; set; }
        [Description("Công suất đặt của block (kW).")] public double PowerKw { get; set; }
        public string Note { get; set; } = string.Empty;
        public string Handle { get; set; } = string.Empty;
    }

    [Description("Số lượng theo loại.")]
    public sealed class DeviceSum
    {
        [Description("Cột, Đèn, Tủ, Móng, Tiếp địa.")] public string Group { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    [Description("Kết quả YT_CD_THONGKE.")]
    public sealed class DeviceScheduleResult
    {
        public List<DeviceRow> Devices { get; set; } = new List<DeviceRow>();
        public List<DeviceSum> Summary { get; set; } = new List<DeviceSum>();
        [Description("Block chưa khai báo: tên và số lượng.")] public List<DeviceSum> Undeclared { get; set; } = new List<DeviceSum>();
        [Description("Tổng công suất đặt của đèn (kW).")] public double TotalPowerKw { get; set; }
        [Description("Bảng cáp, null khi không yêu cầu.")] public CableResult? Cables { get; set; }
        public List<string> Notes { get; set; } = new List<string>();
        public string ExcelPath { get; set; } = string.Empty;
    }

    /// <summary>Đổi block thành vật tư theo bảng khai báo.</summary>
    public static class DeviceSchedule
    {
        /// <summary>Block đèn cách cột có khai sẵn đèn không quá giá trị này (m) thì nhắc khả năng tính trùng.</summary>
        private const double DoubleCountDistance = 3;

        public static DeviceScheduleResult Build(IEnumerable<CdBlock> blocks, IReadOnlyDictionary<string, CdDevice> catalog)
        {
            if (blocks == null) throw new ArgumentNullException(nameof(blocks));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var res = new DeviceScheduleResult();
            var items = new List<(CdBlock Block, CdDevice Device)>();
            var unknown = new List<CdBlock>();
            foreach (var b in blocks)
            {
                if (!catalog.TryGetValue(b.BlockName, out var d)) { unknown.Add(b); continue; }
                if (d.Kind == CdKind.BoQua) continue;
                items.Add((b, d));
            }

            var natural = ThoatNuoc.NaturalComparer.Instance;
            foreach (var (b, d) in items.OrderBy(x => x.Device.Kind).ThenBy(x => x.Block.AlignmentName, natural).ThenBy(x => x.Block.Name, natural)
                                        .ThenBy(x => x.Block.Station ?? double.MaxValue))
                res.Devices.Add(new DeviceRow
                {
                    Kind = d.Kind, Name = b.Name, TypeName = d.DisplayType, AlignmentName = b.AlignmentName, Station = b.Station, Northing = b.Y, Easting = b.X,
                    Lamps = d.EffectiveLamps, PowerKw = d.EffectiveLamps * d.LampPowerW / 1000, Note = b.Note, Handle = b.Handle,
                });
            res.TotalPowerKw = res.Devices.Sum(d => d.PowerKw);

            void Sum(string group, string unit, IEnumerable<(string Type, int Count)> src)
                => res.Summary.AddRange(src.Where(x => x.Count > 0 && !string.IsNullOrWhiteSpace(x.Type)).GroupBy(x => x.Type.Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(g => new DeviceSum { Group = group, TypeName = g.Key, Unit = unit, Count = g.Sum(x => x.Count) }).OrderBy(x => x.TypeName, natural));
            Sum("Cột", "cột", items.Where(x => x.Device.Kind == CdKind.Cot).Select(x => (x.Device.DisplayType, 1)));
            Sum("Đèn", "bộ", items.Select(x => (LampName(x.Device), x.Device.EffectiveLamps)));
            Sum("Tủ", "tủ", items.Where(x => x.Device.Kind == CdKind.Tu).Select(x => (x.Device.DisplayType, 1)));
            var based = items.Where(x => x.Device.Kind != CdKind.Den).ToList();
            Sum("Móng", "móng", based.Select(x => (x.Device.Foundation ?? string.Empty, 1)));
            Sum("Tiếp địa", "bộ", based.Select(x => (x.Device.Grounding ?? string.Empty, 1)));

            res.Undeclared = unknown.GroupBy(b => b.BlockName, StringComparer.OrdinalIgnoreCase)
                .Select(g => new DeviceSum { Group = "Chưa khai báo", TypeName = g.Key, Unit = "block", Count = g.Count() })
                .OrderByDescending(x => x.Count).ThenBy(x => x.TypeName, natural).ToList();

            if (unknown.Count > 0) res.Notes.Add(unknown.Count + " block thuộc " + res.Undeclared.Count + " tên chưa khai báo: chưa có trong bảng. Khai báo thiết bị, hoặc chọn Bỏ qua nếu không phải thiết bị điện.");
            int noBase = based.Count(x => string.IsNullOrWhiteSpace(x.Device.Foundation)), noGround = based.Count(x => string.IsNullOrWhiteSpace(x.Device.Grounding));
            if (noBase > 0) res.Notes.Add(noBase + " cột, tủ chưa khai loại móng: chưa có trong số lượng móng.");
            if (noGround > 0) res.Notes.Add(noGround + " cột, tủ chưa khai tiếp địa: chưa có trong số lượng tiếp địa.");
            int noPower = items.Count(x => x.Device.EffectiveLamps > 0 && !(x.Device.LampPowerW > 0));
            if (noPower > 0) res.Notes.Add(noPower + " block có đèn nhưng chưa khai công suất: chưa có trong tổng công suất.");
            var lit = items.Where(x => x.Device.Kind == CdKind.Cot && x.Device.EffectiveLamps > 0).Select(x => x.Block).ToList();
            int twice = lit.Count == 0 ? 0 : items.Where(x => x.Device.Kind == CdKind.Den)
                .Count(x => lit.Any(p => Math.Abs(p.X - x.Block.X) <= DoubleCountDistance && Math.Abs(p.Y - x.Block.Y) <= DoubleCountDistance));
            if (twice > 0) res.Notes.Add(twice + " block đèn nằm sát cột đã khai sẵn số đèn: có thể tính trùng. Nếu đèn vẽ bằng block riêng thì để số đèn của cột bằng 0.");
            var dup = res.Devices.Where(d => d.Kind == CdKind.Cot && d.Name.Length > 0).GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (dup.Count > 0) res.Notes.Add("Tên cột trùng: " + string.Join(", ", dup.Take(10)) + (dup.Count > 10 ? "..." : string.Empty) + ".");
            return res;
        }

        /// <summary>Tên dòng đèn trong bảng tổng hợp: loại đèn kèm công suất.</summary>
        internal static string LampName(CdDevice d)
        {
            if (d.EffectiveLamps == 0) return string.Empty;
            string t = !string.IsNullOrWhiteSpace(d.LampType) ? d.LampType.Trim() : d.Kind == CdKind.Den ? d.DisplayType : "Đèn trên " + d.DisplayType;
            return d.LampPowerW > 0 ? t + " " + d.LampPowerW.ToString("0.##", CultureInfo.CurrentCulture) + " W" : t;
        }

        public static readonly string[] Headers = { "Nhóm", "Tên", "Loại", "Tuyến", "Lý trình", "X (Bắc)", "Y (Đông)", "Số đèn", "Công suất (kW)", "Ghi chú" };
        public static readonly string[] SummaryHeaders = { "Nhóm", "Loại", "Đơn vị", "Số lượng" };

        public static List<object?[]> SummaryRows(DeviceScheduleResult r)
        {
            var rows = r.Summary.Concat(r.Undeclared).Select(s => new object?[] { s.Group, s.TypeName, s.Unit, s.Count }).ToList();
            rows.Insert(r.Summary.Count, new object?[] { "Tổng công suất đặt", null, "kW", Math.Round(r.TotalPowerKw, 3) });
            return rows;
        }

        public static XlsxWorkbook ToWorkbook(DeviceScheduleResult r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var wb = new XlsxWorkbook();
            var s = wb.AddSheet("THIẾT BỊ");
            s.TitleLines.Add("BẢNG THỐNG KÊ THIẾT BỊ ĐIỆN");
            s.Headers.Add("STT");
            s.Headers.AddRange(Headers);
            int n = 1;
            foreach (var d in r.Devices)
                s.AddRow(n++, DeviceCatalog.KindText(d.Kind), d.Name, d.TypeName, d.AlignmentName, d.Station.HasValue ? StationFormatter.Format(d.Station.Value) : null,
                         Math.Round(d.Northing, 3), Math.Round(d.Easting, 3), d.Lamps > 0 ? (object)d.Lamps : null, d.PowerKw > 0 ? (object)Math.Round(d.PowerKw, 3) : null, d.Note);
            s.ColumnFormats[6] = s.ColumnFormats[7] = "#,##0.000";
            s.ColumnFormats[9] = "0.000";
            PoleTable.Page(s);

            s = wb.AddSheet("TỔNG HỢP");
            s.TitleLines.Add("TỔNG HỢP THIẾT BỊ ĐIỆN");
            s.Headers.AddRange(SummaryHeaders);
            foreach (var row in SummaryRows(r)) s.AddRow(row);
            foreach (string note in r.Notes) s.AddRow("Ghi chú: " + note);
            PoleTable.Page(s);

            if (r.Cables != null) CableCalculator.AddSheets(wb, r.Cables);
            return wb;
        }
    }
}
