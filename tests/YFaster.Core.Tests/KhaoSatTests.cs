using System.Linq;
using Xunit;
using YFaster.Core.KhaoSat;

namespace YFaster.Core.Tests
{
    public class PointFileParserTests
    {
        [Fact]
        public void Vn_SttXYZ_Space_NorthFirst()
        {
            var r = PointFileParser.Parse("1 1234567.123 567890.456 12.345 TN\n2 1234568.000 567891.000 12.500\n");
            Assert.Equal(PointColumnOrder.PNEZD, r.Order);
            Assert.Equal(2, r.Points.Count);
            Assert.Equal("1", r.Points[0].Name);
            Assert.Equal(1234567.123, r.Points[0].Northing, 6);
            Assert.Equal(567890.456, r.Points[0].Easting, 6);
            Assert.Equal(12.345, r.Points[0].Elevation, 6);
            Assert.Equal("TN", r.Points[0].Description);
            Assert.Empty(r.Errors);
        }

        [Fact]
        public void EastFirst_DetectedByMagnitude()
        {
            var r = PointFileParser.Parse("P1,567890.4,1234567.1,10.2,MD\nP2,567891.4,1234568.1,10.3,MD\n");
            Assert.Equal(PointDelimiter.Phay, r.Delimiter);
            Assert.Equal(PointColumnOrder.PENZD, r.Order);
            Assert.Equal(1234567.1, r.Points[0].Northing, 6);
            Assert.Equal(567890.4, r.Points[0].Easting, 6);
        }

        [Fact]
        public void Header_Skipped_Semicolon_CommaDecimal()
        {
            var r = PointFileParser.Parse("STT;X;Y;Z;Mô tả\n1;1234567,10;567890,20;5,30;Tim đường\n");
            Assert.Equal(PointDelimiter.ChamPhay, r.Delimiter);
            Assert.Equal(1, r.SkippedLines);
            var p = Assert.Single(r.Points);
            Assert.Equal(5.30, p.Elevation, 6);
            Assert.Equal("Tim đường", p.Description);
        }

        [Fact]
        public void NoName_Tab()
        {
            var r = PointFileParser.Parse("1234567.10\t567890.20\t5.3\n1234568.10\t567891.20\t5.4\n");
            Assert.Equal(PointDelimiter.Tab, r.Delimiter);
            Assert.Equal(PointColumnOrder.NEZD, r.Order);
            Assert.Equal(new[] { "1", "2" }, r.Points.Select(p => p.Name));
        }

        [Fact]
        public void LocalCoordinates_AmbiguousNote()
        {
            var r = PointFileParser.Parse("1 100.0 200.0 5\n2 110.0 210.0 6\n");
            Assert.Equal(PointColumnOrder.PNEZD, r.Order);
            Assert.Contains(r.Notes, n => n.Contains("Không phân biệt được"));
        }

        [Fact]
        public void BadLines_Reported_WithLineNumber()
        {
            var r = PointFileParser.Parse("1 1234567 567890 5\n# chú thích\n2 abc 567890 5\n3 1234567\n");
            Assert.Single(r.Points);
            Assert.Equal(2, r.Errors.Count);
            Assert.Equal(3, r.Errors[0].Line);
            Assert.Equal(4, r.Errors[1].Line);
        }

        [Fact]
        public void Penzd_EmptyQuotedDescription_Crlf()
        {
            // Dạng xuất PENZD khoảng trắng, mô tả rỗng "" (như tệp mẫu của Yan, số liệu giả)
            var r = PointFileParser.Parse("1 500010.1234 1283600.5678 850.1234 \"\"\r\n2 500015.0000 1283602.0000 851.0000 \"\"\r\n");
            Assert.Equal(PointColumnOrder.PENZD, r.Order);
            Assert.Equal(2, r.Points.Count);
            Assert.Equal(1283600.5678, r.Points[0].Northing, 6);
            Assert.Equal(500010.1234, r.Points[0].Easting, 6);
            Assert.Equal(string.Empty, r.Points[0].Description);
            Assert.Empty(r.Errors);
        }

        [Fact]
        public void ExplicitOrder_Overrides()
        {
            var r = PointFileParser.Parse("1 100 200 5\n", PointColumnOrder.PENZD);
            Assert.Equal(200, r.Points[0].Northing);
            Assert.Equal(100, r.Points[0].Easting);
        }
    }

    public class PointCheckerTests
    {
        private static SurveyPoint P(string n, double y, double x, double z, int line = 0)
            => new SurveyPoint { Name = n, Northing = y, Easting = x, Elevation = z, Line = line };

        private static SurveyPoint[] Field()
        {
            // Lưới 5x5 cách 10 m, cao độ 10 + 0.01*x
            return Enumerable.Range(0, 25).Select(k => P("P" + k, (k / 5) * 10, (k % 5) * 10, 10 + ((k % 5) * 0.1), k + 1)).ToArray();
        }

        [Fact]
        public void Clean_NoIssues()
        {
            var r = PointChecker.Check(Field(), new PointCheckOptions());
            Assert.Empty(r.Issues);
            Assert.Equal(10, r.MedianSpacing, 6);
        }

