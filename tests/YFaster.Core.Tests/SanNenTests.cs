using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using Xunit;
using YFaster.Core.Export;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;

namespace YFaster.Core.Tests
{
    public class GridVolumeTests
    {
        private static readonly Pt2[] Saw =
        {
            new Pt2(0, 0), new Pt2(47, 0), new Pt2(47, 33), new Pt2(38, 12), new Pt2(29, 31), new Pt2(21, 8),
            new Pt2(13, 29), new Pt2(6, 9), new Pt2(0, 26),
        };

        [Theory]
        [InlineData(0.7)]
        [InlineData(0.0)]
        [InlineData(-0.4)]
        public void TamGiac_ConcaveBoundary_ExactForConstantHeight(double h)
        {
            // Ranh lõm răng cưa cắt qua nhiều ô: tổng diện tích đắp + đào = diện tích ranh, V = S × h
            double area = Polygon2D.Area(Saw);
            foreach (var m in new double?[] { null, 100.0 / 3 })
            {
                var r = GridVolumeCalculator.Compute(Saw, 10, true, GridVolumeMethod.TamGiac, (x, y) => 5.0, (x, y) => 5.0 + h, m);
                Assert.Equal(area, r.TotalFillArea + r.TotalCutArea, 6);
                Assert.Equal(Math.Max(0, h) * area, r.TotalFill, 6);
                Assert.Equal(Math.Max(0, -h) * area, r.TotalCut, 6);
                Assert.All(r.Cells, c => Assert.True(c.FillArea + c.CutArea <= c.Area + 1e-6));
            }
        }

        [Fact]
        public void TamGiac_ConcaveBoundary_PlaneSurfaces_IndependentOfCellSize()
        {
            double E(double x, double y) => 10 + (0.02 * x) - (0.01 * y);
            double D(double x, double y) => 10.1 + (0.005 * y) - (0.004 * x);
            var r10 = GridVolumeCalculator.Compute(Saw, 10, true, GridVolumeMethod.TamGiac, (x, y) => E(x, y), (x, y) => D(x, y));
            var r1 = GridVolumeCalculator.Compute(Saw, 1, true, GridVolumeMethod.TamGiac, (x, y) => E(x, y), (x, y) => D(x, y));
            Assert.Equal(r1.TotalFill, r10.TotalFill, 6);
            Assert.Equal(r1.TotalCut, r10.TotalCut, 6);
            Assert.Equal(r1.TotalFillArea, r10.TotalFillArea, 6);
        }

        /// <summary>Mặt chỉ phủ trong ranh (như mặt TK dựng theo ranh lô): ngoài ranh trả null, trên biên cũng null.</summary>
        private static ElevationSampler OnlyInside(IReadOnlyList<Pt2> poly, Func<double, double, double> f)
            => (x, y) => Polygon2D.Contains(poly, x, y) ? f(x, y) : (double?)null;

        [Theory]
        [InlineData(GridVolumeMethod.TamGiac)]
        [InlineData(GridVolumeMethod.OVuong)]
        [InlineData(GridVolumeMethod.DaGiac)]
        public void DesignSurfaceOnlyInsideBoundary_BoundaryCellsStillComputed(GridVolumeMethod method)
        {
            // Mặt TK chỉ phủ tới ranh lô: góc lưới ngoài ranh không có cao độ, đỉnh trên ranh nằm đúng biên mặt.
            double area = Polygon2D.Area(Saw);
            var r = GridVolumeCalculator.Compute(Saw, 10, true, method, (x, y) => 5.0, OnlyInside(Saw, (x, y) => 5.4), 100.0 / 3);
            Assert.DoesNotContain(r.Cells, c => c.Status == CellStatus.ThieuCaoDo);
            Assert.Equal(area, r.TotalFillArea + r.TotalCutArea, 3);
            Assert.Equal(0.4 * area, r.TotalFill, 2);
            Assert.Equal(0, r.TotalCut, 6);
        }

