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

        [Fact]
        public void GridSegments_ClippedToLot_TotalLength()
        {
            // Lô 40 × 40 xoay 30°, lưới 20 m thẳng theo lô: 3 đường dọc + 3 đường ngang, mỗi đường dài 40
            var b = Rotated(40, 40, 30, 100, 200);
            var r = MultiLotCalculator.Compute(Site(30, 100, 200), new[] { new LotGeometry(new SanNenLot { Name = "A" }, b, (x, y) => 1.0) }, (x, y) => 0.0);
            var segs = MultiLotCalculator.GridSegments(r, b);
            double len = segs.Sum(s => Math.Sqrt(Math.Pow(s.B.X - s.A.X, 2) + Math.Pow(s.B.Y - s.A.Y, 2)));
            Assert.Equal(240, len, 6);
            Assert.Equal(9, MultiLotCalculator.NodesInside(r.Lots[0], b).Count);
        }

        [Fact]
        public void ClipGridLines_ConcaveLot()
        {
            // Chữ L: lưới 10 m; đường x = 10 nằm trong đoạn y 0..30, đường y = 10 nằm trong đoạn x 0..30
            var l = new List<Pt2> { new Pt2(0, 0), new Pt2(30, 0), new Pt2(30, 10), new Pt2(10, 10), new Pt2(10, 30), new Pt2(0, 30) };
            var g = new GridDefinition(0, 0, 10, 3, 3);
            var segs = MultiLotCalculator.ClipGridLines(l, g);
            Assert.Contains(segs, s => s.A.X == 10 && s.B.X == 10 && Math.Abs(s.A.Y) < 1e-9 && Math.Abs(s.B.Y - 30) < 1e-9);
            Assert.DoesNotContain(segs, s => s.A.X == 20 && s.B.Y > 10 + 1e-9);
            Assert.Contains(segs, s => s.A.Y == 20 && Math.Abs(s.A.X) < 1e-9 && Math.Abs(s.B.X - 10) < 1e-9);
        }

        [Fact]
        public void Site_JsonRoundTrip_KeepsLotsAndStatus()
        {
            var site = new SanNenSite
            {
                ExistingSurfaceName = "TN", DesignSurfaceName = "TK", CellSize = 10, GridAngleDeg = 295, BaseX = 1.5, BaseY = -2.25,
                Method = GridVolumeMethod.DaGiac, MergeBelowPercent = 0, Decimals = 3, BlockScale = 0.85,
            };
            site.Lots.Add(new SanNenLot { Name = "A2_2", BoundaryHandle = "2F1", DesignElevation = 12.5, ManualMerges = { "H3:C12>H3:C11" },
                                          LastResult = new LotSummary { ComputedUtc = "2026-12-15T00:00:00Z", Fill = 3829.04, CellCount = 101 } });
            site.Lots.Add(new SanNenLot { Name = "B", BoundaryHandle = "300", DesignSurfaceName = "TK_B" });
            var back = YFaster.Core.Json.JsonDto.Deserialize<SanNenSite>(YFaster.Core.Json.JsonDto.Serialize(site, false));
            Assert.Equal(295, back.GridAngleDeg);
            Assert.Equal(GridVolumeMethod.DaGiac, back.Method);
            Assert.Equal(0, back.MergeBelowPercent);
            Assert.Equal(0.85, back.EffectiveBlockScale());
            Assert.Equal(2, back.Lots.Count);
            Assert.Equal(12.5, back.FindLot("a2_2")!.DesignElevation);
            Assert.Equal("H3:C12>H3:C11", back.Lots[0].ManualMerges.Single());
            Assert.Equal(3829.04, back.Lots[0].LastResult!.Fill);
            Assert.Null(back.Lots[1].LastResult);
            Assert.Equal("TK_B", back.Lots[1].DesignSurfaceName);
            Assert.Equal(0.85, new SanNenSite { CellSize = 10 }.EffectiveBlockScale(), 9);
        }

        [Theory]
        [InlineData(0.7)]
        [InlineData(0.0)]
        [InlineData(-0.4)]
        public void TamGiac_ConcaveBoundary_ExactForConstantHeight(double h)
        {
            // Ranh lõm hình răng cưa cắt qua nhiều ô: diện tích đắp + đào phải bằng diện tích ranh, V = S × h
            var b = new List<Pt2>
            {
                new Pt2(0, 0), new Pt2(47, 0), new Pt2(47, 33), new Pt2(38, 12), new Pt2(29, 31), new Pt2(21, 8),
                new Pt2(13, 29), new Pt2(6, 9), new Pt2(0, 26),
            };
            double area = Polygon2D.Area(b);
            foreach (var m in new double?[] { null, 100.0 / 3 })
            {
                var r = GridVolumeCalculator.Compute(b, 10, true, GridVolumeMethod.TamGiac, (x, y) => 5.0, (x, y) => 5.0 + h, m);
                Assert.Equal(area, r.TotalFillArea + r.TotalCutArea, 6);
                Assert.Equal(Math.Max(0, h) * area, r.TotalFill, 6);
                Assert.Equal(Math.Max(0, -h) * area, r.TotalCut, 6);
            }
        }

        [Fact]
        public void TamGiac_ConcaveBoundary_MatchesFineReference_ForSlopedSurfaces()
        {
            var b = new List<Pt2>
            {
                new Pt2(0, 0), new Pt2(47, 0), new Pt2(47, 33), new Pt2(38, 12), new Pt2(29, 31), new Pt2(21, 8),
                new Pt2(13, 29), new Pt2(6, 9), new Pt2(0, 26),
            };
            // Mặt phẳng: phép nội suy tuyến tính đúng tuyệt đối → mọi cạnh ô cho cùng kết quả
            double E(double x, double y) => 10 + (0.02 * x) - (0.01 * y);
            double D(double x, double y) => 10.1 + (0.005 * y) - (0.004 * x);
            var r10 = GridVolumeCalculator.Compute(b, 10, true, GridVolumeMethod.TamGiac, (x, y) => E(x, y), (x, y) => D(x, y));
            var r1 = GridVolumeCalculator.Compute(b, 1, true, GridVolumeMethod.TamGiac, (x, y) => E(x, y), (x, y) => D(x, y));
            Assert.Equal(r1.TotalFill, r10.TotalFill, 6);
            Assert.Equal(r1.TotalCut, r10.TotalCut, 6);
            Assert.Equal(r1.TotalFillArea, r10.TotalFillArea, 6);
        }
    }
}
