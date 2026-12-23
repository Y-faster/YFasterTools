using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using Xunit;
using YFaster.Core.CapNuoc;
using YFaster.Core.Json;
using YFaster.Core.ThoatNuoc;

namespace YFaster.Core.Tests
{
    public class CapNuocTests
    {
        private static CnPipe Pipe(string name, int dn, double len, string mat = "HDPE", string net = "CN1")
            => new CnPipe { Name = name, Network = net, DiameterMm = dn, OuterDiameter = dn / 1000.0, Material = mat, Length2D = len, Length3D = len, EndX = len };

        private static CnPart Fit(string type, string family = "", params int[] ports)
            => new CnPart { PartType = type, Family = family, PortDiametersMm = ports.ToList(), Network = "CN1" };

        private static WaterScheduleResult Build(IEnumerable<CnPipe>? p = null, IEnumerable<CnPart>? f = null, WaterScheduleInput? i = null)
            => WaterSchedule.Build(p ?? new CnPipe[0], f ?? new CnPart[0], i);

        [Fact]
        public void TongHopTheoDn_CaTrongDacTa()
        {
            var r = Build(new[] { Pipe("O1", 110, 50), Pipe("O2", 110, 70), Pipe("O3", 160, 100) });
            Assert.Equal(new[] { (110, 120.0), (160, 100.0) }, r.PipeSummary.Select(s => (s.DiameterMm, s.Length)));
            Assert.Equal(220, r.TotalLength);
        }

        [Fact]
        public void CungDnKhacVatLieu_HaiDong()
        {
            var r = Build(new[] { Pipe("O1", 110, 50), Pipe("O2", 110, 70, "Gang dẻo") });
            Assert.Equal(2, r.PipeSummary.Count);
        }

        [Fact]
        public void PhuKienLa_VaoChuaPhanLoai_KhongMat()
        {
            var r = Build(f: new[] { Fit("Tee", "", 110, 110, 110), Fit("Elbow", "", 110, 110), Fit("Elbow", "", 110, 110), Fit("Custom", "ABC-01", 110) });
            Assert.Equal(4, r.Fittings.Sum(x => x.Count));
            var u = Assert.Single(r.Fittings, x => x.Kind == CnPartKind.ChuaPhanLoai);
            Assert.Equal((1, "ABC-01"), (u.Count, u.Note));
            Assert.Equal(2, r.Fittings.Single(x => x.Kind == CnPartKind.Cut).Count);
            Assert.Contains(r.Notes, n => n.Contains("chưa phân loại"));
        }

        [Fact]
        public void LoaiNguoiDungGan_UuTien_VaChuyenSangThietBi()
        {
            var p = Fit("Custom", "ABC-01", 110);
            var input = new WaterScheduleInput { KindRules = { new CnKindRule { Key = CnClassifier.Key(p), Kind = CnPartKind.Van } } };
            var r = Build(f: new[] { p }, i: JsonDto.Deserialize<WaterScheduleInput>(JsonDto.Serialize(input)));
            Assert.Empty(r.Fittings);
            Assert.Equal(CnPartKind.Van, Assert.Single(r.Devices).Kind);
        }

        [Theory]
        [InlineData(false, "Elbow", "", CnPartKind.Cut)]
        [InlineData(false, "", "Tê đều HDPE", CnPartKind.Te)]
        [InlineData(false, "", "Reducing Tee", CnPartKind.Te)]
        [InlineData(false, "", "Côn thu", CnPartKind.Con)]
        [InlineData(false, "", "Phụ kiện cấp nước", CnPartKind.ChuaPhanLoai)] // "cấp" không phải "cap"
        [InlineData(false, "", "End Cap", CnPartKind.NutBit)]
        [InlineData(false, "Cap", "", CnPartKind.NutBit)]
        [InlineData(true, "FireHydrant", "", CnPartKind.TruCuuHoa)]
        [InlineData(true, "", "Trụ cứu hỏa D100", CnPartKind.TruCuuHoa)]
        [InlineData(true, "Valve", "Gate valve 110 millimeter", CnPartKind.Van)]
        [InlineData(true, "", "Water Meter", CnPartKind.DongHo)]
        [InlineData(true, "", "Diameter 110", CnPartKind.ChuaPhanLoai)]
        [InlineData(true, "", "butterfly_valves", CnPartKind.Van)]
        [InlineData(true, "Valve", "Trụ cứu hỏa DN100", CnPartKind.TruCuuHoa)]
        [InlineData(true, "Valve", "Đồng hồ DN50", CnPartKind.DongHo)]
        [InlineData(false, "", "PHU KIEN CAP NUOC", CnPartKind.ChuaPhanLoai)]
        [InlineData(false, "", "Cross-linked PE Elbow", CnPartKind.Cut)]
        public void NhanLoai(bool app, string type, string family, CnPartKind expected)
            => Assert.Equal(expected, CnClassifier.Guess(new CnPart { IsAppurtenance = app, PartType = type, Family = family }));

