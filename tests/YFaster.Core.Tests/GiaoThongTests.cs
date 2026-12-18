using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;
using YFaster.Core.Export;
using YFaster.Core.Geometry;
using YFaster.Core.GiaoThong;
using YFaster.Core.Json;

namespace YFaster.Core.Tests
{
    /// <summary>
    /// Tuyến thử dựng bằng tích phân độ cong: mỗi phân đoạn có độ cong đầu/cuối (1/R, dương = rẽ trái), biến thiên tuyến tính
    /// (clothoid). Dùng để kiểm tra lõi tính yếu tố cong mà không cần Civil 3D.
    /// </summary>
    internal sealed class TestPath
    {
        private readonly List<(double Len, double K0, double K1, SegmentKind Kind, double? R)> _parts = new List<(double, double, double, SegmentKind, double?)>();
        private readonly double _x0, _y0, _heading0;

        public TestPath(double x0, double y0, double headingDeg)
        {
            _x0 = x0;
            _y0 = y0;
            _heading0 = headingDeg * Math.PI / 180;
        }

        public TestPath Line(double len) { _parts.Add((len, 0, 0, SegmentKind.Thang, null)); return this; }
        public TestPath Arc(double len, double signedR) { _parts.Add((len, 1 / signedR, 1 / signedR, SegmentKind.Cung, Math.Abs(signedR))); return this; }
        public TestPath Spiral(double len, double fromSignedR, double toSignedR)
        {
            _parts.Add((len, double.IsInfinity(fromSignedR) ? 0 : 1 / fromSignedR, double.IsInfinity(toSignedR) ? 0 : 1 / toSignedR, SegmentKind.ChuyenTiep, null));
            return this;
        }

        public double Length => _parts.Sum(p => p.Len);

        public List<AlignmentSegment> Segments(double startStation = 0)
        {
            var list = new List<AlignmentSegment>();
            double s = startStation;
            foreach (var p in _parts)
            {
                list.Add(new AlignmentSegment { Kind = p.Kind, StartStation = s, EndStation = s + p.Len, Radius = p.R });
                s += p.Len;
            }
            return list;
        }

        public Pt2 PointAt(double station)
        {
            double x = _x0, y = _y0, th = _heading0, remain = Math.Max(0, station);
            foreach (var p in _parts)
            {
                double l = Math.Min(remain, p.Len);
                if (l <= 0) break;
                // Simpson trên [0, l]
                int n = 400;
                double h = l / n, sx = 0, sy = 0;
                for (int i = 0; i <= n; i++)
                {
                    double t = i * h;
                    double ang = th + (p.K0 * t) + ((p.K1 - p.K0) * t * t / (2 * p.Len));
                    double w = i == 0 || i == n ? 1 : (i % 2 == 1 ? 4 : 2);
                    sx += w * Math.Cos(ang);
                    sy += w * Math.Sin(ang);
                }
                x += sx * h / 3;
                y += sy * h / 3;
                th += (p.K0 * l) + ((p.K1 - p.K0) * l * l / (2 * p.Len));
                remain -= l;
            }
            return new Pt2(x, y);
        }

        public AlignmentGeometry Geometry(double startStation = 0)
            => new AlignmentGeometry(startStation, startStation + Length, Segments(startStation), s => PointAt(s - startStation));
    }

    public class CurveGrouperTests
    {
        private static AlignmentSegment S(SegmentKind k, double a, double b, double? r = null) => new AlignmentSegment { Kind = k, StartStation = a, EndStation = b, Radius = r };

        [Fact]
        public void SpiralArcSpiral_IsOneCurve()
        {
            var g = CurveGrouper.Group(new[]
            {
                S(SegmentKind.Thang, 0, 100), S(SegmentKind.ChuyenTiep, 100, 150), S(SegmentKind.Cung, 150, 250, 300),
                S(SegmentKind.ChuyenTiep, 250, 300), S(SegmentKind.Thang, 300, 400),
            });
            var c = Assert.Single(g);
            Assert.Equal(1, c.Index);
            Assert.Equal(100, c.StartStation);
            Assert.Equal(300, c.EndStation);
            Assert.Equal(150, c.ArcStartStation);
            Assert.Equal(250, c.ArcEndStation);
            Assert.Equal(50, c.SpiralInLength);
            Assert.Equal(300, c.Radius);
        }