        [Fact]
        public void TamGiac_DesignOnlyInside_PlaneSurfaces_MatchFullCoverage()
        {
            // h tuyến tính: tính theo đỉnh trong ranh phải cho cùng kết quả với khi mặt phủ rộng (nội suy từ góc)
            double E(double x, double y) => 10 + (0.02 * x) - (0.01 * y);
            double D(double x, double y) => 10.1 + (0.005 * y) - (0.004 * x);
            var full = GridVolumeCalculator.Compute(Saw, 10, true, GridVolumeMethod.TamGiac, (x, y) => E(x, y), (x, y) => D(x, y));
            var inside = GridVolumeCalculator.Compute(Saw, 10, true, GridVolumeMethod.TamGiac, (x, y) => E(x, y), OnlyInside(Saw, D));
            Assert.DoesNotContain(inside.Cells, c => c.Status == CellStatus.ThieuCaoDo);
            Assert.Equal(full.TotalFill, inside.TotalFill, 2);
            Assert.Equal(full.TotalCut, inside.TotalCut, 2);
            Assert.Equal(full.TotalFillArea, inside.TotalFillArea, 2);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void LabelOffset_PointsOutside_ConvexAndConcave(bool ccw)
        {
            // Chữ L: góc lõm tại (10,10)
            var l = new List<Pt2> { new Pt2(0, 0), new Pt2(20, 0), new Pt2(20, 10), new Pt2(10, 10), new Pt2(10, 20), new Pt2(0, 20) };
            if (!ccw) l.Reverse();
            foreach (var p in new[] { new Pt2(5, 0), new Pt2(20, 5), new Pt2(15, 10), new Pt2(10, 15), new Pt2(0, 0), new Pt2(10, 10), new Pt2(20, 10) })
            {
                var q = MultiLotCalculator.LabelOffset(p, l, 2);
                Assert.False(YFaster.Core.Geometry.Polygon2D.Contains(l, q.X, q.Y), "nhãn của (" + p.X + "," + p.Y + ") nằm trong lô");
                Assert.Equal(2, Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y)), 6);
            }
            var e = MultiLotCalculator.LabelOffset(new Pt2(5, 0), l, 2);
            Assert.Equal(5, e.X, 6);
            Assert.Equal(-2, e.Y, 6);
        }

        [Fact]
        public void BoundaryPoints_AreCellVerticesNotOnGridNodes()
        {
            var site = new SanNenSite { CellSize = 10, MergeBelowPercent = 0 };
            var lot = new SanNenLot { Name = "L1" };
            var b = new[] { new Pt2(0, 0), new Pt2(25, 0), new Pt2(25, 15), new Pt2(0, 15) };
            var r = MultiLotCalculator.Compute(site, new[] { new LotGeometry(lot, b, (x, y) => 1.0) }, (x, y) => 0.0);
            var pts = MultiLotCalculator.BoundaryPoints(r.Lots[0]);
            // Lưới gốc (0,0): giao ranh x = 25 với y = 0, 10, 15 và ranh y = 15 với x = 0, 10, 20 (đỉnh (25,15) một lần)
            Assert.Equal(6, pts.Count);
            Assert.All(pts, p => Assert.Equal(1.0, p.DesignZ!.Value - p.ExistingZ!.Value, 9));
        }

        [Fact]
        public void EarClip_ConcaveRing_AreaPreserved()
        {
            var l = new[] { new Pt2(0, 0), new Pt2(10, 0), new Pt2(10, 4), new Pt2(4, 4), new Pt2(4, 10), new Pt2(0, 10) };
            var tris = GridVolumeCalculator.EarClip(l);
            Assert.Equal(4, tris.Count);
            Assert.Equal(Polygon2D.Area(l), tris.Sum(t => Polygon2D.Area(new[] { t.Item1, t.Item2, t.Item3 })), 9);
        }

        private static Pt2[] Rect(double x0, double y0, double x1, double y1)
            => new[] { new Pt2(x0, y0), new Pt2(x1, y0), new Pt2(x1, y1), new Pt2(x0, y1) };

        [Fact]
        public void UniformFill_BothMethods()
        {
            foreach (var m in new[] { GridVolumeMethod.OVuong, GridVolumeMethod.TamGiac })
            {
                var r = GridVolumeCalculator.Compute(Rect(0, 0, 40, 20), 10, true, m, (x, y) => 5.0, (x, y) => 6.5);
                Assert.Equal(8, r.Cells.Count);
                Assert.Equal(800 * 1.5, r.TotalFill, 6);
                Assert.Equal(0, r.TotalCut, 9);
                Assert.Equal(15, r.Nodes.Count);
            }
        }

