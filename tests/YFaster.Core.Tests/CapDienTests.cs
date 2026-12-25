using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using YFaster.Core.CapDien;
using YFaster.Core.Export;
using YFaster.Core.Geometry;
using YFaster.Core.GiaoThong;
using YFaster.Core.Json;

namespace YFaster.Core.Tests
{
    public class CapDienTests
    {
        // ---------- rải cột ----------

        /// <summary>Tuyến thẳng về hướng Bắc: bên phải là hướng Đông.</summary>
        private static PoleTrack Straight(double length, double start = 0)
            => new PoleTrack("N1", start, start + length, new[] { new AlignmentSegment { StartStation = start, EndStation = start + length } }, (s, o) => new Pt2(o, s));

        /// <summary>Cung tròn R rẽ phải: tâm nằm bên phải tuyến.</summary>
        private static PoleTrack RightArc(double r, double length)
            => new PoleTrack("N2", 0, length, new[] { new AlignmentSegment { Kind = SegmentKind.Cung, StartStation = 0, EndStation = length, Radius = r } },
                (s, o) => new Pt2(r - ((r - o) * Math.Cos(s / r)), (r - o) * Math.Sin(s / r)));

        private static PoleLayoutInput Input(PoleArrangement a = PoleArrangement.BenTrai, double spacing = 30, PoleSpacingMode m = PoleSpacingMode.CoDinh)
            => new PoleLayoutInput { Arrangement = a, Spacing = spacing, Offset = 8, Mode = m };

        [Fact]
        public void Doan200mBuoc30ChiaDeu_8Cot()
        {
            var p = PolePlanner.Plan(Straight(200), null, null, null, Input(m: PoleSpacingMode.ChiaDeu));
            Assert.Equal(8, p.Spots.Count);
            Assert.Equal(28.57, p.Intervals[0].ActualSpacing, 2);
            Assert.Equal(0, p.Intervals[0].Leftover, 6);
            Assert.Equal(200, p.Spots.Last().Station, 6);
        }

        [Fact]
        public void Doan200mBuoc30CoDinh_7CotLe20()
        {
            var p = PolePlanner.Plan(Straight(200), null, null, null, Input());
            Assert.Equal(7, p.Spots.Count);
            Assert.Equal(20, p.Intervals[0].Leftover, 6);
            Assert.All(p.Spots, s => Assert.Equal(-8, s.Offset));
        }

        [Fact]
        public void DoanDungBoiSoBuocKhongMatCotCuoi()
        {
            Assert.Equal(6, PolePlanner.Plan(Straight(150), null, null, null, Input()).Spots.Count);
            // Hàng cột trên cung R58, dài đúng 90 m
            var arc = PolePlanner.Plan(RightArc(50, 90 * 50 / 58.0), null, null, null, Input());
            Assert.Equal(4, arc.Spots.Count);
        }

        [Fact]
        public void SoLe_CotPhaiGiuaHaiCotTrai()
        {
            var p = PolePlanner.Plan(Straight(200), null, null, null, Input(PoleArrangement.HaiBenSoLe));
            var l = p.Spots.Where(s => s.Side == PoleSide.Trai).Select(s => s.Station).ToList();
            var r = p.Spots.Where(s => s.Side == PoleSide.Phai).Select(s => s.Station).ToList();
            Assert.Equal(l.Count - 1, r.Count);
            for (int i = 0; i < r.Count; i++) Assert.Equal((l[i] + l[i + 1]) / 2, r[i], 6);
        }

        [Fact]
        public void BuocDoTrenHangCotKhongDoTrenTim()
        {
            var track = RightArc(50, 120);
            // Phía lưng (trái): hàng cột R58; phía bụng (phải): R42
            foreach (var (a, off) in new[] { (PoleArrangement.BenTrai, -8.0), (PoleArrangement.BenPhai, 8.0) })
            {
                var p = PolePlanner.Plan(track, null, null, null, Input(a));
                for (int i = 1; i < p.Spots.Count; i++)
                    Assert.Equal(30, PolePlanner.RowLength(track, p.Spots[i - 1].Station, p.Spots[i].Station, off), 2);
            }
            // Đặc tả: bước 30 m trên tim là 34,8 m ở phía lưng và 25,2 m ở phía bụng
            Assert.Equal(34.8, PolePlanner.RowLength(track, 0, 30, -8), 2);
            Assert.Equal(25.2, PolePlanner.RowLength(track, 0, 30, 8), 2);
        }

