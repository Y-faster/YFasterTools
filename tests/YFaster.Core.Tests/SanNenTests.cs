using System;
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
            Assert.Equal("B3", GridDefinition.CellName(1, 2));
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
        public void Workbook_IsValidXlsx()
        {
            var r = GridVolumeCalculator.Compute(Rect(0, 0, 20, 10), 10, true, GridVolumeMethod.OVuong, (x, y) => 0, (x, y) => x / 10 - 1);
            var wb = GridVolumeCalculator.ToWorkbook(r, "");
            using var ms = new MemoryStream();
            wb.Save(ms);
            ms.Position = 0;
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            foreach (var name in new[] { "[Content_Types].xml", "xl/workbook.xml", "xl/styles.xml", "xl/worksheets/sheet1.xml", "xl/worksheets/sheet2.xml" })
            {
                var e = zip.GetEntry(name);
                Assert.NotNull(e);
                using var s = e!.Open();
                XDocument.Load(s); // XML hợp lệ
            }
            using var sh = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            string xml = new StreamReader(sh).ReadToEnd();
            Assert.Contains("BẢNG TÍNH KHỐI LƯỢNG SAN NỀN", xml);
            Assert.Contains("Tổng cộng", xml);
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