        [Fact]
        public void TwoArcsTouching_AreTwoCurves_WithNote()
        {
            var g = CurveGrouper.Group(new[] { S(SegmentKind.Cung, 0, 50, 100), S(SegmentKind.Cung, 50, 120, 150), S(SegmentKind.Thang, 120, 200) });
            Assert.Equal(2, g.Count);
            Assert.Null(g[0].ArcStartStation);
            Assert.Equal(50, g[1].StartStation);
            Assert.Contains(g[1].Notes, n => n.Contains("cong ghép"));
            Assert.Empty(g[0].Notes);
        }

        [Fact]
        public void SpiralsBetweenArcs_SplitHalf()
        {
            var g = CurveGrouper.Group(new[]
            {
                S(SegmentKind.ChuyenTiep, 0, 30), S(SegmentKind.Cung, 30, 80, 200), S(SegmentKind.ChuyenTiep, 80, 110),
                S(SegmentKind.ChuyenTiep, 110, 140), S(SegmentKind.Cung, 140, 200, 250), S(SegmentKind.ChuyenTiep, 200, 230),
            });
            Assert.Equal(2, g.Count);
            Assert.Equal(110, g[0].EndStation);
            Assert.Equal(110, g[1].StartStation);
            Assert.Equal(140, g[1].ArcStartStation);
        }

        [Fact]
        public void GapBreaksRun_AndSpiralOnly()
        {
            var g = CurveGrouper.Group(new[] { S(SegmentKind.ChuyenTiep, 0, 30), S(SegmentKind.ChuyenTiep, 30, 60), S(SegmentKind.Cung, 70, 90, 50) });
            Assert.Equal(2, g.Count);
            Assert.Null(g[0].Radius);
            Assert.Contains(g[0].Notes, n => n.Contains("chỉ gồm chuyển tiếp"));
            Assert.Equal(2, g[1].Index);
        }
    }

    public class CurveElementTests
    {
        [Fact]
        public void SimpleArc_LeftTurn_MatchesFormulas()
        {
            double r = 200, alphaDeg = 30, a = alphaDeg * Math.PI / 180;
            var path = new TestPath(1000, 2000, 0).Line(100).Arc(r * a, r).Line(150);
            var geom = path.Geometry();
            var groups = CurveGrouper.Group(geom.Segments);
            var c = Assert.Single(CurveElementCalculator.Compute("T1", geom, groups));

            Assert.Equal("Đ1", c.Name);
            Assert.Equal("Trái", c.Turn);
            Assert.Equal(alphaDeg, c.Deflection, 4);
            Assert.Equal("30°00'00\"", c.DeflectionText);
            Assert.Equal(r * Math.Tan(a / 2), c.Tangent1!.Value, 3);
            Assert.Equal(r * Math.Tan(a / 2), c.Tangent2!.Value, 3);
            Assert.Equal(r * ((1 / Math.Cos(a / 2)) - 1), c.External!.Value, 3);
            Assert.Equal(r * a, c.Length, 6);
            Assert.Equal(100 + (r * Math.Tan(a / 2)), c.StationPI!.Value, 3);
            // Đỉnh nằm trên đường thẳng đầu (hướng Đông từ 1000,2000)
            Assert.Equal(2000, c.PINorthing!.Value, 3);
            Assert.Equal(1000 + 100 + (r * Math.Tan(a / 2)), c.PIEasting!.Value, 3);
            Assert.Equal(string.Empty, c.Note);
        }

        [Fact]
        public void SpiralCurve_RightTurn_MatchesClothoidFormulas()
        {
            double r = 300, l = 50, alphaDeg = 40, a = alphaDeg * Math.PI / 180;
            double arcAngle = a - (l / r); // mỗi chuyển tiếp quay L/(2R)
            var path = new TestPath(0, 0, 90).Line(80).Spiral(l, double.PositiveInfinity, -r).Arc(r * arcAngle, -r)
                                             .Spiral(l, -r, double.PositiveInfinity).Line(60);
            var geom = path.Geometry(500);
            var groups = CurveGrouper.Group(geom.Segments);
            var c = Assert.Single(CurveElementCalculator.Compute("T2", geom, groups));

            double p = (l * l / (24 * r)) - (Math.Pow(l, 4) / (2688 * Math.Pow(r, 3)));
            double t = (l / 2) - (Math.Pow(l, 3) / (240 * r * r));
            double tExpected = ((r + p) * Math.Tan(a / 2)) + t;
            double eExpected = ((r + p) / Math.Cos(a / 2)) - r;

            Assert.Equal("Phải", c.Turn);
            Assert.Equal(alphaDeg, c.Deflection, 3);
            Assert.Equal(50, c.SpiralIn, 6);
            Assert.Equal(50, c.SpiralOut, 6);
            Assert.Equal(580, c.StationTD, 6);
            Assert.Equal(630, c.StationND!.Value, 6);
            Assert.Equal(tExpected, c.Tangent1!.Value, 2);
            Assert.Equal(tExpected, c.Tangent2!.Value, 2);
            Assert.Equal(eExpected, c.External!.Value, 2);
            Assert.Equal((2 * l) + (r * arcAngle), c.Length, 6);
        }