        [Fact]
        public void NhanLoai_TiengVietDangToHop()
            => Assert.Equal(CnPartKind.Te, CnClassifier.Guess(new CnPart { Family = "Tê đều".Normalize(System.Text.NormalizationForm.FormD) }));

        [Fact]
        public void CoVaGoc()
        {
            Assert.Equal("DN160x110", CnClassifier.SizeText(new[] { 110, 160, 160 }));
            Assert.Equal("DN110", CnClassifier.SizeText(new[] { 110, 110 }));
            Assert.Equal(string.Empty, CnClassifier.SizeText(new[] { 0 }));
            Assert.Equal(22.5, CnClassifier.AngleFromText("100 mm x 22.5 deg elbow"));
            Assert.Equal(90, CnClassifier.AngleFromText("Cút 90°"));
            Assert.Equal(90, CnClassifier.AngleFromText("90-degree elbow"));
            Assert.Equal(45, CnClassifier.AngleFromText("Cút 45 độ"));
            Assert.Null(CnClassifier.AngleFromText("Cút HDPE D110 PN10 độ dày 6.6mm"));
            Assert.Null(CnClassifier.AngleFromText("elbow 100 mm"));
            Assert.Equal(90, CnMath.CombinedAngleDeg(Math.PI / 2, 0)!.Value, 6);
            Assert.Null(CnMath.CombinedAngleDeg(0, 0));
        }

        [Theory]
        [InlineData(0.11, null, 110)]
        [InlineData(110, null, 110)]
        [InlineData(6, "Inch", 152.4)]
        [InlineData(110, "Millimeter", 110)]
        [InlineData(0.11, "Meter", 110)]
        [InlineData(-1, null, 0)]
        public void DoiDuongKinhRaMm(double v, string? unit, double mm) => Assert.Equal(mm, CnMath.ToMm(v, unit), 6);

        [Fact]
        public void ChieuDai3DVa2D()
        {
            var p = Pipe("O1", 110, 50);
            p.Length3D = 50.5;
            Assert.Equal(50.5, Build(new[] { p }).TotalLength);
            var r = Build(new[] { p }, i: new WaterScheduleInput { Use2DLength = true });
            Assert.Equal(50, r.TotalLength);
            Assert.Contains("2D", r.Notes[0]);
        }

        [Fact]
        public void OngCong_NuaDuongTron()
        {
            // Bulge 1 = nửa đường tròn ngược chiều kim đồng hồ, dây từ (0;0) tới (20;0): bụng cung ở phía y âm
            var p = new CnPipe { EndX = 20, Bulge = 1 };
            Assert.Equal(Math.PI * 10, CnMath.PlanLength(p), 6);
            var m = CnMath.PointAt(p, Math.PI * 5);
            Assert.Equal(10, m.X, 6);
            Assert.Equal(-10, m.Y, 6);
            var e = CnMath.PointAt(p, Math.PI * 10);
            Assert.Equal(20, e.X, 6);
            Assert.Equal(0, e.Y, 6);
        }

        private static CnPipe WithGround(double z)
        {
            var p = Pipe("O1", 200, 10);
            p.StartZ = p.EndZ = 0;
            p.ReferenceSurface = "TK";
            foreach (var l in new[] { p.CoverGround, p.TrenchGround })
                l.AddRange(new[] { new TnGroundSample { Distance = 0, Z = z }, new TnGroundSample { Distance = 10, Z = z + 0.2 } });
            return p;
        }

        [Fact]
        public void HaoVaDoSauChon()
        {
            var t = new TrenchOptions { ExtraWidthEachSide = 0.2, BeddingThickness = 0.1, SideSlope = 0 };
            var r = Build(new[] { WithGround(1) }, i: new WaterScheduleInput { Trench = t });
            var row = r.Pipes[0];
            Assert.Equal(0.9, row.MinCover!.Value, 9);
            Assert.Equal(1.1, row.MaxCover!.Value, 9);
            // B = 0,6; H = 1,2 và 1,4 → V = 0,6·1,3·10
            Assert.Equal(7.8, row.CutVolume!.Value, 9);
            Assert.Equal(0.6, row.BeddingVolume!.Value, 9);
            Assert.Equal(7.8 - 0.6 - (Math.PI * 0.01 * 10), row.BackfillVolume!.Value, 9);
        }