        [Fact]
        public void DoiXungTrongCong_KhongHangNaoVuotBuoc()
        {
            var track = RightArc(50, 120);
            var p = PolePlanner.Plan(track, null, null, null, Input(PoleArrangement.HaiBenDoiXung));
            var l = p.Spots.Where(s => s.Side == PoleSide.Trai).ToList();
            var r = p.Spots.Where(s => s.Side == PoleSide.Phai).ToList();
            Assert.Equal(l.Select(s => s.Station), r.Select(s => s.Station));
            Assert.Equal(30, PolePlanner.RowLength(track, l[0].Station, l[1].Station, -8), 2);
            Assert.True(PolePlanner.RowLength(track, r[0].Station, r[1].Station, 8) < 30);
        }

        [Fact]
        public void BuocRiengTrongDuongCong()
        {
            var track = new PoleTrack("N3", 0, 200, new[]
            {
                new AlignmentSegment { StartStation = 0, EndStation = 100 },
                new AlignmentSegment { Kind = SegmentKind.Cung, StartStation = 100, EndStation = 200, Radius = 1e6 },
            }, (s, o) => new Pt2(o, s));
            var i = Input(spacing: 50);
            i.CurveSpacing = 25;
            var st = PolePlanner.Plan(track, null, null, null, i).Spots.Select(s => Math.Round(s.Station, 3)).ToArray();
            Assert.Equal(new[] { 0.0, 50, 100, 125, 150, 175, 200 }, st);
        }

        [Fact]
        public void NutGiaoNgatDoan()
        {
            var i = Input();
            i.BreakAtJunctions = true;
            i.JunctionGap = 15;
            var p = PolePlanner.Plan(Straight(200), null, null, new[] { 100.0, 0 }, i);
            Assert.Equal(2, p.Intervals.Count);
            Assert.Equal(15, p.Intervals[0].StartStation, 6);
            Assert.Equal(85, p.Intervals[0].EndStation, 6);
            Assert.DoesNotContain(p.Spots, s => s.Station > 85.001 && s.Station < 114.999);
            i.JunctionGap = 0;
            Assert.Throws<ArgumentException>(() => PolePlanner.Plan(Straight(200), null, null, new[] { 100.0 }, i));
        }

        [Fact]
        public void HangCotBiGapThiBao()
        {
            var i = Input(PoleArrangement.BenPhai);
            i.Offset = 60; // lớn hơn R50
            Assert.NotEmpty(PolePlanner.Plan(RightArc(50, 60), null, null, null, i).Notes);
        }

        [Fact]
        public void ThamSoSaiBaoLoi()
        {
            Assert.Throws<ArgumentException>(() => PolePlanner.Plan(Straight(200), null, null, null, new PoleLayoutInput { Offset = 8 }));
            Assert.Throws<ArgumentException>(() => PolePlanner.Plan(Straight(200), 300, null, null, Input()));
            Assert.Throws<ArgumentException>(() => PolePlanner.CheckPattern("{tuyen}-{ben}"));
            Assert.Throws<ArgumentException>(() => PolePlanner.CheckPattern("{abc}{so}"));
        }

        private static PoleRow Row(double sta, PoleSide side, string name = "", string al = "N1") => new PoleRow { AlignmentName = al, Station = sta, Side = side, Name = name };

        [Fact]
        public void DanhSoTachTraiPhaiTheoLyTrinh()
        {
            var rows = new[] { Row(60, PoleSide.Trai), Row(0, PoleSide.Trai), Row(30, PoleSide.Phai), Row(10, PoleSide.Giua) };
            PolePlanner.Number(rows, "{tuyen}-{ben}{so:00}", 1, true);
            Assert.Equal(new[] { "N1-T02", "N1-T01", "N1-P01", "N1-G01" }, rows.Select(r => r.Name));
        }

        [Fact]
        public void KhongDanhSoLai_CotMoiLaySoTrong()
        {
            var rows = new[] { Row(0, PoleSide.Trai, "N1-T01"), Row(15, PoleSide.Trai), Row(30, PoleSide.Trai, "N1-T02") };
            PolePlanner.Number(rows, "{tuyen}-{ben}{so:00}", 1, false);
            Assert.Equal(new[] { "N1-T01", "N1-T03", "N1-T02" }, rows.Select(r => r.Name));
        }

        [Fact]
        public void TenTrungBaoLoi()
        {
            var rows = new[] { Row(0, PoleSide.Trai), Row(0, PoleSide.Phai) };
            Assert.Throws<ArgumentException>(() => PolePlanner.Number(rows, "C{so}", 1, true));
            Assert.Throws<ArgumentException>(() => PolePlanner.Number(new[] { Row(0, PoleSide.Trai) }, "C{so}", 1, true, new[] { "c1" }));
        }

