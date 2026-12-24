using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YFaster.Core.Export;

namespace YFaster.Core.CapDien
{
    /// <summary>Bảng tọa độ cột: dòng hiển thị và workbook Excel.</summary>
    public static class PoleTable
    {
        public const string DistanceNote = "Khoảng cách tới cột trước đo dọc hàng cột, không đo trên tim tuyến.";

        public static readonly string[] Headers =
            { "Tuyến", "Hàng", "Tên cột", "Lý trình", "Cách tim (m)", "X (Bắc)", "Y (Đông)", "Tới cột trước (m)", "Trạng thái", "Ghi chú" };

        public static readonly string[] IntervalHeaders =
            { "Tuyến", "Từ lý trình", "Đến lý trình", "Số cột", "Dài hàng cột (m)", "Bước thực (m)", "Đoạn lẻ (m)" };

        public static string StatusText(PoleStatus s)
        {
            switch (s)
            {
                case PoleStatus.Moi: return "Mới";
                case PoleStatus.CapNhat: return "Đã cập nhật";
                case PoleStatus.DaDoiTay: return "Đã dời tay";
                case PoleStatus.NgoaiTuyen: return "Ngoài tuyến";
                default: return "Giữ nguyên";
            }
        }

        public static List<IReadOnlyList<string>> Rows(PoleLayoutResult r, CultureInfo cu)
            => r.Poles.Select(p => (IReadOnlyList<string>)new[]
            {
                p.AlignmentName, PolePlanner.SideText(p.Side), p.Name, StationFormatter.Format(p.Station), Math.Abs(p.Offset).ToString("N2", cu),
                p.Northing.ToString("N3", cu), p.Easting.ToString("N3", cu), p.Distance.HasValue ? p.Distance.Value.ToString("N2", cu) : string.Empty,
                StatusText(p.Status), p.Note,
            }).ToList();

        public static List<IReadOnlyList<string>> IntervalRows(PoleLayoutResult r, CultureInfo cu)
            => r.Intervals.Select(i => (IReadOnlyList<string>)new[]
            {
                i.AlignmentName, StationFormatter.Format(i.StartStation), StationFormatter.Format(i.EndStation), i.Count.ToString(cu),
                i.RowLength.ToString("N2", cu), i.ActualSpacing > 0 ? i.ActualSpacing.ToString("N2", cu) : string.Empty, i.Leftover.ToString("N2", cu),
            }).ToList();

        public static XlsxWorkbook ToWorkbook(PoleLayoutResult r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var wb = new XlsxWorkbook();
            var s = wb.AddSheet("TỌA ĐỘ CỘT");
            s.TitleLines.Add("BẢNG TỌA ĐỘ CỘT");
            s.TitleLines.Add(DistanceNote);
            s.Headers.Add("STT");
            s.Headers.AddRange(Headers);
            int n = 1;
            foreach (var p in r.Poles)
                s.AddRow(n++, p.AlignmentName, PolePlanner.SideText(p.Side), p.Name, StationFormatter.Format(p.Station), Math.Round(Math.Abs(p.Offset), 2),
                         Math.Round(p.Northing, 3), Math.Round(p.Easting, 3), p.Distance.HasValue ? (object)Math.Round(p.Distance.Value, 2) : null,
                         StatusText(p.Status), p.Note);
            foreach (string note in r.Notes) s.AddRow("Ghi chú: " + note);
            s.ColumnFormats[5] = s.ColumnFormats[8] = "#,##0.00";
            s.ColumnFormats[6] = s.ColumnFormats[7] = "#,##0.000";
            Page(s);

            if (r.Intervals.Count > 0)
            {
                s = wb.AddSheet("ĐOẠN RẢI");
                s.TitleLines.Add("CÁC ĐOẠN RẢI CỘT");
                s.Headers.AddRange(IntervalHeaders);
                foreach (var i in r.Intervals)
                    s.AddRow(i.AlignmentName, StationFormatter.Format(i.StartStation), StationFormatter.Format(i.EndStation), i.Count, Math.Round(i.RowLength, 2),
                             i.ActualSpacing > 0 ? (object)Math.Round(i.ActualSpacing, 2) : null, Math.Round(i.Leftover, 2));
                for (int k = 4; k <= 6; k++) s.ColumnFormats[k] = "#,##0.00";
                Page(s);
            }
            return wb;
        }

        internal static void Page(XlsxSheet s)
        {
            s.FreezeRows = 1;
            s.Landscape = true;
            s.FitToWidth = true;
        }
    }
}
