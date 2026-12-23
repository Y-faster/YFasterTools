using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YFaster.Core.Json;
using YFaster.Core.Standards;
using YFaster.Core.ThoatNuoc;

namespace YFaster.Core.Tests
{
    /// <summary>Dữ liệu mạng cống mẫu: G1 → G2 → G3 thẳng hàng theo trục x, mỗi đoạn 40 m.</summary>
    internal static class TnSample
    {
        public static TnStructure S(string name, double x, double? rim = 10, double? sump = 7, string net = "TN1", bool isNull = false)
            => new TnStructure { Name = name, Handle = "S" + name, Network = net, X = x, Y = 0, RimElevation = rim, SumpElevation = sump, SizeName = "Ga 1x1", IsNullStructure = isNull };

        /// <summary>Cống tròn, thành 3 cm; invS/invE là cao độ ĐÁY trong.</summary>
        public static TnPipe P(string name, string from, string to, double x0, double x1, double invS, double invE, double d = 0.3,
                               string flow = "BySlope", string net = "TN1", double c2c = 0)
            => new TnPipe
            {
                Name = name, Handle = "P" + name, Network = net, SizeName = "D" + Math.Round(d * 1000) + " BTCT", Material = "BTCT", Shape = "Circular",
                InnerDiameter = d, InnerHeight = d, OuterDiameter = d + 0.06, OuterHeight = d + 0.06, WallThickness = 0.03,
                StartX = x0, StartY = 0, StartZ = invS + (d / 2), EndX = x1, EndY = 0, EndZ = invE + (d / 2),
                StartStructure = from, EndStructure = to, FlowMethod = flow, CenterToCenterLength = c2c,
            };

        public static TnThresholds Thresholds(double? coverRoad = null) => new TnThresholds
        {
            MinSlope = new List<TnDiameterValue>
            {
                new TnDiameterValue { DiameterMm = 300, Value = 3, Id = "tn.doc_toi_thieu_d300" },
                new TnDiameterValue { DiameterMm = 400, Value = 2.5, Id = "tn.doc_toi_thieu_d400" },
            },
            MaxSpacing = new List<TnDiameterValue> { new TnDiameterValue { DiameterMm = 300, Value = 30, Id = "tn.kc_gieng_tham_toi_da_d300" } },
            CoverRoad = coverRoad,
        };
    }

    public class TnThresholdTests
    {
        [Fact]
        public void Lookup_ExactOrLargestBelow_ElseSmallest()
        {
            var t = TnSample.Thresholds().MinSlope;
            Assert.Equal(3, TnThresholds.Lookup(t, 300, out bool e1)!.Value);
            Assert.True(e1);
            Assert.Equal(3, TnThresholds.Lookup(t, 350, out bool e2)!.Value);
            Assert.False(e2);
            Assert.Equal(2.5, TnThresholds.Lookup(t, 800, out _)!.Value);
            Assert.Equal(3, TnThresholds.Lookup(t, 200, out bool e3)!.Value);
            Assert.False(e3);
            Assert.Null(TnThresholds.Lookup(new List<TnDiameterValue>(), 300, out _));
        }

        [Fact]
        public void FromConfig_ReadsDiameterIds_AndNotesMissing()
        {
            var cfg = StandardsConfig.Parse(@"{ ""items"": [
                { ""id"": ""tn.doc_toi_thieu_d300"", ""value"": 3.3, ""unit"": ""‰"", ""standard"": ""TCVN 7957:2023"" },
                { ""id"": ""tn.doc_toi_thieu_d1000"", ""value"": 1, ""unit"": ""‰"", ""standard"": ""TCVN 7957:2023"", ""status"": ""DaDoiChieu"", ""verifiedBy"": ""x"" },
                { ""id"": ""tn.doc_toi_thieu_d400"", ""value"": null, ""unit"": ""‰"", ""standard"": ""TCVN 7957:2023"" },
                { ""id"": ""tn.doc_toi_thieu_dabc"", ""value"": 9, ""unit"": ""‰"", ""standard"": ""TCVN 7957:2023"" },
                { ""id"": ""tn.kc_gieng_tham_toi_da_d600"", ""value"": 50, ""unit"": ""m"", ""standard"": ""TCVN 7957:2023"" },
                { ""id"": ""tn.do_sau_chon_via_he"", ""value"": 0.5, ""unit"": ""m"", ""standard"": ""TCVN 7957:2023"" }
            ] }");
            var t = TnThresholds.FromConfig(cfg);
            Assert.Equal(new[] { 300, 1000 }, t.MinSlope.Select(v => v.DiameterMm).ToArray());
            Assert.Single(t.MaxSpacing);
            Assert.Equal(0.5, t.CoverFor(CoverLocation.ViaHe));
            Assert.Null(t.CoverFor(CoverLocation.DuoiDuong));
            Assert.Contains(t.Notes, n => n.Contains("tn.doc_toi_thieu_d400") && n.Contains("Chưa nhập"));
            Assert.Contains(t.Notes, n => n.Contains("chưa đối chiếu") && n.Contains("tn.doc_toi_thieu_d300") && !n.Contains("d1000"));
        }

