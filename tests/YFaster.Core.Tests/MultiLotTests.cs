using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YFaster.Core.Export;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;

namespace YFaster.Core.Tests
{
    public class MultiLotTests
    {
        private static List<Pt2> Rotated(double w, double h, double angleDeg, double bx, double by)
        {
            var f = new GridFrame(bx, by, angleDeg);
            return new List<Pt2> { f.ToWorld(0, 0), f.ToWorld(w, 0), f.ToWorld(w, h), f.ToWorld(0, h) };
        }

        private static SanNenSite Site(double angle, double bx, double by, double cell = 20, double? merge = null)
            => new SanNenSite { CellSize = cell, GridAngleDeg = angle, BaseX = bx, BaseY = by, MergeBelowPercent = merge };

        [Fact]
        public void Frame_RoundTrip()
        {
            var f = new GridFrame(1000, 2000, 37.5);
            var p = new Pt2(1234.5, 2100.25);
            var back = f.ToWorld(f.ToLocal(p));
            Assert.Equal(p.X, back.X, 9);
            Assert.Equal(p.Y, back.Y, 9);
            Assert.Equal(322.5, new GridFrame(0, 0, -37.5).AngleDeg, 9);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(30)]
        [InlineData(65)]
        public void MinAreaAngle_FindsRectangleOrientation(double angle)
        {
            var pts = Rotated(120, 50, angle, 500, 800);
            Assert.Equal(angle % 90, GridFrame.MinAreaRectangleAngle(pts), 6);
        }

        [Fact]
        public void RotatedLot_AlignedGrid_AllCellsFull()
        {
            var b = Rotated(60, 40, 30, 1000, 2000);
            var site = Site(30, 1000, 2000);
            var lot = new LotGeometry(new SanNenLot { Name = "A1" }, b, (x, y) => 11.0);
            var r = MultiLotCalculator.Compute(site, new[] { lot }, (x, y) => 10.0);
            var l = Assert.Single(r.Lots);
            Assert.Equal(6, l.Cells.Count);
            Assert.All(l.Cells, c => Assert.Equal(CellStatus.Day, c.Status));
            Assert.Equal(2400, l.TotalFill, 6);
            Assert.Equal(2400, l.TotalFillArea, 6);
            Assert.Equal(0, l.TotalCut, 9);
            // Nút gốc của lưới trùng điểm gốc trong bản vẽ
            Assert.Contains(l.Nodes, n => Math.Abs(n.X - 1000) < 1e-6 && Math.Abs(n.Y - 2000) < 1e-6);
            // Điểm nhãn ô đã về tọa độ bản vẽ và nằm trong ranh
            Assert.All(l.Cells, c => Assert.True(Polygon2D.Contains(b, c.LabelX, c.LabelY)));
            Assert.Equal(30, l.GridAngleDeg, 9);
        }

        [Fact]
        public void Rotation_DoesNotChangeVolume_ForPlaneSurfaces()
        {
            // Lô và mặt thiết kế xoay cùng nhau quanh gốc: khối lượng phải bằng trường hợp không xoay
            double Ex(double u, double v) => 10 + (0.01 * u) - (0.02 * v);
            double Ds(double u, double v) => 10.3 + (0.005 * u);
            var straight = MultiLotCalculator.Compute(Site(0, 0, 0, 10),
                new[] { new LotGeometry(new SanNenLot { Name = "L" }, Rotated(73, 41, 0, 0, 0), (x, y) => Ds(x, y)) },
                (x, y) => Ex(x, y));

            const double ang = 23;
            var f = new GridFrame(500, 700, ang);
            ElevationSampler E = (x, y) => { var p = f.ToLocal(x, y); return Ex(p.X, p.Y); };
            ElevationSampler D = (x, y) => { var p = f.ToLocal(x, y); return Ds(p.X, p.Y); };
            var rotated = MultiLotCalculator.Compute(Site(ang, 500, 700, 10),
                new[] { new LotGeometry(new SanNenLot { Name = "L" }, Rotated(73, 41, ang, 500, 700), D) }, E);

            Assert.Equal(straight.TotalFill, rotated.TotalFill, 4);
            Assert.Equal(straight.TotalCut, rotated.TotalCut, 4);
            Assert.Equal(straight.Lots[0].Cells.Count, rotated.Lots[0].Cells.Count);
            Assert.Equal(
                straight.Lots[0].Cells.Select(c => c.Name).OrderBy(s => s),
                rotated.Lots[0].Cells.Select(c => c.Name).OrderBy(s => s));
        }