        [Fact]
        public void CotDoiTayThayViTriMoiGanNhat()
        {
            var p = PolePlanner.Plan(Straight(200), null, null, null, Input());
            int n = PolePlanner.SkipOccupied(p, new[] { (63.0, -9.0, PoleSide.Trai, true), (95.0, -8.0, PoleSide.Trai, false), (120.0, 8.0, PoleSide.Phai, true), (150.0, -200.0, PoleSide.Trai, true), (180.0, -12.0, PoleSide.Trai, false) }, 30);
            Assert.Equal(1, n);
            Assert.DoesNotContain(p.Spots, s => Math.Abs(s.Station - 60) < 0.01);
            Assert.Contains(p.Spots, s => Math.Abs(s.Station - 90) < 0.01);
        }

        [Fact]
        public void CotNhanViTriMoiVanThayViTriChuanGanNhat()
        {
            var p = PolePlanner.Plan(Straight(200), null, null, null, Input());
            Assert.Equal(1, PolePlanner.SkipOccupied(p, new[] { (63.0, -10.0, PoleSide.Trai, true) }, 30));
            Assert.DoesNotContain(p.Spots, s => Math.Abs(s.Station - 60) < 0.01);
        }

        [Fact]
        public void ChiaDeu_DoanRatNganChiMotCot_TuyenKinBoCotCuoi()
        {
            var i = Input(m: PoleSpacingMode.ChiaDeu);
            i.BreakAtJunctions = true;
            i.JunctionGap = 15;
            var p = PolePlanner.Plan(Straight(230), null, null, new[] { 100.0, 130.2 }, i);
            Assert.Single(p.Spots, s => s.Station > 100 && s.Station < 130);
            var ring = PolePlanner.Plan(RightArc(50, 2 * Math.PI * 50), null, null, null, Input(m: PoleSpacingMode.ChiaDeu));
            Assert.Equal((int)Math.Ceiling(2 * Math.PI * 58 / 30), ring.Spots.Count);
            var cut = PolePlanner.Plan(RightArc(50, 2 * Math.PI * 50), null, null, new[] { 100.0, 200.0 }, i);
            Assert.DoesNotContain(cut.Spots, s => s.Station > 314);
            Assert.Equal(cut.Spots.Count, cut.Intervals.Sum(x => x.Count));
            var near = PolePlanner.Plan(Straight(231.5), null, null, new[] { 100.0, 131.5 }, i);
            Assert.Contains(near.Notes, n => n.Contains("1" + System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator + "5 m"));
        }

        [Fact]
        public void KhoangCachToiCotTruocRiengTungHang()
        {
            var rows = new[] { Row(0, PoleSide.Trai), Row(30, PoleSide.Trai), Row(15, PoleSide.Phai) };
            PolePlanner.FillDistances(rows, Straight(200));
            Assert.Null(rows[0].Distance);
            Assert.Equal(30, rows[1].Distance!.Value, 6);
            Assert.Null(rows[2].Distance);
        }

        [Theory]
        [InlineData("1250.5", 1250.5)]
        [InlineData("Km1+250,5", 1250.5)]
        [InlineData("0+030", 30)]
        [InlineData("-Km0+010", -10)]
        public void DocLyTrinh(string text, double expected)
        {
            Assert.True(PoleTable.TryStation(text, out var s));
            Assert.Equal(expected, s!.Value, 6);
        }

        [Fact]
        public void LyTrinhSaiHoacRong()
        {
            Assert.True(PoleTable.TryStation(" ", out var s));
            Assert.Null(s);
            foreach (string t in new[] { "abc", "Km1+", "1+1250", "+", "1.234,5" }) Assert.False(PoleTable.TryStation(t, out _), t);
        }

        // ---------- cáp ----------

        private static CablePath Path(double x0, double x1, string h = "A", string layer = "CAP", double y = 0)
            => new CablePath { Handle = h, Layer = layer, Points = { new Pt2(x0, y), new Pt2(x1, y) }, Length = Math.Abs(x1 - x0) };

        private static CableNode Pole(double x, CdKind k = CdKind.Cot, double y = 0) => new CableNode { Name = "C" + x, Kind = k, X = x, Y = y };