        [Fact]
        public void ReverseCurves_TwoElements()
        {
            var path = new TestPath(0, 0, 0).Line(50).Arc(60, 150).Arc(60, -150).Line(50);
            var geom = path.Geometry();
            var list = CurveElementCalculator.Compute("T", geom, CurveGrouper.Group(geom.Segments));
            Assert.Equal(2, list.Count);
            Assert.Equal("Trái", list[0].Turn);
            Assert.Equal("Phải", list[1].Turn);
            Assert.Equal(60.0 / 150 * 180 / Math.PI, list[0].Deflection, 3);
            Assert.Equal(150 * Math.Tan(0.2), list[1].Tangent1!.Value, 3);
        }

        [Fact]
        public void Hairpin_Over180_KeepsTurnAndSkipsPI()
        {
            double r = 30, a = 200 * Math.PI / 180;
            var path = new TestPath(0, 0, 0).Line(40).Arc(r * a, r).Line(40);
            var geom = path.Geometry();
            var c = Assert.Single(CurveElementCalculator.Compute("T", geom, CurveGrouper.Group(geom.Segments)));
            Assert.Equal("Trái", c.Turn);
            Assert.Equal(200, c.Deflection, 2);
            Assert.Null(c.Tangent1);
            Assert.Contains("179", c.Note);
        }

        [Fact]
        public void Workbook_HasSheetPerAlignment()
        {
            var res = new CurveTableResult
            {
                Curves =
                {
                    new CurveElement { AlignmentName = "A", Name = "Đ1", Radius = 100, Tangent1 = 10, Tangent2 = 10, StationTD = 10, StationTC = 30 },
                    new CurveElement { AlignmentName = "B", Name = "Đ1", Radius = 50 },
                },
            };
            var wb = CurveTable.ToWorkbook(res);
            Assert.Equal(2, wb.Sheets.Count);
            Assert.Equal("BẢNG YẾU TỐ CONG: A", wb.Sheets[0].TitleLines[0]);
            Assert.Single(wb.Sheets[0].Rows);
            using (var ms = new System.IO.MemoryStream()) wb.Save(ms);
        }

        [Fact]
        public void TangentText_ShowsBothWhenAsymmetric()
        {
            var inv = CultureInfo.InvariantCulture;
            Assert.Equal("10.00", CurveTable.TangentText(new CurveElement { Tangent1 = 10, Tangent2 = 10.005 }, inv));
            Assert.Equal("10.00 / 12.50", CurveTable.TangentText(new CurveElement { Tangent1 = 10, Tangent2 = 12.5 }, inv));
        }

        [Theory]
        [InlineData(30.0, "30°00'00\"")]
        [InlineData(25.50416667, "25°30'15\"")]
        [InlineData(10.99999, "11°00'00\"")]
        [InlineData(0.0, "0°00'00\"")]
        public void Dms(double deg, string expected) => Assert.Equal(expected, AngleFormatter.Dms(deg));
    }

    public class StakeoutTests
    {
        private static List<CurveGroup> OneCurve() => new List<CurveGroup>
        {
            new CurveGroup { Index = 1, StartStation = 380.5, EndStation = 520.3, Radius = 200 },
        };