        [Fact]
        public void SquareFormula_TransitionCell()
        {
            // h = +1, +1, -1, -1 trên ô 10 m: Σh⁺ = 2, Σ|h| = 4 → V = 100·4/16 = 25 mỗi phần
            GridVolumeCalculator.SquareVolume(new[] { 1.0, 1.0, -1.0, -1.0 }, 10, out double cut, out double fill);
            Assert.Equal(25, cut, 9);
            Assert.Equal(25, fill, 9);
        }

        [Fact]
        public void Triangle_ExactForLinearField()
        {
            // h(x) = x − 5 trên ô [0,10]²: đào = đắp = 10·∫0..5 (5−x)dx = 125
            var r = GridVolumeCalculator.Compute(Rect(0, 0, 10, 10), 10, true, GridVolumeMethod.TamGiac, (x, y) => 0, (x, y) => x - 5);
            Assert.Equal(125, r.TotalCut, 6);
            Assert.Equal(125, r.TotalFill, 6);
        }

        [Fact]
        public void TriangleVolume_SplitsMatchNet()
        {
            GridVolumeCalculator.TriangleVolume(6, 2, -1, -1, out double cut, out double fill);
            Assert.Equal(6 * 0 / 3.0, fill - cut, 9);
            Assert.True(fill > 0 && cut > 0);
            // một đỉnh dương: V = S·h³/(3(h+1)(h+1)) = 6·8/(3·9)
            Assert.Equal(6.0 * 8 / 27, fill, 9);
        }

        [Fact]
        public void PartialCell_TriangleExact_SquareByRatio()
        {
            // Ranh tam giác vuông nửa ô 10x10, h = 2 đều
            var tri = new[] { new Pt2(0, 0), new Pt2(10, 0), new Pt2(0, 10) };
            var t = GridVolumeCalculator.Compute(tri, 10, true, GridVolumeMethod.TamGiac, (x, y) => 0, (x, y) => 2);
            var s = GridVolumeCalculator.Compute(tri, 10, true, GridVolumeMethod.OVuong, (x, y) => 0, (x, y) => 2);
            Assert.Equal(100, t.TotalFill, 6);
            Assert.Equal(100, s.TotalFill, 6);
            Assert.Equal(CellStatus.Le, Assert.Single(t.Cells).Status);
            Assert.Equal(50, t.BoundaryArea, 9);
        }

        [Fact]
        public void ConcaveBoundary_AreaPreserved()
        {
            var L = new[] { new Pt2(0, 0), new Pt2(30, 0), new Pt2(30, 10), new Pt2(10, 10), new Pt2(10, 30), new Pt2(0, 30) };
            var r = GridVolumeCalculator.Compute(L, 7, false, GridVolumeMethod.TamGiac, (x, y) => 0, (x, y) => 1);
            Assert.Equal(500, r.BoundaryArea, 6);
            Assert.Equal(500, r.ComputedArea, 6);
            Assert.Equal(500, r.TotalFill, 6);
        }

        [Fact]
        public void MissingElevation_CellNotComputed()
        {
            var r = GridVolumeCalculator.Compute(Rect(0, 0, 20, 10), 10, true, GridVolumeMethod.OVuong,
                (x, y) => x > 15 ? (double?)null : 0, (x, y) => 1);
            Assert.Contains(r.Cells, c => c.Status == CellStatus.ThieuCaoDo);
            Assert.Equal(100, r.TotalFill, 6);
            Assert.NotEmpty(r.Notes);
        }

        [Fact]
        public void SnapOrigin()
        {
            var g = GridDefinition.Cover(Rect(13, 27, 41, 49), 10, true);
            Assert.Equal(10, g.OriginX);
            Assert.Equal(20, g.OriginY);
            Assert.Equal(4, g.Columns);
            Assert.Equal(3, g.Rows);
            Assert.Equal("H1:C2", g.Name(1, 2));
            Assert.Equal("H3:C1", g.Name(0, 0));
        }

        [Fact]
        public void Slope_OfPlane()
        {
            // z = 0.02 x → 2 %, dốc xuống về phía Tây (phương vị 270)
            double? s = GridVolumeCalculator.SlopePercent(new double?[] { 0, 0.2, 0.2, 0 }, 10, out double az);
            Assert.Equal(2, s!.Value, 9);
            Assert.Equal(270, az, 6);
        }

