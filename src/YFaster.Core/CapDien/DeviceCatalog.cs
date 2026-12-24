using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using YFaster.Core.Export;

namespace YFaster.Core.CapDien
{
    /// <summary>Nhóm thiết bị điện của một tên block.</summary>
    public enum CdKind
    {
        /// <summary>Block chưa có trong bảng khai báo.</summary>
        ChuaKhaiBao = 0,
        Cot = 1,
        Den = 2,
        Tu = 3,
        /// <summary>Block không phải thiết bị điện (khung tên, ký hiệu...): không thống kê, không báo thiếu.</summary>
        BoQua = 4,
    }

    [Description("Khai báo một block là thiết bị điện: loại vật tư, đèn, móng, tiếp địa đi kèm.")]
    public sealed class CdDevice
    {
        [Description("Tên block (block động: tên gốc).")] public string BlockName { get; set; } = string.Empty;
        [Description("Cot, Den, Tu, hoặc BoQua (không thống kê block này).")] public CdKind Kind { get; set; }
        [Description("Loại vật tư ghi trong bảng, ví dụ \"Cột thép côn 8 m\". Rỗng = dùng tên block.")] public string TypeName { get; set; } = string.Empty;
        [Description("Số đèn trên mỗi block. Cột có đèn vẽ bằng block riêng thì để 0. Block đèn để 0 được hiểu là 1.")] public int LampCount { get; set; }
        [Description("Loại đèn, ví dụ \"LED\".")] public string LampType { get; set; } = string.Empty;
        [Description("Công suất một đèn (W).")] public double LampPowerW { get; set; }
        [Description("Loại móng, mỗi cột hoặc tủ một móng. Rỗng = không khai móng.")] public string Foundation { get; set; } = string.Empty;
        [Description("Loại tiếp địa, mỗi cột hoặc tủ một bộ. Rỗng = không khai tiếp địa.")] public string Grounding { get; set; } = string.Empty;

        public string DisplayType => string.IsNullOrWhiteSpace(TypeName) ? BlockName : TypeName.Trim();

        /// <summary>Số đèn thực tính: block đèn ít nhất 1; tủ không có đèn.</summary>
        public int EffectiveLamps => Kind == CdKind.Den ? Math.Max(1, LampCount) : Kind == CdKind.Cot ? Math.Max(0, LampCount) : 0;
    }

    /// <summary>Bảng khai báo thiết bị dùng chung cho ba lệnh Cấp điện: tra cứu, nhập và xuất Excel.</summary>
    public static class DeviceCatalog
    {
        public const string SheetName = "KHAI BÁO THIẾT BỊ";

        public static readonly string[] Headers =
            { "Tên block", "Nhóm", "Loại", "Số đèn", "Loại đèn", "Công suất 1 đèn (W)", "Móng", "Tiếp địa" };

        /// <summary>Các nhóm chọn được trong bảng khai báo.</summary>
        public static readonly CdKind[] Kinds = { CdKind.ChuaKhaiBao, CdKind.Cot, CdKind.Den, CdKind.Tu, CdKind.BoQua };

        public static string KindText(CdKind k)
        {
            switch (k)
            {
                case CdKind.Cot: return "Cột";
                case CdKind.Den: return "Đèn";
                case CdKind.Tu: return "Tủ";
                case CdKind.BoQua: return "Bỏ qua";
                default: return "Chưa khai báo";
            }
        }