        [Fact]
        public void NamesAndMerging()
        {
            var notes = new List<string>();
            var rows = StakeoutBuilder.Build(0, 1250, OneCurve(), new StakeoutInput { DetailInterval = 20, CurveInterval = 10 }, notes);
            var byName = rows.GroupBy(r => r.Name).ToDictionary(g => g.Key, g => g.First());

            Assert.Equal(0, byName["Km0"].Station);
            Assert.Equal("Đầu tuyến", byName["Km0"].Note);
            Assert.Equal(StakeKind.Km, byName["Km0"].Kind);
            Assert.Equal(100, byName["H1"].Station);
            Assert.Equal(1000, byName["Km1"].Station);
            Assert.Equal(new[] { 200.0, 1200.0 }, rows.Where(r => r.Name == "H2").Select(r => r.Station).ToArray());
            Assert.Equal(1250, byName["Cuối tuyến"].Station);
            Assert.Equal(380.5, byName["TĐ1"].Station);
            Assert.Equal(450.4, byName["P1"].Station, 9);
            Assert.Equal(520.3, byName["TC1"].Station);
            Assert.DoesNotContain(rows, r => r.Name.StartsWith("NĐ"));

            // H4 = 400 nằm trong cong, H2 = 200 trùng cọc chi tiết → không sinh thêm cọc chi tiết, không ghi chú
            Assert.Equal(string.Empty, byName["H2"].Note);
            Assert.Single(rows, r => Math.Abs(r.Station - 200) < 1e-9);
            // Trong cong bước 10: 390..520; ngoài cong bước 20: 20..380, 540..1240
            Assert.Contains(rows, r => Math.Abs(r.Station - 390) < 1e-9 && r.Kind == StakeKind.ChiTiet);
            Assert.Contains(rows, r => Math.Abs(r.Station - 520) < 1e-9 && r.Kind == StakeKind.ChiTiet);
            Assert.DoesNotContain(rows, r => Math.Abs(r.Station - 530) < 1e-9);
            Assert.Contains(rows, r => Math.Abs(r.Station - 540) < 1e-9);

            // Đánh số chi tiết liên tục, tăng dần theo lý trình
            var details = rows.Where(r => r.Kind == StakeKind.ChiTiet).ToList();
            Assert.Equal("C1", details[0].Name);
            Assert.Equal(20, details[0].Station);
            Assert.Equal("C" + details.Count, details[details.Count - 1].Name);

            // Lý trình tăng, khoảng cách lẻ/cộng dồn
            for (int i = 1; i < rows.Count; i++)
            {
                Assert.True(rows[i].Station > rows[i - 1].Station);
                Assert.Equal(rows[i].Station - rows[i - 1].Station, rows[i].Distance, 9);
                Assert.Equal(i + 1, rows[i].No);
            }
            Assert.Equal("Km0+380.50", byName["TĐ1"].StationText);
            Assert.Empty(notes);
        }

        [Fact]
        public void SpiralPoints_ExtraStakes_AndOutOfRange()
        {
            var curves = new List<CurveGroup> { new CurveGroup { Index = 3, StartStation = 100, ArcStartStation = 150, ArcEndStation = 250, EndStation = 300, Radius = 300 } };
            var notes = new List<string>();
            var input = new StakeoutInput
            {
                DetailInterval = 0, IncludeH = false,
                ExtraStakes = { new ExtraStake { Name = "Cống 1", Station = 175 }, new ExtraStake { Name = "Ngoài", Station = 5000 }, new ExtraStake { Name = "Trùng", Station = 150.002 } },
            };
            var rows = StakeoutBuilder.Build(50, 400, curves, input, notes);
            Assert.Equal(new[] { "Đầu tuyến", "TĐ3", "NĐ3", "Cống 1", "P3", "NC3", "TC3", "Cuối tuyến" }, rows.Select(r => r.Name).ToArray());
            Assert.Equal("Trùng", rows[2].Note);
            Assert.Single(notes);
            Assert.Contains("Ngoài", notes[0]);
            Assert.Equal(50, rows[1].Distance);
            Assert.Equal(50, rows[1].Cumulative);
        }

        [Fact]
        public void NegativeStartStation_KmNaming()
        {
            var rows = StakeoutBuilder.Build(-1150, 120, new List<CurveGroup>(), new StakeoutInput { DetailInterval = 0, IncludeStartEnd = false });
            Assert.Equal(new[] { "-H1", "-Km1", "-H9", "-H8", "-H7", "-H6", "-H5", "-H4", "-H3", "-H2", "-H1", "Km0", "H1" }, rows.Select(r => r.Name).ToArray());
            rows = rows.Where(r => r.Station > -150).ToList();
            Assert.Equal("-Km0+100.00", rows[0].StationText);
            Assert.Equal("-H1", rows[0].Name);
        }

