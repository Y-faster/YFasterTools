using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;

namespace YFaster.Core.Tests
{
    public class SanNenPhaseCTests
    {
        private static List<Pt2> Square(double w) => new List<Pt2> { new Pt2(0, 0), new Pt2(w, 0), new Pt2(w, w), new Pt2(0, w) };

        private static SanNenSite Site(double cell = 10) => new SanNenSite { CellSize = cell, MergeBelowPercent = null };

        [Fact]
        public void Strip_LowersExisting_AndReportsVolume()
        {
            var lot = new LotGeometry(new SanNenLot { Name = "A" }, Square(20), (x, y) => 11.0) { StripDepth = 0.3, MuckDepth = 0.2 };
            var r = MultiLotCalculator.Compute(Site(), new[] { lot }, (x, y) => 10.0);
            var l = r.Lots[0];
            Assert.Equal(400 * 1.5, l.TotalFill, 6);
            Assert.Equal(0, l.TotalCut, 6);
            Assert.Equal(400 * 0.3, l.StripVolume, 6);
            Assert.Equal(400 * 0.2, l.MuckVolume, 6);
            Assert.Equal(120, r.TotalStrip, 6);
            var t = MultiLotCalculator.LotSummaryTable(r);
            Assert.Contains("KL BÓC HỮU CƠ (M3)", t.Headers);
            Assert.Contains("KL VÉT BÙN (M3)", t.Headers);
            Assert.Equal("120.00", t.Rows[0][6]);
        }

        [Fact]
        public void NoStrip_TableKeepsUnitTemplate()
        {
            var lot = new LotGeometry(new SanNenLot { Name = "A" }, Square(20), (x, y) => 11.0);
            var t = MultiLotCalculator.LotSummaryTable(MultiLotCalculator.Compute(Site(), new[] { lot }, (x, y) => 10.0));
            Assert.Equal(6, t.Headers.Count);
        }

        [Fact]
        public void Strip_CutCellCanTurnToFill()
        {
            // TN 10.2, TK 10.0: đào 0.2; bóc 0.5 → mặt sau bóc 9.7, thành đắp 0.3
            var lot = new LotGeometry(new SanNenLot { Name = "A" }, Square(10), (x, y) => 10.0) { StripDepth = 0.5 };
            var l = MultiLotCalculator.Compute(Site(), new[] { lot }, (x, y) => 10.2).Lots[0];
            Assert.Equal(0, l.TotalCut, 6);
            Assert.Equal(30, l.TotalFill, 6);
        }

        [Theory]
        [InlineData(1.0, 1.0)]
        [InlineData(1.0, 1.2)]
        [InlineData(0.9, 1.15)]
        public void Balance_FlatElevation_PlaneExisting(double reuse, double compaction)
        {
            // TN nghiêng z = x/10 trên ô 20×20 (0..2 m). Cốt san Z: đắp = Z²·10, đào = (2−Z)²·10 (m³)
            ElevationSampler ex = (x, y) => x / 10.0;
            (double, double) Vol(double z)
            {
                var lot = new LotGeometry(new SanNenLot { Name = "A" }, Square(20), (x, y) => z);
                var r = MultiLotCalculator.Compute(Site(), new[] { lot }, ex);
                return (r.TotalFill, r.TotalCut);
            }
            var first = MultiLotCalculator.Compute(Site(), new[] { new LotGeometry(new SanNenLot { Name = "A" }, Square(20), (x, y) => 0.0) }, ex);
            var (lo, hi) = EarthBalance.InitialBracket(first.Lots, BalanceMode.CotSanPhang);
            var b = EarthBalance.Solve(Vol, lo, hi, reuse, compaction, 1e-4);
            Assert.True(b.Converged);
            double expected = 2 * Math.Sqrt(reuse) / (Math.Sqrt(compaction) + Math.Sqrt(reuse)); // Z²·k = (2−Z)²·r
            Assert.Equal(expected, b.Value, 3);
            Assert.True(Math.Abs(b.Fill * compaction - b.Cut * reuse) < 0.05);
        }