        /// <summary>Đọc nhóm từ chữ có dấu, không dấu hoặc tên enum.</summary>
        public static bool TryKind(string? text, out CdKind kind)
        {
            string t = (text ?? string.Empty).Trim();
            foreach (var k in Kinds)
                if (string.Equals(t, KindText(k), StringComparison.OrdinalIgnoreCase) || string.Equals(t.Replace(" ", string.Empty), k.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    kind = k;
                    return true;
                }
            kind = CdKind.ChuaKhaiBao;
            return false;
        }

        /// <summary>Bảng tra theo tên block; mục sau ghi đè mục trước. Mục chưa chọn nhóm bị bỏ.</summary>
        public static Dictionary<string, CdDevice> Index(params IEnumerable<CdDevice>?[] sources)
        {
            var map = new Dictionary<string, CdDevice>(StringComparer.OrdinalIgnoreCase);
            foreach (var src in sources)
                foreach (var d in src ?? Enumerable.Empty<CdDevice>())
                    if (d != null && !string.IsNullOrWhiteSpace(d.BlockName) && d.Kind != CdKind.ChuaKhaiBao) map[d.BlockName.Trim()] = d;
            return map;
        }

        public static XlsxWorkbook ToWorkbook(IEnumerable<CdDevice> devices)
        {
            var wb = new XlsxWorkbook();
            var s = wb.AddSheet(SheetName);
            s.Headers.AddRange(Headers);
            foreach (var d in devices ?? Enumerable.Empty<CdDevice>())
                s.AddRow(d.BlockName, KindText(d.Kind), d.TypeName, d.LampCount, d.LampType, d.LampPowerW, d.Foundation, d.Grounding);
            s.FreezeRows = 1;
            s.Landscape = true;
            s.FitToWidth = true;
            return wb;
        }

        /// <summary>
        /// Đọc bảng khai báo từ các dòng Excel. Cột tìm theo tiêu đề, đổi thứ tự được; thiếu cột "Tên block" hoặc "Nhóm" thì báo lỗi.
        /// Dòng sai bị bỏ và ghi vào <paramref name="errors"/>.
        /// </summary>
        public static List<CdDevice> Parse(IReadOnlyList<IReadOnlyList<string>> rows, List<string> errors)
        {
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            if (errors == null) throw new ArgumentNullException(nameof(errors));
            int head = -1;
            var col = new int[Headers.Length];
            for (int r = 0; r < rows.Count && head < 0; r++)
            {
                for (int c = 0; c < Headers.Length; c++) col[c] = IndexOf(rows[r], Headers[c]);
                if (col[0] >= 0 && col[1] >= 0) head = r;
            }
            if (head < 0) throw new ArgumentException("Không thấy dòng tiêu đề có cột \"" + Headers[0] + "\" và \"" + Headers[1] + "\".");

            var list = new List<CdDevice>();
            for (int r = head + 1; r < rows.Count; r++)
            {
                string Cell(int c) => col[c] >= 0 && col[c] < rows[r].Count ? (rows[r][col[c]] ?? string.Empty).Trim() : string.Empty;
                string name = Cell(0);
                if (name.Length == 0) continue;
                string at = "Dòng " + (r + 1) + " (" + name + "): ";
                if (!TryKind(Cell(1), out var kind)) { errors.Add(at + "nhóm \"" + Cell(1) + "\" không hợp lệ, dùng Cột, Đèn, Tủ hoặc Bỏ qua."); continue; }
                if (!TryNumber(Cell(3), out double lamps) || lamps < 0 || lamps > 1000 || Math.Abs(lamps - Math.Round(lamps)) > 1e-9) { errors.Add(at + "số đèn \"" + Cell(3) + "\" không hợp lệ."); continue; }
                if (!TryNumber(Cell(5), out double power) || power < 0) { errors.Add(at + "công suất \"" + Cell(5) + "\" không hợp lệ."); continue; }
                if (list.RemoveAll(x => string.Equals(x.BlockName, name, StringComparison.OrdinalIgnoreCase)) > 0) errors.Add(at + "khai báo hai lần, dùng dòng sau.");
                list.Add(new CdDevice
                {
                    BlockName = name, Kind = kind, TypeName = Cell(2), LampCount = (int)Math.Round(lamps), LampType = Cell(4), LampPowerW = power,
                    Foundation = Cell(6), Grounding = Cell(7),
                });
            }
            return list;
        }

        /// <summary>Số nhập tay: nhận dấu phẩy hoặc dấu chấm thập phân; rỗng = 0.</summary>
        public static bool TryNumber(string? text, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return true;
            return double.TryParse(text!.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                   && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static int IndexOf(IReadOnlyList<string> row, string header)
        {
            for (int i = 0; i < row.Count; i++)
                if (string.Equals((row[i] ?? string.Empty).Trim(), header, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }
}