        [Fact]
        public void EmptyPrefix_AndValidation()
        {
            var rows = StakeoutBuilder.Build(0, 60, new List<CurveGroup>(), new StakeoutInput { DetailPrefix = "", IncludeKm = false, IncludeStartEnd = false });
            Assert.Equal(new[] { "1", "2", "3", "4" }, rows.Select(r => r.Name).ToArray());
            Assert.Throws<ArgumentException>(() => StakeoutBuilder.Build(0, 60, null!, new StakeoutInput { DetailInterval = -1 }));
            Assert.Throws<ArgumentException>(() => StakeoutBuilder.Build(10, 10, null!, new StakeoutInput()));
            Assert.Throws<ArgumentException>(() => StakeoutBuilder.Build(0, 1e9, null!, new StakeoutInput { DetailInterval = 0.001 }));
        }

        [Fact]
        public void Workbook_And_Height()
        {
            var s = new StakeRow { No = 1, Name = "Km0", StationText = "Km0+000.00", ExistingZ = 10, DesignZ = 10.5 };
            s.UpdateHeight();
            Assert.Equal(0.5, s.Height!.Value, 9);
            var wb = StakeTable.ToWorkbook(new StakeoutResult { AlignmentName = "Tuyen 1", EndStation = 100, Stakes = { s } });
            Assert.Equal("BẢNG TỌA ĐỘ CỌC: Tuyen 1", wb.Sheets[0].TitleLines[0]);
            Assert.Equal(StakeTable.Headers.Length, wb.Sheets[0].Headers.Count);
            Assert.Equal("+0.50", StakeTable.Rows(new[] { s }, CultureInfo.InvariantCulture)[0][9]);
            using (var ms = new System.IO.MemoryStream()) wb.Save(ms);
        }

        [Fact]
        public void ExtrasFor_ByAlignment()
        {
            var one = new StakeoutInput
            {
                Alignments = { new StakeoutTarget { AlignmentName = "T1" } },
                ExtraStakes = { new ExtraStake { Name = "Cống", Station = 50 }, new ExtraStake { Name = "Cầu", Station = 80, AlignmentName = "t2" } },
            };
            // Một tuyến: cọc không ghi tuyến được nhận, cọc của tuyến khác bị bỏ
            Assert.Equal(new[] { "Cống" }, StakeoutBuilder.ExtrasFor(one, "T1").Select(x => x.Name));

            one.Alignments.Add(new StakeoutTarget { AlignmentName = "T2" });
            one.Alignments.Add(new StakeoutTarget { AlignmentName = " t1 " }); // trùng tên: không tính thêm tuyến
            Assert.Empty(StakeoutBuilder.ExtrasFor(one, "T1"));
            Assert.Equal(new[] { "Cầu" }, StakeoutBuilder.ExtrasFor(one, "T2").Select(x => x.Name));
            one.ExtraStakes.Add(new ExtraStake { Name = "Cọc lạ", Station = 5, AlignmentName = "T9" });
            var notes = StakeoutBuilder.ExtraNotes(one);
            Assert.Equal(2, notes.Count);
            Assert.Contains("đang rải 2 tuyến", notes[0]);
            Assert.Contains("T9", notes[1]);
            var rows = StakeoutBuilder.Build(0, 100, new List<CurveGroup>(), one, null, StakeoutBuilder.ExtrasFor(one, "T2"));
            Assert.Contains(rows, r => r.Name == "Cầu" && r.Kind == StakeKind.BoSung);
            Assert.DoesNotContain(rows, r => r.Name == "Cống");
        }

        [Fact]
        public void LegacySingleAlignment_And_GuessKind()
        {
            var i = JsonDto.Deserialize<StakeoutInput>("{\"alignmentName\":\"T1\",\"profileName\":\"TK\"}");
            var t = Assert.Single(i.EffectiveTargets());
            Assert.Equal("T1", t.AlignmentName);
            Assert.Equal("TK", t.ProfileName);
            Assert.Equal(StakeKind.Km, StakeoutBuilder.GuessKind("Km2"));
            Assert.Equal(StakeKind.H, StakeoutBuilder.GuessKind("-H3"));
            Assert.Equal(StakeKind.TiepDau, StakeoutBuilder.GuessKind("TĐ1"));
            Assert.Equal(StakeKind.GiuaCong, StakeoutBuilder.GuessKind("P12"));
            Assert.Equal(StakeKind.CuoiTuyen, StakeoutBuilder.GuessKind("Cuối tuyến"));
            Assert.Equal(StakeKind.ChiTiet, StakeoutBuilder.GuessKind("C15"));
            Assert.Equal(StakeKind.ChiTiet, StakeoutBuilder.GuessKind("Hầm"));
        }