        [Fact]
        public void SlopeChecker_FlagsFlatCells()
        {
            var plane = new DesignPlane { Z0 = 10, SlopeXPercent = 0.1 };
            var r = SlopeChecker.Check(Rect(0, 0, 20, 20), 10, true, (x, y) => plane.ElevationAt(x, y), 0.3, null);
            Assert.Equal(4, r.CellCount);
            Assert.Equal(4, r.Issues.Count);
            Assert.All(r.Issues, i => Assert.Equal(SlopeIssueKind.NhoHonToiThieu, i.Kind));
            var none = SlopeChecker.Check(Rect(0, 0, 20, 20), 10, true, (x, y) => plane.ElevationAt(x, y), null, null);
            Assert.Empty(none.Issues);
            Assert.NotEmpty(none.Notes);
        }

        [Fact]
        public void GridTooDense_Throws()
            => Assert.Throws<ArgumentException>(() => GridDefinition.Cover(Rect(0, 0, 10000, 10000), 1, true));

        [Fact]
        public void Workbook_IsValidXlsx_TemplateLayout()
        {
            var r = GridVolumeCalculator.Compute(Rect(0, 0, 20, 10), 10, true, GridVolumeMethod.DaGiac, (x, y) => 0, (x, y) => x / 10 - 1, null, "A2_2");
            var wb = GridVolumeCalculator.ToWorkbook(r);
            Assert.Equal("A2_2", wb.Sheets[0].Name);
            var sh = wb.Sheets[0];
            Assert.Equal("BẢNG THỐNG KÊ CHI TIẾT: A2_2", sh.GetValue(0, 0));
            Assert.Equal("Tên ô", sh.GetValue(3, 0));
            Assert.Equal("CDTN", sh.GetValue(3, 2));
            Assert.Equal("Đỉnh 5", sh.GetValue(2, 10));
            Assert.Equal("S Đắp \n (M2)", sh.GetValue(1, 12));
            Assert.Equal("Ô Đắp", sh.GetValue(2, 19));
            Assert.Contains("A1:T1", sh.MergedRanges);
            Assert.Contains("C2:L2", sh.MergedRanges);
            Assert.Equal("H1:C1", sh.GetValue(4, 0));
            Assert.Equal("Ô ĐƠN", sh.GetValue(4, 1));
            Assert.Equal("TỔNG", sh.GetValue(7, 0));
            Assert.Equal("=SUM(O5:O6)", sh.GetFormula(9, 1));
            Assert.Equal("=SUM(R5:R6)", sh.GetFormula(11, 1));

            using var ms = new MemoryStream();
            wb.Save(ms);
            ms.Position = 0;
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            foreach (var name in new[] { "[Content_Types].xml", "xl/workbook.xml", "xl/styles.xml", "xl/worksheets/sheet1.xml" })
            {
                var e = zip.GetEntry(name);
                Assert.NotNull(e);
                using var s = e!.Open();
                XDocument.Load(s); // XML hợp lệ
            }
            using var sh1 = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            string xml = new StreamReader(sh1).ReadToEnd();
            Assert.Contains("<mergeCell ref=\"A1:T1\"/>", xml);
            Assert.Contains("<f>SUM(M5:M6)</f>", xml);
        }

        [Fact]
        public void DaGiac_SplitsTransitionCell()
        {
            // h = x/10 − 1 trên ô 0..20 × 0..10: ô trái đào (h −1..0), ô phải đắp (0..1)
            var r = GridVolumeCalculator.Compute(Rect(0, 0, 20, 10), 10, true, GridVolumeMethod.DaGiac, (x, y) => 0, (x, y) => x / 10 - 1);
            var left = r.Cells.Single(c => c.I == 0);
            var right = r.Cells.Single(c => c.I == 1);
            Assert.Equal(100, left.CutArea, 6);
            Assert.Equal(0.5, left.CutMeanHeight!.Value, 9);   // (1+0+0+1)/4
            Assert.Equal(50, left.Cut, 6);
            Assert.Equal(4, left.CutVertexCount);
            Assert.Equal(100, right.FillArea, 6);
            Assert.Equal(50, right.Fill, 6);

            // Ô chuyển tiếp: h = x/10 − 0.5 trên một ô → đường 0 tại x = 5, hai nửa, mỗi nửa 4 đỉnh
            var t = GridVolumeCalculator.Compute(Rect(0, 0, 10, 10), 10, true, GridVolumeMethod.DaGiac, (x, y) => 0, (x, y) => x / 10 - 0.5).Cells.Single();
            Assert.Equal(50, t.FillArea, 6);
            Assert.Equal(50, t.CutArea, 6);
            Assert.Equal(4, t.FillVertexCount);
            Assert.Equal(4, t.CutVertexCount);
            Assert.Equal(0.25, t.FillMeanHeight!.Value, 9); // (0.5+0.5+0+0)/4
            Assert.Equal(12.5, t.Fill, 6);
            Assert.Equal(12.5, t.Cut, 6);
        }