        private static CableInput CableIn(double k = 3, double a = 2.5, int strands = 1) => new CableInput
        {
            AllowancePercent = k, DropAtPole = a, DropAtCabinet = a,
            Layers = { new CableLayerSpec { Layer = "CAP", Spec = new CableSpec { CableType = "CXV", Section = "4x16", Strands = strands, Conduit = "HDPE 65/50" } } },
        };

        private static CableResult Calc(IEnumerable<CablePath> p, IReadOnlyList<CableNode> n, CableInput i) => CableCalculator.Build(p, n, new CablePath[0], i);

        [Fact]
        public void Cap100m2Dau_108()
        {
            var r = Calc(new[] { Path(0, 100) }, new[] { Pole(0), Pole(100) }, CableIn());
            Assert.Equal(108.0, r.TotalLength, 6);
            Assert.Equal(0, r.OpenEnds);
            Assert.Empty(r.Warnings);
        }

        [Fact]
        public void Cap120mQua5Cot_143_6()
        {
            var r = Calc(new[] { Path(0, 120) }, new[] { Pole(0), Pole(30, y: 0.2), Pole(60), Pole(90), Pole(120), Pole(45, y: 3) }, CableIn());
            Assert.Equal(143.6, r.TotalLength, 6);
            Assert.Equal(3, r.Cables[0].PassCount);
        }

        [Fact]
        public void NhieuSoiNhanCaDuPhong() => Assert.Equal(216.0, Calc(new[] { Path(0, 100) }, new[] { Pole(0), Pole(100) }, CableIn(strands: 2)).TotalLength, 6);

        [Fact]
        public void TuDungChieuDaiRieng()
        {
            var i = CableIn();
            i.DropAtCabinet = 4;
            Assert.Equal(109.5, Calc(new[] { Path(0, 100) }, new[] { Pole(0, CdKind.Tu), Pole(100) }, i).TotalLength, 6);
        }

        [Fact]
        public void DauHoKhongCongDuPhong()
        {
            var r = Calc(new[] { Path(0, 100) }, new[] { Pole(0), Pole(101) }, CableIn());
            Assert.Equal(105.5, r.TotalLength, 6);
            Assert.Equal(1, r.OpenEnds);
            Assert.Contains("hở cuối", r.Cables[0].Note);
        }

        [Fact]
        public void DinhPolylineTaiCotChiTinhMotLan()
        {
            var p = new CablePath { Handle = "A", Layer = "CAP", Length = 60, Points = { new Pt2(0, 0), new Pt2(30, 0), new Pt2(30, 30) } };
            Assert.Equal(1, Calc(new[] { p }, new[] { Pole(0), Pole(30), Pole(30, y: 30) }, CableIn()).Cables[0].PassCount);
            // Đi qua cùng một cột hai lần
            var loop = new CablePath { Handle = "B", Layer = "CAP", Length = 50, Points = { new Pt2(-10, 0), new Pt2(10, 0), new Pt2(10, 10), new Pt2(0, 10), new Pt2(0, -10) } };
            Assert.Equal(2, Calc(new[] { loop }, new[] { Pole(0) }, CableIn()).Cables[0].PassCount);
        }

        [Fact]
        public void MachVongVeCungCot()
        {
            var p = new CablePath { Handle = "A", Layer = "CAP", Length = 40, Points = { new Pt2(0, 0), new Pt2(10, 0), new Pt2(10, 10), new Pt2(0, 10), new Pt2(0, 0) } };
            var r = Calc(new[] { p }, new[] { Pole(0) }, CableIn(0, 2.5));
            Assert.Equal(45, r.TotalLength, 6);
        }

        [Fact]
        public void DinhDauVeTrungKhongTinhThua()
        {
            var p = new CablePath { Handle = "A", Layer = "CAP", Length = 100, Points = { new Pt2(0, 0), new Pt2(0, 0), new Pt2(100, 0), new Pt2(100, 0) } };
            Assert.Equal(105, Calc(new[] { p }, new[] { Pole(0), Pole(100) }, CableIn(0)).TotalLength, 6);
        }