        [Fact]
        public void Renumber_SortsAndRecomputesDistances()
        {
            var rows = StakeoutBuilder.Renumber(new[]
            {
                new StakeRow { Name = "C2", Station = 140, Kind = StakeKind.ChiTiet },
                new StakeRow { Name = "Cọc tay", Station = 125.5, Kind = StakeKind.SampleLine },
                new StakeRow { Name = "H1", Station = 100, Kind = StakeKind.H },
            }, 0);
            Assert.Equal(new[] { "H1", "Cọc tay", "C2" }, rows.Select(r => r.Name));
            Assert.Equal(new[] { 1, 2, 3 }, rows.Select(r => r.No));
            Assert.Equal(100, rows[0].Distance, 9);
            Assert.Equal(25.5, rows[1].Distance, 9);
            Assert.Equal(14.5, rows[2].Distance, 9);
            Assert.Equal(140, rows[2].Cumulative, 9);
            Assert.Equal("Km0+125.50", rows[1].StationText);
            Assert.Equal("Sample Line", StakeoutBuilder.KindText(StakeKind.SampleLine));
        }

        [Fact]
        public void Workbook_ManyAlignments_SummaryFirst()
        {
            var a = new StakeoutResult { AlignmentName = "RD_D24", SampleLineGroupName = "RD_D24 - Cọc", ProfileName = "TK_24", EndStation = 250,
                                         Stakes = { new StakeRow { No = 1, Name = "Km0" }, new StakeRow { No = 2, Name = "H1" } } };
            var b = new StakeoutResult { AlignmentName = "RD_A3-A1", StartStation = 10, EndStation = 110, Stakes = { new StakeRow { No = 1, Name = "H1" } } };
            var wb = StakeTable.ToWorkbook(new[] { a, b });
            Assert.Equal(3, wb.Sheets.Count);
            Assert.Equal("TONG HOP", wb.Sheets[0].Name);
            Assert.Equal(StakeTable.SummaryHeaders.Length, wb.Sheets[0].Headers.Count);
            Assert.Equal("BẢNG TỌA ĐỘ CỌC: RD_D24", wb.Sheets[1].TitleLines[0]);
            Assert.Equal("BẢNG TỌA ĐỘ CỌC: RD_A3-A1", wb.Sheets[2].TitleLines[0]);
            using (var ms = new System.IO.MemoryStream()) wb.Save(ms);
        }