        [Fact]
        public void DuplicateName_And_Location()
        {
            var pts = Field().ToList();
            pts.Add(P("P3", 0, 30.004, 10.3, 99));      // trùng tên P3 và trùng vị trí cùng cao độ
            pts.Add(P("X1", 10, 10.002, 11.0, 100));    // trùng vị trí P6, khác cao độ
            var r = PointChecker.Check(pts, new PointCheckOptions { SpikeThreshold = null });
            Assert.Contains(r.Issues, i => i.Kind == PointIssueKind.TrungTen && i.Line == 99);
            Assert.Contains(r.Issues, i => i.Kind == PointIssueKind.TrungViTri && i.RelatedPoint == "P3");
            Assert.Contains(r.Issues, i => i.Kind == PointIssueKind.TrungViTriKhacCao && i.PointName == "X1");
        }

        [Fact]
        public void Spike_Empty_Range()
        {
            var pts = Field();
            pts[12].Elevation = 15;   // đột biến
            pts[3].Elevation = 0;     // trống
            pts[20].Elevation = 9;    // ngoài khoảng
            var r = PointChecker.Check(pts, new PointCheckOptions { ZMin = 9.5, ZMax = 20, SpikeThreshold = 1.0 });
            Assert.Contains(r.Issues, i => i.Kind == PointIssueKind.DotBien && i.PointName == "P12");
            Assert.Contains(r.Issues, i => i.Kind == PointIssueKind.CaoDoTrong && i.PointName == "P3");
            Assert.Contains(r.Issues, i => i.Kind == PointIssueKind.NgoaiKhoangCao && i.PointName == "P20");
            Assert.DoesNotContain(r.Issues, i => i.Kind == PointIssueKind.NgoaiKhoangCao && i.PointName == "P3");
            Assert.True(r.ErrorCount >= 2);
        }

        [Fact]
        public void Empty_Input() => Assert.Equal(0, PointChecker.Check(new SurveyPoint[0], null).PointCount);
    }

    public class CoordinateTableTests
    {
        [Fact]
        public void NaturalSort_And_XIsNorthing()
        {
            var rows = CoordinateTable.Build(new[]
            {
                new SurveyPoint { Name = "P10", Northing = 2, Easting = 1 },
                new SurveyPoint { Name = "P2", Northing = 4, Easting = 3 },
            }, true);
            Assert.Equal(new[] { "P2", "P10" }, rows.Select(r => r.Name));
            Assert.Equal(4, rows[0].X);
            Assert.Equal(3, rows[0].Y);
            Assert.Equal(1, rows[0].No);
        }

        [Theory]
        [InlineData(0, "0")]
        [InlineData(3, "0.000")]
        public void NumberFormat(int d, string f) => Assert.Equal(f, CoordinateTable.NumberFormat(d));
    }
}

namespace YFaster.Core.Tests
{
    using System.Linq;
    using YFaster.Core.KhaoSat;

    public class PointCheckerSlopeTests
    {
        [Fact]
        public void SteepSlope_NoFalseSpike()
        {
            // Sườn dốc 50 % (z tăng 5 m mỗi 10 m), tọa độ VN2000 lớn: không được báo đột biến
            var pts = Enumerable.Range(0, 49).Select(k => new SurveyPoint
            {
                Name = "P" + k, Easting = 500000 + ((k % 7) * 10), Northing = 1283000 + ((k / 7) * 10), Elevation = 850 + ((k % 7) * 5),
            }).ToArray();
            Assert.DoesNotContain(PointChecker.Check(pts, new PointCheckOptions()).Issues, i => i.Kind == PointIssueKind.DotBien);
            pts[24].Elevation += 2;
            var r = PointChecker.Check(pts, new PointCheckOptions());
            Assert.Contains(r.Issues, i => i.Kind == PointIssueKind.DotBien && i.PointName == "P24");
        }
    }
}

namespace YFaster.Core.Tests
{
    using YFaster.Core.KhaoSat;

    public class TextElevationTests
    {
        [Theory]
        [InlineData("853.00", 853.0)]
        [InlineData("{\\fArial|b0|i0|c0|p34;853.50}", 853.5)]
        [InlineData("+12,35", 12.35)]
        [InlineData("Z=5.2", 5.2)]
        [InlineData("CĐ: 4.10m", 4.10)]
        [InlineData("-1.5", -1.5)]
        public void Parses(string raw, double v)
        {
            Assert.True(TextElevation.TryParse(raw, out double z));
            Assert.Equal(v, z, 9);
        }

        [Theory]
        [InlineData("D300")]
        [InlineData("i=2%")]
        [InlineData("Km1+200")]
        [InlineData("Cống 2")]
        [InlineData("")]
        public void Rejects(string raw) => Assert.False(TextElevation.TryParse(raw, out _));

        [Fact]
        public void ToPoints_LayerFilter_ZMismatch_TopoNote()
        {
            var r = TextElevation.ToPoints(new[]
            {
                new TextSample { Text = "853.00", X = 1, Y = 2, Z = 853, Layer = "C-TOPO-MINR" },
                new TextSample { Text = "855.00", X = 3, Y = 4, Z = 854, Layer = "C-TOPO-MAJR" },
                new TextSample { Text = "D300", Layer = "C-TOPO-MINR" },
                new TextSample { Text = "9.9", Layer = "KHAC" },
            }, new[] { "c-topo-minr", "C-TOPO-MAJR" });
            Assert.Equal(2, r.Points.Count);
            Assert.Equal(2, r.Points[0].Northing);
            Assert.Equal(1, r.Points[0].Easting);
            Assert.Equal(1, r.NonNumeric);
            Assert.Equal(1, r.ZMismatch);
            Assert.Contains(r.Notes, n => n.Contains("đồng mức"));
        }
    }
}