        [Fact]
        public void CotTuSatNhauChiTinhMot_BangNhauLayTu()
        {
            var i = CableIn(0);
            i.DropAtCabinet = 10;
            var r = Calc(new[] { Path(0, 100) }, new[] { Pole(0), Pole(0, CdKind.Tu), Pole(50), Pole(50), Pole(100) }, i);
            Assert.Equal(117.5, r.TotalLength, 6);
            Assert.Contains(r.Notes, n => n.StartsWith("2 chỗ", StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(0.5, 0.8)]
        [InlineData(1, 1)]
        [InlineData(1, 1.5)]
        public void TuCanhCotLaHaiThietBi(double tolerance, double gap)
        {
            var i = CableIn(0);
            i.Tolerance = tolerance;
            Assert.Equal(110, Calc(new[] { Path(0, 100) }, new[] { Pole(50), Pole(50 + gap) }, i).TotalLength, 6);
        }

        [Fact]
        public void HaiDuongKinKhacDinhDauVanLaChongKhit()
        {
            CablePath Ring(string h, int first)
            {
                var c = new[] { new Pt2(0, 0), new Pt2(10, 0), new Pt2(10, 10), new Pt2(0, 10) };
                return new CablePath { Handle = h, Layer = "CAP", Length = 40, Points = Enumerable.Range(0, 5).Select(k => c[(first + k) % 4]).ToList() };
            }
            var r = Calc(new[] { Ring("A", 0), Ring("B", 2) }, new CableNode[0], CableIn(0));
            Assert.Single(r.Cables);
            Assert.Single(r.Excluded);
            Assert.Equal(0, r.OpenEnds);
        }

        [Fact]
        public void ChongKhitVaChuaGanKhongCongVaoTong()
        {
            var i = CableIn();
            var other = Path(0, 100, "D");
            other.Spec = new CableSpec { CableType = "CV", Section = "2x2.5" };
            var r = Calc(new[] { Path(0, 100), Path(100, 0, "B"), Path(0, 50, "C", "KHAC"), other }, new[] { Pole(0), Pole(100) }, i);
            Assert.Equal(new[] { "A", "D" }, r.Cables.Select(c => c.Handle));
            Assert.Equal(new[] { "B", "C" }, r.Excluded.Select(c => c.Handle));
            Assert.Equal(2, r.CableSummary.Count);
            Assert.Equal(216.0, r.TotalLength, 6);
            Assert.Contains(r.Notes, n => n.Contains("khác loại"));
        }

        [Fact]
        public void LoaiGanRiengUuTienHonLayer()
        {
            var p = Path(0, 10);
            p.Spec = new CableSpec { CableType = "RIENG", Section = "1x1" };
            Assert.Equal("RIENG", Calc(new[] { p }, new CableNode[0], CableIn()).CableSummary.Single().Name);
        }

        [Fact]
        public void DuPhongBang0ThiCanhBao()
        {
            var r = Calc(new[] { Path(0, 100) }, new[] { Pole(0), Pole(100) }, CableIn(0, 0));
            Assert.Equal(100, r.TotalLength, 6);
            Assert.Contains(r.Warnings, w => w.StartsWith("Chưa tính dự phòng", StringComparison.Ordinal) && !w.Contains("tủ"));
            Assert.Equal(3, CableCalculator.ZeroAllowances(new CableInput(), true, true).Count);
        }

        [Fact]
        public void HaoLayTuLayerRieng()
        {
            var r = CableCalculator.Build(new[] { Path(0, 100), Path(0, 100, "B", y: 0.3) }, new CableNode[0], new[] { Path(0, 100, "H", "HAO"), Path(0, 100, "H2", "HAO") }, CableIn());
            Assert.Equal(100, r.TotalTrench, 6);
            Assert.Equal(200, r.ConduitSummary.Single().Length, 6);
        }

        // ---------- khai báo, thống kê ----------

        private static CdDevice PoleDevice(int lamps = 1) => new CdDevice
        {
            BlockName = "COT8M", Kind = CdKind.Cot, TypeName = "Cột thép 8 m", LampCount = lamps, LampType = "LED", LampPowerW = 100, Foundation = "M16x240", Grounding = "RC-1",
        };

        private static List<CdBlock> Blocks(string name, int n)
            => Enumerable.Range(0, n).Select(i => new CdBlock { BlockName = name, Name = "C" + (i + 1), X = i * 30, Handle = name + i }).ToList();

        [Fact]
        public void HaiMuoiCot_20Mong20Den2kW()
        {
            var r = DeviceSchedule.Build(Blocks("cot8m", 20), DeviceCatalog.Index(new[] { PoleDevice() }));
            int Count(string g) => r.Summary.Where(s => s.Group == g).Sum(s => s.Count);
            Assert.Equal(20, Count("Móng"));
            Assert.Equal(20, Count("Đèn"));
            Assert.Equal(20, Count("Tiếp địa"));
            Assert.Equal(2.0, r.TotalPowerKw, 9);
            Assert.Equal("C2", r.Devices[1].Name); // C2 trước C10
        }

        [Fact]
        public void BlockLaVaoNhomChuaKhaiBao_BoQuaThiKhong()
        {
            var cat = DeviceCatalog.Index(new[] { PoleDevice(), new CdDevice { BlockName = "KHUNG", Kind = CdKind.BoQua } });
            var r = DeviceSchedule.Build(Blocks("COT8M", 2).Concat(Blocks("LA", 3)).Concat(Blocks("KHUNG", 1)), cat);
            Assert.Equal(2, r.Devices.Count);
            Assert.Equal("LA", r.Undeclared.Single().TypeName);
            Assert.Equal(3, r.Undeclared.Single().Count);
        }

        [Fact]
        public void DenVeRiengSatCotCoDenThiNhacTinhTrung()
        {
            var lamp = new CdDevice { BlockName = "DEN", Kind = CdKind.Den, LampPowerW = 50 };
            var blocks = Blocks("COT8M", 1).Concat(Blocks("DEN", 1)).ToList();
            Assert.Contains(DeviceSchedule.Build(blocks, DeviceCatalog.Index(new[] { PoleDevice(), lamp })).Notes, n => n.Contains("tính trùng"));
            var r = DeviceSchedule.Build(blocks, DeviceCatalog.Index(new[] { PoleDevice(0), lamp }));
            Assert.DoesNotContain(r.Notes, n => n.Contains("tính trùng"));
            Assert.Equal(0.05, r.TotalPowerKw, 9);
        }

        [Fact]
        public void KhaiBaoXuatRoiNhapLaiKhongDoi()
        {
            var ms = new MemoryStream();
            DeviceCatalog.ToWorkbook(new[] { PoleDevice(2), new CdDevice { BlockName = "TU", Kind = CdKind.Tu, LampPowerW = 0.5 } }).Save(ms);
            ms.Position = 0;
            var errors = new List<string>();
            var back = DeviceCatalog.Parse(XlsxReader.ReadSheet(ms), errors);
            Assert.Empty(errors);
            Assert.Equal(JsonDto.Serialize(new Box { Items = { PoleDevice(2) } }), JsonDto.Serialize(new Box { Items = { back[0] } }));
            Assert.Equal(CdKind.Tu, back[1].Kind);
            Assert.Equal(0.5, back[1].LampPowerW);
        }

        public sealed class Box { public List<CdDevice> Items { get; set; } = new List<CdDevice>(); }

        [Fact]
        public void KhaiBaoDongSaiBiBoVaBao()
        {
            var errors = new List<string>();
            var rows = new List<List<string>>
            {
                new List<string> { "Nhóm", "Tên block", "Số đèn" },
                new List<string> { "cột", "A", "1,5" },
                new List<string> { "Xe", "B", "1" },
                new List<string> { "Đèn", "C", "2" },
            };
            var list = DeviceCatalog.Parse(rows, errors);
            Assert.Equal("C", list.Single().BlockName);
            Assert.Equal(2, errors.Count);
            Assert.Throws<ArgumentException>(() => DeviceCatalog.Parse(new List<List<string>> { new List<string> { "X" } }, errors));
        }

        [Fact]
        public void WorkbookGhiDuoc()
        {
            var r = DeviceSchedule.Build(Blocks("COT8M", 2).Concat(Blocks("LA", 1)), DeviceCatalog.Index(new[] { PoleDevice() }));
            r.Cables = Calc(new[] { Path(0, 100), Path(0, 100, "B") }, new[] { Pole(0) }, CableIn());
            var wb = DeviceSchedule.ToWorkbook(r);
            Assert.Equal(new[] { "THIẾT BỊ", "TỔNG HỢP", "CÁP", "TỔNG HỢP CÁP", "CÁP KHÔNG CỘNG" }, wb.Sheets.Select(s => s.Name));
            wb.Save(new MemoryStream());
            var p = new PoleLayoutResult { Poles = { Row(10, PoleSide.Trai, "N1-T01") }, Intervals = { new PoleInterval { AlignmentName = "N1", EndStation = 200 } } };
            Assert.Equal(2, PoleTable.ToWorkbook(p).Sheets.Count);
        }

        [Theory]
        [InlineData("YT_CD_COT")]
        [InlineData("YT_CD_CAP")]
        [InlineData("YT_CD_GANCAP")]
        [InlineData("YT_CD_THONGKE")]
        public void TenLenhHopLe(string name) => Assert.Empty(CommandNameRules.Check(name));
    }
}