        [Fact]
        public void DoSauChon_UuTienGiaTriCivil3D()
        {
            var p = WithGround(1);
            p.C3dMinCover = 0.85;
            Assert.Equal(0.85, Build(new[] { p }).Pipes[0].MinCover);
        }

        [Fact]
        public void OngRaNgoaiMatMotPhan_DeTrongVaGhiChu()
        {
            var p = WithGround(1);
            p.CoverGround[1].Z = null;
            var r = Build(new[] { p });
            Assert.Null(r.Pipes[0].MinCover);
            Assert.Contains(r.Notes, n => n.Contains("một phần"));
        }

        [Fact]
        public void HaoTheoChieuDaiTamDenTam()
        {
            var p = WithGround(1);
            p.Length2D = 11;
            var t = new TrenchOptions { ExtraWidthEachSide = 0.2, BeddingThickness = 0.1 };
            var row = Build(new[] { p }, i: new WaterScheduleInput { Trench = t }).Pipes[0];
            Assert.Equal(7.8 * 1.1, row.CutVolume!.Value, 9);
            Assert.Equal(0.66, row.BeddingVolume!.Value, 9);
        }

        [Fact]
        public void GanChuaPhanLoai_DuocGiu_VaTraKhoa()
        {
            var p = Fit("Elbow", "Họ chung", 110);
            var q = Fit("Tee", "Họ chung", 110);
            var r = Build(f: new[] { p, q }, i: new WaterScheduleInput { KindRules = { new CnKindRule { Key = CnClassifier.Key(p) } } });
            Assert.Equal(CnClassifier.Key(p), r.Fittings.Single(x => x.Kind == CnPartKind.ChuaPhanLoai).Key);
            Assert.Single(r.Fittings, x => x.Kind == CnPartKind.Te);
        }

        [Fact]
        public void ChuaGanMat_DeTrongVaGhiChu()
        {
            var bad = Pipe("O2", 110, 30);
            var r = Build(new[] { WithGround(1), bad });
            var row = r.Pipes.Single(x => x.Name == "O2");
            Assert.Null(row.MinCover);
            Assert.Null(row.CutVolume);
            Assert.Null(row.BeddingVolume);
            Assert.Equal(1, r.TrenchPipeCount);
            Assert.Contains(r.Notes, n => n.StartsWith("1 ống chưa gán mặt tham chiếu"));
            Assert.Contains(r.Notes, n => n.StartsWith("1 ống thiếu cao độ đất"));
        }

        [Fact]
        public void KhongMangNaoCoMat_KhongGhiHaoBangKhong()
        {
            var r = Build(new[] { Pipe("O1", 110, 30) });
            Assert.DoesNotContain(WaterSchedule.SummaryRows(r), x => (x[0] as string) == "Đào hào");
        }

        [Fact]
        public void ThamSoAm_BaoLoi()
            => Assert.Throws<ArgumentException>(() => Build(i: new WaterScheduleInput { Trench = new TrenchOptions { SideSlope = -1 } }));

        [Fact]
        public void Excel_BonSheet_DocLaiDuoc()
        {
            var v = new CnPart { IsAppurtenance = true, PartType = "Valve", Name = "V1", X = 500, Y = 1200, Z = 4.5, PortDiametersMm = { 110 } };
            var r = Build(new[] { WithGround(1) }, new[] { v, Fit("Tee", "", 160, 160, 110) });
            var wb = WaterSchedule.ToWorkbook(r);
            Assert.Equal(new[] { "ỐNG", "PHỤ KIỆN", "THIẾT BỊ", "TỔNG HỢP" }, wb.Sheets.Select(s => s.Name));
            var tb = wb.Sheets[2].Rows[0];
            using (var ms = new MemoryStream())
            {
                wb.Save(ms);
                ms.Position = 0;
                using (var zip = new ZipArchive(ms))
                    foreach (var e in zip.Entries.Where(e => e.FullName.EndsWith(".xml")))
                        using (var st = e.Open()) Assert.NotNull(XDocument.Load(st).Root);
            }
            Assert.Equal(1200.0, tb.Values[5]); // X = Bắc = y bản vẽ
            Assert.Equal(500.0, tb.Values[6]);
            r.RawProperties.Add(new CnRawProperty { Name = "Material" });
            Assert.Equal(5, WaterSchedule.ToWorkbook(r).Sheets.Count);
        }

        [Fact]
        public void TenLenhHopLe() => Assert.Empty(CommandNameRules.Check("YT_CN_THONGKE"));
    }
}