        [Fact]
        public void Balance_ExpandsBracket()
        {
            // Hàm tuyến tính: đắp = max(0, x−50)·100, đào = max(0, 50−x)·100 → nghiệm 50 nằm ngoài khoảng ban đầu [0, 1]
            var b = EarthBalance.Solve(x => (Math.Max(0, x - 50) * 100, Math.Max(0, 50 - x) * 100), 0, 1, 1, 1, 1e-4);
            Assert.True(b.Converged);
            Assert.Equal(50, b.Value, 3);
        }

        [Fact]
        public void Balance_InvalidFactors_Throw()
            => Assert.Throws<ArgumentException>(() => EarthBalance.Solve(x => (x, -x), 0, 1, 0, 1));

        [Fact]
        public void CrossCheckTable_PercentAgainstCivil()
        {
            var lot = new LotGeometry(new SanNenLot { Name = "A" }, Square(20), (x, y) => 11.0);
            var r = MultiLotCalculator.Compute(Site(), new[] { lot }, (x, y) => 10.0);
            Assert.Null(MultiLotCalculator.CrossCheckTable(r));
            r.Lots[0].CheckFill = 380;
            r.Lots[0].CheckCut = 0;
            var t = MultiLotCalculator.CrossCheckTable(r)!;
            Assert.Equal("5.26", t.Rows[0][3]);
            Assert.Equal("-", t.Rows[0][6]);
            var wb = MultiLotCalculator.ToWorkbook(r);
            Assert.NotNull(wb);
        }
    }
}

namespace YFaster.Core.Tests
{
    public class HeightColorMapTests
    {
        [Theory]
        [InlineData(2.3, 5, 0.5)]
        [InlineData(0.9, 5, 0.2)]
        [InlineData(12, 5, 2.5)]
        [InlineData(0, 5, 0.5)]
        public void AutoStep_RoundValues(double max, int n, double step) => Assert.Equal(step, HeightColorMap.AutoStep(max, n), 9);

        [Theory]
        [InlineData(0.0, -1)]
        [InlineData(0.49, 1)]
        [InlineData(0.5, 2)]
        [InlineData(-0.1, -1)]
        [InlineData(-7, -5)]
        [InlineData(9, 5)]
        public void Classify_Bins(double h, int k) => Assert.Equal(k, HeightColorMap.Classify(h, 0.5, 5));

        [Fact]
        public void Legend_CutThenFill_DistinctColors()
        {
            var l = HeightColorMap.Legend(0.5, 5);
            Assert.Equal(10, l.Count);
            Assert.Equal(-5, l[0].Index);
            Assert.Equal("Đắp 0–0.5 m", l[5].Label);
            Assert.Equal("Đắp ≥ 2 m", l[9].Label);
            Assert.Equal(10, l.Select(c => c.Color).Distinct().Count());
            Assert.Equal(2, HeightColorMap.Legend(1, 2).Select(c => c.Color).Where(c => c < 100).Distinct().Count());
        }

        [Fact]
        public void Balance_NoArea_NotConverged()
        {
            var b = EarthBalance.Solve(x => (0, 0), 0, 1, 1, 1, 0.001);
            Assert.False(b.Converged);
        }

        [Fact]
        public void ColorMap_ZeroHeight_IsLightestCut()
        {
            Assert.Equal(-1, HeightColorMap.Classify(0, 0.5, 5));
        }

        [Fact]
        public void ZeroDesignVertex_IsFlagged()
        {
            var r = new GridVolumeResult();
            for (int k = 0; k < 3; k++)
            {
                var c = new GridCell { Name = "H1:C" + (k + 1) };
                for (int v = 0; v < 4; v++) c.Vertices.Add(new CellVertex { ExistingZ = 20, DesignZ = (k == 1 && v == 0) ? 0 : 19.5 });
                r.Cells.Add(c);
            }
            Assert.Equal(new[] { "H1:C2" }, MultiLotCalculator.ZeroElevationCells(r));
        }
    }
}