        [Fact]
        public void DaGiac_ZeroHeight_IsFillWithZeroVolume()
        {
            // như bảng mẫu: CDTN = CDTK → S Đắp = diện tích ô, V = 0, ghi chú "4 Đỉnh" ở Ô Đắp
            var r = GridVolumeCalculator.Compute(Rect(0, 0, 10, 10), 10, true, GridVolumeMethod.DaGiac, (x, y) => 2, (x, y) => 2);
            var c = r.Cells.Single();
            Assert.Equal(100, c.FillArea, 6);
            Assert.Equal(0, c.Fill, 9);
            Assert.Equal(4, c.FillVertexCount);
            Assert.Equal(0, c.CutVertexCount);
        }

        [Fact]
        public void Vertices_ClockwiseFromTopLeft_AndPartialCellSamplesBoundary()
        {
            // Ranh tam giác cắt ô: đỉnh ô lẻ lấy cao độ thật tại điểm trên ranh
            var tri = new[] { new Pt2(0, 0), new Pt2(10, 0), new Pt2(0, 10) };
            var r = GridVolumeCalculator.Compute(tri, 10, true, GridVolumeMethod.DaGiac, (x, y) => x + (100 * y), (x, y) => 0);
            var c = r.Cells.Single();
            Assert.Equal(3, c.Vertices.Count);
            Assert.Equal(0, c.Vertices[0].X, 9); Assert.Equal(10, c.Vertices[0].Y, 9); // trên trái
            Assert.Equal(10, c.Vertices[1].X, 9); Assert.Equal(0, c.Vertices[1].Y, 9); // theo chiều kim đồng hồ
            Assert.Equal(1000, c.Vertices[0].ExistingZ!.Value, 9);
            Assert.Equal(50, c.Area, 6);
        }

        [Fact]
        public void Merge_SmallPartialCellIntoNeighbour()
        {
            // Ranh 0..21 × 0..10, ô 10: ô thứ 3 chỉ 1 × 10 = 10 m² (10 %) → ghép vào ô giữa khi ngưỡng 20 %
            var rect = Rect(0, 0, 21, 10);
            var noMerge = GridVolumeCalculator.Compute(rect, 10, true, GridVolumeMethod.DaGiac, (x, y) => 0, (x, y) => 1);
            Assert.Equal(3, noMerge.Cells.Count);
            var m = GridVolumeCalculator.Compute(rect, 10, true, GridVolumeMethod.DaGiac, (x, y) => 0, (x, y) => 1, 20);
            Assert.Equal(2, m.Cells.Count);
            var g = m.Cells.Single(c => c.Merged);
            Assert.Equal("H1:C2", g.Name);
            Assert.Equal(new[] { "H1:C3" }, g.MergedFrom);
            Assert.Equal(110, g.Area, 6);
            Assert.Equal(4, g.Vertices.Count);
            Assert.Equal(210, m.TotalFill, 6);
            Assert.Equal(noMerge.TotalFill, m.TotalFill, 6);
            foreach (var method in new[] { GridVolumeMethod.OVuong, GridVolumeMethod.TamGiac })
                Assert.Equal(210, GridVolumeCalculator.Compute(rect, 10, true, method, (x, y) => 0, (x, y) => 1, 20).TotalFill, 6);
            var wb = GridVolumeCalculator.ToWorkbook(m);
            Assert.Equal("Ô GHÉP", wb.Sheets[0].GetValue(5, 1));
        }