        [Fact]
        public void TwoLots_SharedGrid_ConsistentNamesAndTables()
        {
            // Hai lô cạnh nhau trên lưới thẳng 20 m; lô B dùng mặt riêng (đào 1 m)
            var a = Rotated(40, 40, 0, 0, 0);
            var b = Rotated(40, 40, 0, 60, 0);
            var site = Site(0, 0, 0);
            var r = MultiLotCalculator.Compute(site, new[]
            {
                new LotGeometry(new SanNenLot { Name = "A" }, a, (x, y) => 12.0, "TK chung"),
                new LotGeometry(new SanNenLot { Name = "B", DesignSurfaceName = "TK_B" }, b, (x, y) => 9.0, "TK_B"),
            }, (x, y) => 10.0);

            Assert.Equal(5, r.Columns);
            Assert.Equal(2, r.Rows);
            Assert.Equal(new[] { "H1:C1", "H1:C2", "H2:C1", "H2:C2" }, r.Lots[0].Cells.Select(c => c.Name).OrderBy(s => s));
            Assert.Equal(new[] { "H1:C4", "H1:C5", "H2:C4", "H2:C5" }, r.Lots[1].Cells.Select(c => c.Name).OrderBy(s => s));
            Assert.Equal(3200, r.TotalFill, 6);
            Assert.Equal(1600, r.TotalCut, 6);
            Assert.Equal(1600, r.Balance, 6);
            Assert.All(r.Lots[1].Cells, c => Assert.Equal(-400, c.Net, 6));
            Assert.Equal("TK_B", r.Lots[1].DesignSurfaceName);

            var sum = MultiLotCalculator.LotSummaryTable(r);
            Assert.Equal("BẢNG TỔNG HỢP KHỐI LƯỢNG", sum.Title);
            Assert.Equal(3, sum.Rows.Count);
            Assert.Equal(new[] { "1", "A", "1600.00", "3200.00", "0.00", "0.00" }, sum.Rows[0]);
            Assert.Equal(new[] { "TỔNG", "", "1600.00", "3200.00", "1600.00", "1600.00" }, sum.Rows[2]);
            Assert.Equal(2, sum.TotalRowIndex);

            var col = MultiLotCalculator.ColumnTable(r, 1);
            Assert.Equal(new[] { "", "Cột 1", "Cột 2", "Cột 4", "Cột 5", "TỔNG" }, col.Headers);
            Assert.Equal(new[] { "KHỐI LƯỢNG ĐẮP (M3)", "1600.0", "1600.0", "0.0", "0.0", "3200.0" }, col.Rows[1]);
            Assert.Equal(new[] { "KHỐI LƯỢNG ĐÀO (M3)", "0.0", "0.0", "800.0", "800.0", "1600.0" }, col.Rows[3]);
        }

        [Fact]
        public void Workbook_HasSummarySheetsAndOneSheetPerLot()
        {
            var r = MultiLotCalculator.Compute(Site(0, 0, 0), new[]
            {
                new LotGeometry(new SanNenLot { Name = "A" }, Rotated(40, 40, 0, 0, 0), (x, y) => 11.0),
                new LotGeometry(new SanNenLot { Name = "B" }, Rotated(40, 40, 0, 60, 0), (x, y) => 9.5),
            }, (x, y) => 10.0);
            var wb = MultiLotCalculator.ToWorkbook(r);
            Assert.Equal(new[] { "TONG HOP", "THEO COT", "A", "B" }, wb.Sheets.Select(s => s.Name));
            var tong = wb.Sheets[0];
            Assert.Equal("BẢNG TỔNG HỢP KHỐI LƯỢNG", tong.GetValue(0, 0));
            Assert.Equal("=SUM(D3:D4)", tong.GetFormula(4, 3));
            Assert.Equal("=SUM(B3:E3)", wb.Sheets[1].GetFormula(2, 5));
            using (var ms = new MemoryStream())
            {
                wb.Save(ms);
                Assert.True(ms.Length > 1000);
            }
        }

        [Fact]
        public void LotErrors_AreReportedNotThrown()
        {
            var bad = new List<Pt2> { new Pt2(0, 0), new Pt2(10, 0), new Pt2(20, 0) };
            var r = MultiLotCalculator.Compute(Site(0, 0, 0), new[]
            {
                new LotGeometry(new SanNenLot { Name = "OK" }, Rotated(40, 40, 0, 0, 0), (x, y) => 11.0),
                new LotGeometry(new SanNenLot { Name = "XAU" }, bad, (x, y) => 11.0),
            }, (x, y) => 10.0);
            Assert.Single(r.Lots);
            Assert.Contains(r.Notes, n => n.StartsWith("Lô XAU", StringComparison.Ordinal));
            Assert.Throws<ArgumentException>(() => MultiLotCalculator.Compute(Site(0, 0, 0), new[]
            {
                new LotGeometry(new SanNenLot { Name = "A" }, Rotated(40, 40, 0, 0, 0), (x, y) => 11.0),
                new LotGeometry(new SanNenLot { Name = "a" }, Rotated(40, 40, 0, 60, 0), (x, y) => 11.0),
            }, (x, y) => 10.0));
        }

        [Fact]
        public void LabelPoint_InsideLShape()
        {
            var l = new List<Pt2> { new Pt2(0, 0), new Pt2(30, 0), new Pt2(30, 2), new Pt2(2, 2), new Pt2(2, 30), new Pt2(0, 30) };
            var p = Polygon2D.LabelPoint(l);
            Assert.True(Polygon2D.Contains(l, p.X, p.Y));
        }

        [Fact]
        public void FitFrame_PutsBaseAtRotatedBoundingCorner()
        {
            var b = Rotated(50, 30, 40, 100, 100);
            var f = GridFrame.Fit(b, 40);
            Assert.Equal(100, f.BaseX, 6);
            Assert.Equal(100, f.BaseY, 6);
        }
    }
}