        [Fact]
        public void SampleLineNames_Unique()
        {
            var rows = StakeoutBuilder.Build(0, 2150, new List<CurveGroup>(), new StakeoutInput { DetailInterval = 0, IncludeStartEnd = false });
            StakeoutBuilder.AssignSampleLineNames(rows, new[] { "Km2" });
            Assert.Equal("Km0", rows[0].SampleLineName);
            Assert.Equal("H1 (Km0)", rows[1].SampleLineName);
            Assert.Equal("H1 (Km1)", rows.Single(r => r.Station == 1100).SampleLineName);
            Assert.Equal("Km2_2", rows.Single(r => r.Station == 2000).SampleLineName);
            Assert.Equal(rows.Count, rows.Select(r => r.SampleLineName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [Fact]
        public void SampleLineNames_UniqueAcrossDrawing()
        {
            var a = StakeoutBuilder.Build(0, 150, new List<CurveGroup>(), new StakeoutInput { DetailInterval = 50 });
            var b = StakeoutBuilder.Build(0, 150, new List<CurveGroup>(), new StakeoutInput { DetailInterval = 50 });
            StakeoutBuilder.AssignSampleLineNames(a, new string[0], "RD_A2");
            StakeoutBuilder.AssignSampleLineNames(b, a.Select(r => r.SampleLineName), "RD_A3-A1");
            Assert.Equal("RD_A2 - Km0", a[0].SampleLineName);
            Assert.Equal("RD_A3-A1 - Km0", b[0].SampleLineName);
            Assert.Equal("Km0", b[0].Name);
            Assert.Empty(a.Select(r => r.SampleLineName).Intersect(b.Select(r => r.SampleLineName)));

            // Chỉ tên cọc: tuyến đầu giữ "Km0", tuyến sau trùng thì thêm tên tuyến
            StakeoutBuilder.AssignSampleLineNames(a, new string[0], "RD_A2", withAlignment: false);
            StakeoutBuilder.AssignSampleLineNames(b, a.Select(r => r.SampleLineName), "RD_A3-A1", withAlignment: false);
            Assert.Equal("Km0", a[0].SampleLineName);
            Assert.Equal("RD_A3-A1 - Km0", b[0].SampleLineName);
        }

        [Theory]
        [InlineData(typeof(StakeoutInput))]
        [InlineData(typeof(StakeoutResult))]
        [InlineData(typeof(StakeoutBatchResult))]
        [InlineData(typeof(StakeExportInput))]
        [InlineData(typeof(StakeExportResult))]
        [InlineData(typeof(CurveTableInput))]
        [InlineData(typeof(CurveTableResult))]
        public void Dto_SchemaAndRoundTrip(Type t)
        {
            Assert.NotNull(JsonSchemaGenerator.Generate(t));
            object o = Activator.CreateInstance(t)!;
            Assert.NotNull(JsonDto.Deserialize(JsonDto.Serialize(o), t));
        }

        [Fact]
        public void StakeoutInput_FromJson()
        {
            var i = JsonDto.Deserialize<StakeoutInput>("{\"alignments\":[{\"alignmentName\":\"T1\",\"profileName\":\"TK\"},{\"alignmentName\":\"T2\"}],"
                + "\"detailInterval\":25,\"extraStakes\":[{\"name\":\"Cống\",\"station\":120.5,\"alignmentName\":\"T2\"}]}");
            Assert.Equal(2, i.Alignments.Count);
            Assert.Equal("T1", i.Alignments[0].AlignmentName);
            Assert.Equal("TK", i.Alignments[0].ProfileName);
            Assert.Null(i.Alignments[1].SampleLineGroupName);
            Assert.Equal("T2", i.ExtraStakes[0].AlignmentName);
            Assert.Equal(25, i.DetailInterval);
            Assert.Equal(120.5, i.ExtraStakes[0].Station);
            Assert.True(i.IncludeKm);
        }
    }
}

namespace YFaster.Core.Tests
{
    using Xunit;
    using YFaster.Core.GiaoThong;

    public class StationParserTests
    {
        [Theory]
        [InlineData("1250.5", 1250.5)]
        [InlineData("1250,5", 1250.5)]
        [InlineData("Km1+250.50", 1250.5)]
        [InlineData("km 2 + 005,25", 2005.25)]
        [InlineData("0+100", 100)]
        [InlineData("-Km0+100", -100)]
        public void Parses(string text, double expected)
        {
            Assert.True(StationParser.TryParse(text, out double v));
            Assert.Equal(expected, v, 9);
        }

        [Theory]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("Km1+1200")]
        [InlineData("1,250.5,1")]
        [InlineData("Km-1+20")]
        public void Rejects(string text) => Assert.False(StationParser.TryParse(text, out _));
    }

    public class JunctionFinderTests
    {
        // Tuyến thẳng lấy điểm mỗi 1 m, lý trình bắt đầu từ start
        private static StationTrack Line(string name, double x0, double y0, double x1, double y1, double start = 0)
        {
            double len = Math.Sqrt(((x1 - x0) * (x1 - x0)) + ((y1 - y0) * (y1 - y0)));
            int n = (int)Math.Ceiling(len);
            var pts = Enumerable.Range(0, n + 1).Select(i => Math.Min(i, len))
                .Select(d => (start + d, new Pt2(x0 + ((x1 - x0) * d / len), y0 + ((y1 - y0) * d / len))));
            return new StationTrack(name, pts);
        }

        private static StakeoutInput Opt(bool cross = true, bool curb = false) => new StakeoutInput { AutoIntersections = cross, AutoCurbReturns = curb };

        [Fact]
        public void Crossing_StakesOnBothTargets_NotOnOthers()
        {
            var a = Line("A", 0, 0, 200, 0);               // Đông
            var b = Line("B", 120.5, -50, 120.5, 80, 1000); // Bắc, cắt A tại x=120.5
            var c = Line("C", 0, 30, 200, 30);             // song song A, cắt B
            var r = JunctionFinder.Find(new[] { "A", "B" }, new[] { a, b, c }, Opt());
            var onA = r.Where(x => x.AlignmentName == "A").ToList();
            var onB = r.Where(x => x.AlignmentName == "B").OrderBy(x => x.Station).ToList();
            Assert.Single(onA);
            Assert.Equal(120.5, onA[0].Station, 3);
            Assert.Equal("NG1", onA[0].Name);
            Assert.Equal(StakeKind.NutGiao, onA[0].Kind);
            Assert.Contains("B", onA[0].Note);
            Assert.Equal(2, onB.Count);                     // giao A và giao C (C không rải vẫn tính)
            Assert.Equal(1050, onB[0].Station, 3);
            Assert.Equal(1080, onB[1].Station, 3);
            Assert.Equal(new[] { "NG1", "NG2" }, onB.Select(x => x.Name));
            Assert.DoesNotContain(r, x => x.AlignmentName == "C");
        }

        [Fact]
        public void TJunction_EndNearCenterline_Counts()
        {
            var main = Line("Chinh", 0, 0, 300, 0);
            var side = Line("Nhanh", 150, 0.4, 150, 100);   // đầu tuyến nhánh hụt 0,4 m
            var r = JunctionFinder.Find(new[] { "Chinh", "Nhanh" }, new[] { main, side }, Opt());
            Assert.Equal(150, r.Single(x => x.AlignmentName == "Chinh").Station, 3);
            Assert.Equal(0, r.Single(x => x.AlignmentName == "Nhanh").Station, 3);
        }

        [Fact]
        public void ChainedAlignments_EndToStart_NotJunction()
        {
            var a = Line("Doan1", 0, 0, 100, 0);
            var b = Line("Doan2", 100.3, 0, 200, 0);
            Assert.Empty(JunctionFinder.Find(new[] { "Doan1", "Doan2" }, new[] { a, b }, Opt()));
        }

        [Fact]
        public void Build_TJunctionAtStart_KeepsStartName()
        {
            var rows = StakeoutBuilder.Build(0, 100, new List<CurveGroup>(), new StakeoutInput { DetailInterval = 0, IncludeH = false, IncludeKm = false },
                extras: new[] { new ExtraStake { Name = "NG1", Station = 0, Kind = StakeKind.NutGiao, Note = "giao Chinh" } });
            Assert.Equal("Đầu tuyến", rows[0].Name);
            Assert.Contains("NG1", rows[0].Note);
        }

        [Fact]
        public void Refine_UsedWhenClose()
        {
            var a = Line("A", 0, 0, 100, 0);
            var b = Line("B", 40, -10, 40, 10);
            var r = JunctionFinder.Find(new[] { "A" }, new[] { a, b }, Opt(), refine: (al, p) => al == "A" ? 40.0004 : (double?)null);
            Assert.Equal(40.0004, r.Single().Station, 4);
        }

        [Fact]
        public void CurbReturns_TwoRoads_OneStakePerEnd_SameRoadArcSkipped()
        {
            var main = Line("Chinh", 0, 0, 300, 0);
            var side = Line("Nhanh", 150, 0, 150, 100);
            // Cung bó vỉa góc phần tư trên-phải: mép chính y = 7,5 (x = 162,5) nối mép nhánh x = 157,5 (y = 12,5)
            var arcs = new[]
            {
                new CurbArc(new Pt2(162.5, 7.5), new Pt2(157.5, 12.5), "R5"),
                new CurbArc(new Pt2(200, 7.5), new Pt2(230, 7.5), "cong tuyến"), // hai đầu cùng tuyến chính: bỏ
            };
            var notes = new List<string>();
            var r = JunctionFinder.Find(new[] { "Chinh", "Nhanh" }, new[] { main, side }, Opt(cross: false, curb: true), arcs, notes: notes);
            var bvMain = r.Single(x => x.AlignmentName == "Chinh");
            var bvSide = r.Single(x => x.AlignmentName == "Nhanh");
            Assert.Equal(StakeKind.BoVia, bvMain.Kind);
            Assert.Equal("BV1", bvMain.Name);
            Assert.Equal(162.5, bvMain.Station, 3);
            Assert.Equal(12.5, bvSide.Station, 3);
            Assert.Contains("trái", bvMain.Note);
            Assert.Single(notes);
        }

        [Fact]
        public void Build_JunctionStakeOverridesDetail_KeepsNote()
        {
            var rows = StakeoutBuilder.Build(0, 100, new List<CurveGroup>(), new StakeoutInput { DetailInterval = 20, IncludeH = false, IncludeKm = false },
                extras: new[] { new ExtraStake { Name = "NG1", Station = 40, Kind = StakeKind.NutGiao, Note = "giao B" } });
            var r = rows.Single(x => Math.Abs(x.Station - 40) < 1e-9);
            Assert.Equal("NG1", r.Name);
            Assert.Equal(StakeKind.NutGiao, r.Kind);
            Assert.Equal("giao B", r.Note);
            Assert.Equal(StakeKind.NutGiao, StakeoutBuilder.GuessKind("NG2"));
            Assert.Equal(StakeKind.BoVia, StakeoutBuilder.GuessKind("BV10"));
        }
    }
}