        [Fact]
        public void ManualMerge_AndInvalidEntriesNoted()
        {
            var rect = Rect(0, 0, 30, 10); // 3 ô đầy H1:C1..H1:C3
            var r = GridVolumeCalculator.Compute(rect, 10, true, GridVolumeMethod.TamGiac, (x, y) => 0, (x, y) => 1, null, null,
                new[] { "H1:C3>H1:C2", "H1:C1>H1:C3", "sai" });
            Assert.Equal(2, r.Cells.Count);
            var g = r.Cells.Single(c => c.Merged);
            Assert.Equal("H1:C2", g.Name);
            Assert.Equal(200, g.Area, 6);
            Assert.Equal(300, r.TotalFill, 6);
            Assert.Equal(2, r.Notes.Count(n => n.StartsWith("Bỏ qua ghép")));
        }

        [Fact]
        public void DefaultInput_AutoMergesBelowOneThird()
        {
            var i = new GridVolumeInput();
            Assert.Equal(GridVolumeMethod.TamGiac, i.Method);
            Assert.Equal(100.0 / 3, i.MergeBelowPercent!.Value, 9);
            // ô lẻ 3 m × 10 = 30 % < 1/3 → ghép; 4 m = 40 % → không
            Assert.Single(GridVolumeCalculator.Compute(Rect(0, 0, 13, 10), 10, true, i.Method, (x, y) => 0, (x, y) => 1, i.MergeBelowPercent).Cells);
            Assert.Equal(2, GridVolumeCalculator.Compute(Rect(0, 0, 14, 10), 10, true, i.Method, (x, y) => 0, (x, y) => 1, i.MergeBelowPercent).Cells.Count);
        }

        [Fact]
        public void TamGiac_SplitAreasExact()
        {
            // h = x/10 − 0.5: đường 0 tại x = 5 → mỗi phần 50 m², V mỗi phần 12,5 m³
            var c = GridVolumeCalculator.Compute(Rect(0, 0, 10, 10), 10, true, GridVolumeMethod.TamGiac, (x, y) => 0, (x, y) => x / 10 - 0.5).Cells.Single();
            Assert.Equal(50, c.FillArea, 6);
            Assert.Equal(50, c.CutArea, 6);
            Assert.Equal(12.5, c.Fill, 6);
            Assert.Equal(0.25, c.FillMeanHeight!.Value, 6);
            GridVolumeCalculator.TriangleAreas(1, 1, -1, -1, out double ac, out double af);
            Assert.Equal(0.25, af, 9);
            Assert.Equal(0.75, ac, 9);
        }

        [Fact]
        public void AllMethods_AgreeOnLinearField()
        {
            // h tuyến tính: cả 3 cách cho cùng tổng đào/đắp trên ô đầy (không đổi dấu trong ô)
            Func<double, double, double?> design = (x, y) => (x / 20) + (y / 40) + 0.3;
            foreach (var m in new[] { GridVolumeMethod.OVuong, GridVolumeMethod.TamGiac, GridVolumeMethod.DaGiac })
            {
                var r = GridVolumeCalculator.Compute(Rect(0, 0, 40, 40), 10, true, m, (x, y) => 0, (x, y) => design(x, y));
                Assert.Equal(1600 * (1 + 0.5 + 0.3), r.TotalFill, 6);
            }
        }
    }

    public class XlsxWriterTests
    {
        [Theory]
        [InlineData(0, "A")]
        [InlineData(25, "Z")]
        [InlineData(26, "AA")]
        [InlineData(701, "ZZ")]
        [InlineData(702, "AAA")]
        public void ColumnName(int i, string n) => Assert.Equal(n, XlsxWorkbook.ColumnName(i));

        [Fact]
        public void SheetNames_CleanedAndUnique()
        {
            var wb = new XlsxWorkbook();
            var a = wb.AddSheet("Khối/lượng");
            var b = wb.AddSheet("Khối/lượng");
            Assert.Equal("Khối_lượng", a.Name);
            Assert.Equal("Khối_lượng (2)", b.Name);
        }

        [Fact]
        public void EscapesAndControlChars()
        {
            var wb = new XlsxWorkbook();
            var sh = wb.AddSheet("S");
            sh.Headers.Add("A&B <x>");
            sh.AddRow("a\u0001b", 1.5, null, true);
            using var ms = new MemoryStream();
            wb.Save(ms);
            ms.Position = 0;
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            using var s = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var doc = XDocument.Load(s);
            Assert.Contains("A&B <x>", doc.ToString(SaveOptions.DisableFormatting).Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">"));
        }
    }
}