        [Fact]
        public void ShippedConfig_HasTnIds_AllWithoutGuessedValues()
        {
            string? dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "YFaster.sln"))) dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            var cfg = StandardsConfig.Parse(File.ReadAllText(Path.Combine(dir!, "config", "standards.vi.json")));
            Assert.Empty(cfg.Validate());
            var tn = cfg.Items.Where(i => i.Id.StartsWith("tn.", StringComparison.Ordinal)).ToList();
            Assert.Contains(tn, i => i.Id == "tn.doc_toi_thieu_d200");
            Assert.Contains(tn, i => i.Id == "tn.doc_toi_thieu_d1000");
            // Không tự đoán giá trị TCVN: mục tn.* đi kèm bundle phải để null cho đến khi đơn vị đối chiếu
            Assert.All(tn, i => Assert.Null(i.Value));
            var t = TnThresholds.FromConfig(cfg);
            Assert.Empty(t.MinSlope);
            Assert.Contains(t.Notes, n => n.Contains("Chưa nhập"));
        }
    }

    public class PipeNetworkCheckerTests
    {
        private static PipeCheckResult Run(List<TnPipe> pipes, List<TnStructure> structs, TnThresholds? th = null, PipeCheckInput? input = null)
            => PipeNetworkChecker.Check(pipes, structs, th ?? TnSample.Thresholds(), input ?? new PipeCheckInput { CheckSpacing = false });

        [Fact]
        public void CleanNetwork_NoIssues()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0, sump: 8.0), TnSample.S("G2", 40, sump: 7.8), TnSample.S("G3", 80, sump: 7.6) };
            var p = new List<TnPipe>
            {
                TnSample.P("C1", "G1", "G2", 0.5, 39.5, 8.2, 8.08),   // 3.04‰
                TnSample.P("C2", "G2", "G3", 40.5, 79.5, 7.98, 7.78, d: 0.4), // nối đỉnh: 8.38 = 8.38
            };
            var r = Run(p, s);
            Assert.Empty(r.Issues);
            Assert.Equal(1, r.NetworkCount);
            Assert.Equal(2, r.PipeCount);
        }

        [Fact]
        public void SlopeBelowMinimum_IsError_WithLimitFromTable()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40) };
            var p = new List<TnPipe> { TnSample.P("C1", "G1", "G2", 0, 40, 8.1, 8.04) }; // 1.5‰ < 3‰
            var i = Assert.Single(Run(p, s).Issues);
            Assert.Equal(TnIssueKind.DocNhoHonToiThieu, i.Kind);
            Assert.Equal(TnSeverity.Loi, i.Severity);
            Assert.Equal(1.5, i.Value!.Value, 6);
            Assert.Equal(3, i.Limit);
        }

        [Fact]
        public void ApproximateDiameter_NotedOnce()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40) };
            var p = new List<TnPipe> { TnSample.P("C1", "G1", "G2", 0, 40, 8.2, 8.0, d: 0.35) };
            var r = Run(p, s);
            Assert.Empty(r.Issues);
            Assert.Contains(r.Notes, n => n.Contains("D350 dùng tn.doc_toi_thieu_d300"));
        }

        [Fact]
        public void DeclaredStartToEnd_ButUphill_IsReverseSlope()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40) };
            var p = new List<TnPipe> { TnSample.P("C1", "G1", "G2", 0, 40, 8.0, 8.2, flow: "StartToEnd") };
            var r = Run(p, s);
            Assert.Contains(r.Issues, i => i.Kind == TnIssueKind.DocNguoc && i.Severity == TnSeverity.Loi);
            Assert.DoesNotContain(r.Issues, i => i.Kind == TnIssueKind.DocNhoHonToiThieu);
        }

        [Fact]
        public void FlatPipe_IsError_BidirectionalIsNot()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40) };
            Assert.Contains(Run(new List<TnPipe> { TnSample.P("C1", "G1", "G2", 0, 40, 8, 8) }, s).Issues, i => i.Kind == TnIssueKind.DocBang);
            Assert.DoesNotContain(Run(new List<TnPipe> { TnSample.P("C1", "G1", "G2", 0, 40, 8, 8, flow: "BiDirectional") }, s).Issues,
                                  i => i.Kind == TnIssueKind.DocBang);
        }

        [Fact]
        public void Cover_UsesRimWhenNoSurface_AndOverride()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0, rim: 9.0), TnSample.S("G2", 40, rim: 9.0) };
            // đáy 8.2 → đỉnh ngoài 8.2 + 0.3 + 0.03 = 8.53 → cover 0.47
            var p = new List<TnPipe> { TnSample.P("C1", "G1", "G2", 0, 40, 8.2, 8.08) };
            var r = Run(p, s, TnSample.Thresholds(coverRoad: 0.7), new PipeCheckInput { CheckSpacing = false, CheckJunction = false });
            var i = Assert.Single(r.Issues);
            Assert.Equal(TnIssueKind.DoSauChonThieu, i.Kind);
            Assert.Equal(0.47, i.Value!.Value, 6);
            Assert.Equal(0.0, i.X, 6); // điểm nông nhất ở đầu Start

            var r2 = Run(p, s, TnSample.Thresholds(), new PipeCheckInput { CheckSpacing = false, CheckJunction = false, MinCoverOverride = 0.4 });
            Assert.Empty(r2.Issues);
            Assert.Contains(r2.Notes, n => n.Contains("nhập tay"));
        }

        [Fact]
        public void Cover_UsesGroundSamples_AndWarnsMissing()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40) };
            var p = TnSample.P("C1", "G1", "G2", 0, 40, 8.2, 8.08);
            p.Ground = new List<TnGroundSample>
            {
                new TnGroundSample { Distance = 0, Z = 10 },
                new TnGroundSample { Distance = 20, Z = 8.9 },   // đỉnh tại 20 m = 8.47 → 0.43
                new TnGroundSample { Distance = 40, Z = null },
            };
            var r = Run(new List<TnPipe> { p }, s, TnSample.Thresholds(coverRoad: 0.7), new PipeCheckInput { CheckSpacing = false, CheckJunction = false });
            var cov = Assert.Single(r.Issues, i => i.Kind == TnIssueKind.DoSauChonThieu);
            Assert.Equal(0.43, cov.Value!.Value, 6);
            Assert.Equal(20, cov.X, 6);
            Assert.Contains(r.Issues, i => i.Kind == TnIssueKind.ThieuCaoDoDat);
        }

        [Fact]
        public void MissingThresholds_SkipChecks_WithNotes()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40) };
            var p = new List<TnPipe> { TnSample.P("C1", "G1", "G2", 0, 40, 8.1, 8.09) };
            var r = PipeNetworkChecker.Check(p, s, new TnThresholds(), new PipeCheckInput());
            Assert.Empty(r.Issues);
            Assert.Contains(r.Notes, n => n.Contains("Bỏ qua kiểm tra độ dốc"));
            Assert.Contains(r.Notes, n => n.Contains("Bỏ qua kiểm tra độ sâu chôn"));
            Assert.Contains(r.Notes, n => n.Contains("Bỏ qua kiểm tra khoảng cách"));
        }

        [Fact]
        public void Spacing_UsesCenterToCenterLength()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40) };
            var p = new List<TnPipe> { TnSample.P("C1", "G1", "G2", 0.5, 29.5, 8.2, 8.1, c2c: 40) };
            var r = Run(p, s, input: new PipeCheckInput { CheckJunction = false });
            var i = Assert.Single(r.Issues);
            Assert.Equal(TnIssueKind.KhoangCachGiengVuot, i.Kind);
            Assert.Equal(40, i.Value);
            Assert.Equal(30, i.Limit);
        }

        [Fact]
        public void Junction_OutletHigherThanInlet_SumpHigher_SmallerOutlet()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40, sump: 8.05), TnSample.S("G3", 80) };
            var p = new List<TnPipe>
            {
                TnSample.P("C1", "G1", "G2", 0, 40, 8.3, 8.0, d: 0.4),    // vào G2 đáy 8.00
                TnSample.P("C2", "G2", "G3", 40, 80, 8.1, 7.9, d: 0.3),   // ra G2 đáy 8.10, nhỏ hơn
            };
            var r = Run(p, s, input: new PipeCheckInput { CheckSlope = false, CheckSpacing = false, CheckCover = false });
            Assert.Contains(r.Issues, i => i.Kind == TnIssueKind.DayCongRaCaoHon && i.Name == "G2" && i.Severity == TnSeverity.Loi);
            Assert.Contains(r.Issues, i => i.Kind == TnIssueKind.DayGiengCaoHon && i.Name == "G2");
            Assert.Contains(r.Issues, i => i.Kind == TnIssueKind.CongRaNhoHon && i.Name == "G2" && i.Severity == TnSeverity.CanhBao);
            Assert.True(r.ErrorCount >= 2);
            Assert.Equal(TnSeverity.Loi, r.Issues[0].Severity); // lỗi xếp trước cảnh báo
        }

        [Fact]
        public void Junction_SmallPipeInvertBelowLarge_Warns_CrownJoinOptional()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40), TnSample.S("G3", 80), TnSample.S("G4", 40, net: "TN1") };
            s[3].Name = "G4"; s[3].Y = 40;
            var p = new List<TnPipe>
            {
                TnSample.P("C1", "G1", "G2", 0, 40, 8.3, 8.0, d: 0.6),     // lớn, đáy 8.00
                TnSample.P("C3", "G4", "G2", 40, 40, 8.2, 7.9, d: 0.3),    // nhỏ, đáy 7.90 < 8.00
                TnSample.P("C2", "G2", "G3", 40, 80, 7.85, 7.7, d: 0.6),
            };
            p[1].StartY = 40;
            // Hai cống cùng chảy vào (C1 D600, C3 D300) không so với nhau
            var noCheck = new PipeCheckInput { CheckSlope = false, CheckSpacing = false, CheckCover = false };
            noCheck.JoinMethods.Add(new TnNetworkJoin { NetworkName = "TN1", Method = TnJoinMethod.KhongKiem });
            var r = Run(p, s, input: noCheck);
            Assert.DoesNotContain(r.Issues, i => i.Kind == TnIssueKind.DayCongNhoThapHon || i.Kind == TnIssueKind.NoiDinhSai);

            // Nối đỉnh (mặc định theo tên): đỉnh vào thấp nhất C3 7.90 + 0.3 = 8.20; đỉnh ra C2 7.85 + 0.6 = 8.45 → lỗi
            var r2 = Run(p, s, input: new PipeCheckInput { CheckSlope = false, CheckSpacing = false, CheckCover = false });
            var e = Assert.Single(r2.Issues, i => i.Kind == TnIssueKind.NoiDinhSai);
            Assert.Equal(TnSeverity.Loi, e.Severity);
            Assert.Contains("C3", e.Message);
            Assert.Contains(r2.Notes, n => n.Contains("nối đỉnh"));

            // Nối đáy: đáy ra 7.85 < đáy vào thấp nhất 7.90 → đạt, giật cấp 0,05 m
            var inv = new PipeCheckInput { CheckSlope = false, CheckSpacing = false, CheckCover = false };
            inv.JoinMethods.Add(new TnNetworkJoin { NetworkName = "tn1", Method = TnJoinMethod.NoiDay });
            var r3 = Run(p, s, input: inv);
            Assert.DoesNotContain(r3.Issues, i => i.Kind == TnIssueKind.NoiDinhSai || i.Kind == TnIssueKind.DayCongRaCaoHon);
            Assert.Contains(r3.Notes, n => n.Contains("giật cấp") && n.Contains("tn.chenh_cao_giat_cap_toi_da"));

            // Ngưỡng giật cấp 0,03 m → cảnh báo
            var th = TnSample.Thresholds();
            th.DropMax = 0.03;
            var r4 = Run(p, s, th, inv);
            Assert.Contains(r4.Issues, i => i.Kind == TnIssueKind.GiatCapVuot && i.Severity == TnSeverity.CanhBao);
        }

        [Fact]
        public void UnconnectedEnd_Warns_MultipleOutlets_Warns()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40), TnSample.S("G3", 0) };
            var p = new List<TnPipe>
            {
                TnSample.P("C1", "G1", "G2", 0, 40, 8.3, 8.1),
                TnSample.P("C2", "G1", "G3", 0, 0, 8.3, 8.2),
                TnSample.P("C9", "G2", "", 40, 60, 8.1, 8.0),
            };
            p[1].EndY = 40;
            var r = Run(p, s, input: new PipeCheckInput { CheckSlope = false, CheckSpacing = false, CheckCover = false });
            Assert.Contains(r.Issues, i => i.Kind == TnIssueKind.CongHo && i.Name == "C9");
            Assert.Contains(r.Issues, i => i.Kind == TnIssueKind.NhieuCongRa && i.Name == "G1");
        }

        [Fact]
        public void SameStructureNames_InDifferentNetworks_AreSeparate()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40), TnSample.S("G1", 0, net: "TN2", sump: 9.5), TnSample.S("G2", 40, net: "TN2") };
            var p = new List<TnPipe> { TnSample.P("C1", "G1", "G2", 0, 40, 8.3, 8.1), TnSample.P("C1", "G1", "G2", 0, 40, 9.8, 9.6, net: "TN2") };
            var r = Run(p, s, input: new PipeCheckInput { CheckSlope = false, CheckSpacing = false, CheckCover = false });
            Assert.Empty(r.Issues);
            Assert.Equal(2, r.NetworkCount);
        }
    }

    public class PipeScheduleTests
    {
        [Fact]
        public void TrenchVolume_VerticalWalls_LinearDepth_IsExact()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0, rim: 10), TnSample.S("G2", 40, rim: 10) };
            var p = TnSample.P("C1", "G1", "G2", 0, 40, 8.2, 8.0); // đáy hào = đáy − 0.03 − 0.1
            var r = PipeSchedule.Build(new[] { p }, s, new TrenchOptions { ExtraWidthEachSide = 0.2, BeddingThickness = 0.1 });
            var row = Assert.Single(r.Pipes);
            double B = 0.36 + 0.4;
            Assert.Equal(B, row.TrenchWidth, 9);
            double h0 = 10 - (8.2 - 0.13), h1 = 10 - (8.0 - 0.13);
            Assert.Equal(h0, row.DepthUp!.Value, 9);
            Assert.Equal(h1, row.DepthDown!.Value, 9);
            Assert.Equal(B * (h0 + h1) / 2 * 40, row.CutVolume!.Value, 6);
            Assert.Equal(B * 0.1 * 40, row.BeddingVolume, 9);
            Assert.Equal(Math.PI * 0.36 * 0.36 / 4 * 40, row.PipeVolume, 9);
            Assert.Equal(row.CutVolume!.Value - row.BeddingVolume - row.PipeVolume, row.BackfillVolume!.Value, 9);
            Assert.Equal("G1", row.From);
            Assert.Equal(5, row.SlopePermille, 6);
        }

        [Fact]
        public void TrenchVolume_SideSlope_ConstantDepth()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0, rim: 10), TnSample.S("G2", 20, rim: 10) };
            var p = TnSample.P("C1", "G1", "G2", 0, 20, 8.03, 8.03, flow: "StartToEnd"); // đáy hào 8.0 → H = 2
            var r = PipeSchedule.Build(new[] { p }, s, new TrenchOptions { SideSlope = 0.5 });
            Assert.Equal(((0.36 * 2) + (0.5 * 4)) * 20, r.Pipes[0].CutVolume!.Value, 6);
        }

        [Fact]
        public void ReversedFlow_SwapsFromTo_MissingGround_NoVolume()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0, rim: null), TnSample.S("G2", 40, rim: 10) };
            var p = TnSample.P("C1", "G1", "G2", 0, 40, 8.0, 8.2); // đáy G2 cao hơn → chảy G2 → G1
            var r = PipeSchedule.Build(new[] { p }, s, new TrenchOptions());
            var row = r.Pipes[0];
            Assert.Equal("G2", row.From);
            Assert.Equal("G1", row.To);
            Assert.Equal(8.2, row.InvertUp, 9);
            Assert.Null(row.GroundDown);
            Assert.Null(row.CutVolume);
            Assert.Contains(r.Notes, n => n.Contains("thiếu cao độ đất"));
        }

        [Fact]
        public void Summary_GroupsBySizeAndMaterial_StructuresByType_Workbook()
        {
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40), TnSample.S("G10", 80) };
            s[2].SizeName = "Ga 1.5x1.5";
            var pipes = new[]
            {
                TnSample.P("C2", "G2", "G10", 40, 80, 8.1, 8.0),
                TnSample.P("C1", "G1", "G2", 0, 40, 8.3, 8.1),
                TnSample.P("C10", "G10", "", 80, 100, 8.0, 7.9, d: 0.6),
            };
            var r = PipeSchedule.Build(pipes, s, new TrenchOptions { Compute = false });
            Assert.Equal(new[] { "C1", "C2", "C10" }, r.Pipes.Select(x => x.Name).ToArray());
            Assert.Equal(new[] { "G1", "G2", "G10" }, r.Structures.Select(x => x.Name).ToArray());
            Assert.Equal(2, r.PipeSummary.Count);
            Assert.Equal(80, r.PipeSummary[0].Length, 9);
            Assert.Equal(2, r.PipeSummary[0].Count);
            Assert.Equal(2, r.StructureSummary.Single(x => x.SizeName == "Ga 1x1").Count);
            Assert.Equal(2, r.Structures.Single(x => x.Name == "G2").PipeCount);
            Assert.Equal(100, r.TotalLength, 9);
            Assert.Equal(0, r.TotalCut);

            var wb = PipeSchedule.ToWorkbook(r);
            Assert.Equal(new[] { "CONG", "GIENG", "TONG HOP" }, wb.Sheets.Select(x => x.Name).ToArray());
            using (var ms = new MemoryStream()) { wb.Save(ms); Assert.True(ms.Length > 1000); }
        }

        [Fact]
        public void NegativeTrenchParameter_Throws()
        {
            Assert.Throws<ArgumentException>(() => PipeSchedule.Build(new TnPipe[0], new TnStructure[0], new TrenchOptions { SideSlope = -1 }));
        }

        [Fact]
        public void NaturalComparer_OrdersNumbers()
        {
            var l = new List<string> { "G10", "G2", "g1", "G02", "A" };
            l.Sort(NaturalComparer.Instance);
            Assert.Equal(new[] { "A", "g1", "G2", "G02", "G10" }, l.ToArray());
        }

        [Fact]
        public void SampleStations_IncludeEnds()
        {
            Assert.Equal(new[] { 0.0, 5, 10, 12 }, TnPipeMath.SampleStations(12, 5).ToArray());
            Assert.Equal(new[] { 0.0, 10 }, TnPipeMath.SampleStations(10, 0).ToArray());
            Assert.Equal(new[] { 0.0, 5, 10 }, TnPipeMath.SampleStations(10, 5).ToArray());
        }
    }

    public class StructureNumberingTests
    {
        private static (List<TnPipe>, List<TnStructure>) Net()
        {
            var s = new List<TnStructure>
            {
                TnSample.S("A", 50), TnSample.S("B", 0), TnSample.S("C", 100), TnSample.S("N", 120, isNull: true),
                TnSample.S("Far", 60), TnSample.S("X", 0, net: "TN2"),
            };
            s[4].Y = 30;
            var p = new List<TnPipe>
            {
                TnSample.P("p1", "B", "A", 0, 50, 8.5, 8.3),
                TnSample.P("p2", "A", "C", 50, 100, 8.3, 8.1),
                TnSample.P("p3", "C", "N", 100, 120, 8.1, 8.0),
                TnSample.P("p4", "Far", "A", 60, 50, 8.6, 8.35),
            };
            return (p, s);
        }

        private static StationOffset? Along(TnStructure s) => s.X <= 110 ? new StationOffset(s.X, s.Y) : (StationOffset?)null;

        [Fact]
        public void ByAlignment_SortsByStation_FiltersOffset_SkipsNull()
        {
            var (p, s) = Net();
            var r = StructureNumbering.Plan(p, s, new StructureNumberingInput { NetworkName = "tn1", Prefix = "HG", Digits = 2, MaxOffset = 10 }, Along);
            Assert.Equal(new[] { "B", "A", "C" }, r.Items.Select(i => i.OldName).ToArray());
            Assert.Equal(new[] { "HG01", "HG02", "HG03" }, r.Items.Select(i => i.NewName).ToArray());
            Assert.Equal(0, r.Items[0].Station);
            Assert.Contains(r.Notes, n => n.Contains("cách tuyến quá"));
            Assert.Equal(3, r.ChangedCount);
            Assert.False(r.Applied);
        }

        [Fact]
        public void ByFlow_FollowsDownstream_StartStepSuffix()
        {
            var (p, s) = Net();
            var r = StructureNumbering.Plan(p, s, new StructureNumberingInput
            {
                NetworkName = "TN1", Mode = NumberingMode.TheoDongChay, StartStructureName = "Far",
                Prefix = "G", StartNumber = 10, Step = 5, Suffix = "a", SkipNullStructures = false,
            }, null);
            Assert.Equal(new[] { "Far", "A", "C", "N" }, r.Items.Select(i => i.OldName).ToArray());
            Assert.Equal(new[] { "G10a", "G15a", "G20a", "G25a" }, r.Items.Select(i => i.NewName).ToArray());
        }

        [Fact]
        public void RenamePipes_BetweenRenamedStructures()
        {
            var (p, s) = Net();
            var r = StructureNumbering.Plan(p, s, new StructureNumberingInput { NetworkName = "TN1", RenamePipes = true, PipeTemplate = "C{tu}-{den}", MaxOffset = null }, Along);
            var pipes = r.Items.Where(i => i.Kind == "Cống").ToList();
            // G: B=G1, A=G2, Far=G3 (lý trình 60), C=G4
            Assert.Equal(new[] { "CG1-G2", "CG2-G4", "CG3-G2" }, pipes.Select(i => i.NewName).ToArray());
            Assert.Contains(r.Notes, n => n.Contains("chỉ có một đầu"));
        }

        [Fact]
        public void Conflict_WithUnrenamedStructure_Throws()
        {
            var (p, s) = Net();
            s[3].Name = "G2"; // Null Structure bị bỏ qua, nhưng tên G2 trùng tên mới
            p[2].EndStructure = "G2";
            var ex = Assert.Throws<ArgumentException>(() =>
                StructureNumbering.Plan(p, s, new StructureNumberingInput { NetworkName = "TN1", MaxOffset = 10 }, Along));
            Assert.Contains("G2", ex.Message);
        }

        [Fact]
        public void InvalidInputs_Throw()
        {
            var (p, s) = Net();
            Assert.Throws<ArgumentException>(() => StructureNumbering.Plan(p, s, new StructureNumberingInput { NetworkName = "TN1", Step = 0 }, Along));
            Assert.Throws<ArgumentException>(() => StructureNumbering.Plan(p, s, new StructureNumberingInput { NetworkName = "" }, Along));
            Assert.Throws<ArgumentException>(() => StructureNumbering.Plan(p, s, new StructureNumberingInput { NetworkName = "TN1" }, null));
            Assert.Throws<ArgumentException>(() => StructureNumbering.Plan(p, s,
                new StructureNumberingInput { NetworkName = "TN1", Mode = NumberingMode.TheoDongChay, StartStructureName = "ZZ" }, null));
        }
    }

    public class TnDtoAndNameTests
    {
        [Theory]
        [InlineData(typeof(PipeCheckInput))]
        [InlineData(typeof(PipeCheckResult))]
        [InlineData(typeof(PipeScheduleInput))]
        [InlineData(typeof(PipeScheduleResult))]
        [InlineData(typeof(StructureNumberingInput))]
        [InlineData(typeof(StructureNumberingResult))]
        [InlineData(typeof(TnPipe))]
        [InlineData(typeof(TnThresholds))]
        public void Schema_And_RoundTrip(Type t)
        {
            Assert.NotNull(JsonSchemaGenerator.Generate(t));
            object o = Activator.CreateInstance(t)!;
            Assert.NotNull(JsonDto.Deserialize(JsonDto.Serialize(o), t));
        }

        [Fact]
        public void Input_FromJson()
        {
            var i = JsonDto.Deserialize<PipeCheckInput>("{\"networkNames\":[\"TN1\"],\"location\":\"ViaHe\",\"minCoverOverride\":0.5}");
            Assert.Equal(CoverLocation.ViaHe, i.Location);
            Assert.Equal(0.5, i.MinCoverOverride);
            Assert.True(i.CheckSlope);
        }

        [Theory]
        [InlineData("YT_TN_QAQC")]
        [InlineData("YT_TN_THONGKE")]
        [InlineData("YT_TN_GIENG")]
        public void CommandNames_AreSafeForVietnameseKeyboard(string name) =>
            Assert.True(CommandNameRules.IsValid(name), string.Join("; ", CommandNameRules.Check(name)));

        [Fact]
        public void GroundProfile_NullStructureRim_IsMissing()
        {
            var p = new TnPipe { Name = "C1", StartStructure = "G1", EndStructure = "N1", StartX = 0, EndX = 40 };
            var map = new Dictionary<string, TnStructure>(StringComparer.OrdinalIgnoreCase)
            {
                ["G1"] = new TnStructure { Name = "G1", RimElevation = 10 },
                ["N1"] = new TnStructure { Name = "N1", RimElevation = 7.9, IsNullStructure = true },
            };
            var g = TnPipeMath.GroundProfile(p, map);
            Assert.Equal(10, g[0].Z);
            Assert.Null(g[1].Z);
        }

        [Fact]
        public void RenamePlanCompare_DetectsChangedPlan()
        {
            var a = new List<RenameItem> { new RenameItem { Handle = "1A", OldName = "S1", NewName = "G01" } };
            var same = new List<RenameItem> { new RenameItem { Handle = "1a", OldName = "S1", NewName = "G01" } };
            var moved = new List<RenameItem> { new RenameItem { Handle = "2B", OldName = "S2", NewName = "G01" } };
            Assert.True(RenamePlanCompare.Same(a, same));
            Assert.False(RenamePlanCompare.Same(a, moved));
            Assert.False(RenamePlanCompare.Same(a, null));
        }

        [Fact]
        public void MinCover_ToOuterCrown_AndC3dComparison()
        {
            // Tâm ống Z = 8, cao ngoài 0,4 → đỉnh ngoài 8,2; đất 10 và 9,5 → chôn min 1,3 m ở đầu End
            var p = new TnPipe { Name = "C1", StartX = 0, EndX = 10, StartZ = 8, EndZ = 8, InnerHeight = 0.3, OuterHeight = 0.4, C3dMinCover = 1.28, C3dReferenceSurface = "EG" };
            p.Ground.Add(new TnGroundSample { Distance = 0, Z = 10 });
            p.Ground.Add(new TnGroundSample { Distance = 10, Z = 9.5 });
            var c = TnPipeMath.MinCover(p, null, out double st, out int miss, out int n);
            Assert.Equal(1.3, c!.Value, 6);
            Assert.Equal(10, st, 6);
            Assert.Equal(0, miss);
            Assert.Equal(2, n);

            var sched = PipeSchedule.Build(new[] { p }, new TnStructure[0], null);
            Assert.Equal(1.3, sched.Pipes[0].MinCover!.Value, 6);
            Assert.Equal(1.28, sched.Pipes[0].C3dMinCover);

            Assert.Null(TnPipeMath.CoverSourceNote(new[] { p }, "eg"));
            Assert.Contains("khác", TnPipeMath.CoverSourceNote(new[] { p }, "FG")!);
            Assert.Contains("chưa gán", TnPipeMath.CoverSourceNote(new[] { new TnPipe() }, "EG")!);
        }

        [Theory]
        [InlineData("TN mua tuyen 1", TnJoinMethod.NoiDinh)]
        [InlineData("Nước thải khu A", TnJoinMethod.NoiDay)]
        [InlineData("XLNT-01", TnJoinMethod.NoiDay)]
        [InlineData("Sewer main", TnJoinMethod.NoiDay)]
        [InlineData("", TnJoinMethod.NoiDinh)]
        public void GuessJoin_ByNetworkName(string name, TnJoinMethod expected)
        {
            Assert.Equal(expected, PipeCheckInput.GuessJoin(name));
        }

        [Fact]
        public void Numbering_DefaultOnlyStructuresOnAlignment()
        {
            var s = new List<TnStructure> { TnSample.S("A", 0), TnSample.S("B", 40), TnSample.S("Far", 20) };
            var p = new List<TnPipe> { TnSample.P("C1", "A", "B", 0, 40, 8.3, 8.1) };
            StationOffset? Pos(TnStructure x) => x.Name == "Far" ? new StationOffset(20, -30) : new StationOffset(x.X, 0);
            var r = StructureNumbering.Plan(p, s, new StructureNumberingInput { NetworkName = "TN1" }, Pos);
            Assert.DoesNotContain(r.Items, i => i.OldName == "Far");
            Assert.Contains(r.Notes, n => n.Contains("cách tuyến quá"));
            var all = StructureNumbering.Plan(p, s, new StructureNumberingInput { NetworkName = "TN1", MaxOffset = null }, Pos);
            Assert.Contains(all.Items, i => i.OldName == "Far");
        }

        [Fact]
        public void Segmentation_HdpeFixed_BtctBySize_RealRemainder()
        {
            var h = PipeSegmentation.Split(null, "HDPE", "D300 HDPE", 300, 20.5)!.Value;
            Assert.Equal(("HDPE", 6.0, 3, 2.5, 4), (h.Rule, h.UnitLength, h.WholeCount, h.Remainder, h.TotalCount));
            var b = PipeSegmentation.Split(null, "Bê tông cốt thép", "", 600, 32.15)!.Value;
            Assert.Equal(("BTCT", 4.0, 8, 0.15, 9), (b.Rule, b.UnitLength, b.WholeCount, b.Remainder, b.TotalCount));
            Assert.Equal(3.0, PipeSegmentation.Split(null, "", "D1200 BTCT", 1200, 9)!.Value.UnitLength);
            Assert.Equal(0, PipeSegmentation.Split(null, "", "D1200 BTCT", 1200, 9)!.Value.Remainder);
            Assert.Equal(2.0, PipeSegmentation.Split(null, "Reinforced Concrete", "", 200, 5)!.Value.UnitLength);
            Assert.Null(PipeSegmentation.Split(null, "Ductile Iron", "Pipe D300", 300, 10)); // "pe" trong "Pipe" không khớp
        }

        [Fact]
        public void Structure_OutletAndInlets_SortedByDiameter()
        {
            var s = new List<TnStructure> { TnSample.S("A", 0), TnSample.S("C", 0), TnSample.S("B", 40), TnSample.S("D", 80) };
            s[2].GroundElevation = 10.5;
            s[2].StyleName = "Ga VN";
            var pipes = new[]
            {
                TnSample.P("C1", "A", "B", 0, 40, 8.3, 8.1, d: 0.4),
                TnSample.P("C2", "C", "B", 0, 40, 8.4, 8.2, d: 0.6),
                TnSample.P("C3", "B", "D", 40, 80, 7.9, 7.7, d: 0.6),
            };
            var r = PipeSchedule.Build(pipes, s, new TrenchOptions { Compute = false });
            var b = r.Structures.Single(x => x.Name == "B");
            Assert.Equal(("C3", 600, 7.9), (b.Outlet!.Pipe, b.Outlet.DiameterMm, Math.Round(b.Outlet.Invert, 3)));
            Assert.Equal(new[] { "C2", "C1" }, b.Inlets.Select(l => l.Pipe).ToArray());
            Assert.Equal(10.5, b.Ground);
            Assert.Equal("Ga VN", b.StyleName);
            Assert.Equal(3, b.PipeCount);
            Assert.Equal(new[] { 10, 10, 10 }, r.Pipes.Select(x => x.SegmentTotal ?? -1).ToArray()); // BTCT D400/600 đốt 4 m, L = 40

            var wb = PipeSchedule.ToWorkbook(r);
            foreach (var sh in wb.Sheets.Take(2)) Assert.Equal(sh.Headers.Count, sh.SubHeaders.Count);
            Assert.Equal("Style", wb.Sheets[0].SubHeaders.Last());
            Assert.Equal("Style cống", wb.Sheets[0].Headers.Last());
            using var ms = new System.IO.MemoryStream();
            wb.Save(ms);
            Assert.True(ms.Length > 0);
        }

        [Fact]
        public void Numbering_Flow_StopsAtNumbered_NextNumber()
        {
            // Nhánh 1: A → J → X (đã đánh số G1..G3), nhánh 2: B → J
            var s = new List<TnStructure> { TnSample.S("G1", 0), TnSample.S("G2", 40), TnSample.S("G3", 80), TnSample.S("B", 0) };
            foreach (var x in s.Take(3)) x.Numbered = true;
            var p = new List<TnPipe>
            {
                TnSample.P("C1", "G1", "G2", 0, 40, 8.3, 8.1), TnSample.P("C2", "G2", "G3", 40, 80, 8.0, 7.8),
                TnSample.P("C3", "B", "G2", 0, 40, 8.4, 8.2),
            };
            var input = new StructureNumberingInput { NetworkName = "TN1", Mode = NumberingMode.TheoDongChay, StartStructureName = "B", StartNumber = 4, RenamePipes = true };
            var r = StructureNumbering.Plan(p, s, input, null);
            Assert.Equal(new[] { "B→G4", "C3→G4-G2" }, r.Items.Select(i => i.OldName + "→" + i.NewName).ToArray());
            Assert.Equal("G2", r.StoppedAt);
            Assert.Equal(5, r.NextNumber);
            input.StopAtNumbered = false;
            var all = StructureNumbering.Plan(p, s, input, null);
            Assert.Equal(3, all.Items.Count(i => i.Kind == "Giếng"));
            Assert.Equal(7, all.NextNumber);
        }
    }
}
