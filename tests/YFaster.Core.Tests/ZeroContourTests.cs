using System;
using System.Linq;
using Xunit;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;

namespace YFaster.Core.Tests
{
    public class ZeroContourTests
    {
        private static Pt2[] Rect(double x0, double y0, double x1, double y1)
            => new[] { new Pt2(x0, y0), new Pt2(x1, y0), new Pt2(x1, y1), new Pt2(x0, y1) };

        [Fact]
        public void PlaneSurfaces_GiveOneStraightLineAcrossLot()
        {
            // h = x − 10.3: đường h = 0 là x = 10.3, cắt ngang lô 30 × 20
            var r = ZeroContour.Trace(Rect(0, 0, 30, 20), 5, 0, 0, (x, y) => 0.0, (x, y) => x - 10.3);
            var line = Assert.Single(r.Lines);
            Assert.Equal(2, line.Count);
            Assert.All(line, p => Assert.Equal(10.3, p.X, 9));
            Assert.Equal(20, r.TotalLength, 9);
            Assert.Equal(0, r.MissingNodes);
        }

        [Fact]
        public void Bowl_GivesClosedLoopNearCircle()
        {
            // h = r² − 64 tâm (20,20): vòng kín bán kính ≈ 8
            var r = ZeroContour.Trace(Rect(0, 0, 40, 40), 1, 0, 0, (x, y) => 0.0,
                (x, y) => ((x - 20) * (x - 20)) + ((y - 20) * (y - 20)) - 64);
            var loop = Assert.Single(r.Lines);
            Assert.True(Math.Abs(loop[0].X - loop[loop.Count - 1].X) < 1e-6 && Math.Abs(loop[0].Y - loop[loop.Count - 1].Y) < 1e-6);
            Assert.InRange(r.TotalLength, 2 * Math.PI * 8 * 0.98, 2 * Math.PI * 8 * 1.01);
            Assert.All(loop, p => Assert.InRange(Math.Sqrt(((p.X - 20) * (p.X - 20)) + ((p.Y - 20) * (p.Y - 20))), 7.9, 8.1));
        }

        [Fact]
        public void ConcaveLot_LineSplitByNotch()
        {
            // Lô chữ U (khe giữa x 10..20, y 10..30): đường y = 15 bị khe cắt thành 2 đoạn
            var u = new[] { new Pt2(0, 0), new Pt2(30, 0), new Pt2(30, 30), new Pt2(20, 30), new Pt2(20, 10), new Pt2(10, 10), new Pt2(10, 30), new Pt2(0, 30) };
            var r = ZeroContour.Trace(u, 2.5, 0, 0, (x, y) => 0.0, (x, y) => y - 15);
            Assert.Equal(2, r.Lines.Count);
            Assert.Equal(20, r.TotalLength, 6);
        }

        [Fact]
        public void DesignOutsideSurface_TrianglesSkipped()
        {
            var r = ZeroContour.Trace(Rect(0, 0, 30, 20), 5, 0, 0, (x, y) => 0.0, (x, y) => y > 10.1 ? (double?)null : x - 10.3);
            Assert.True(r.MissingNodes > 0);
            Assert.All(r.Lines.SelectMany(l => l), p => Assert.True(p.Y <= 10 + 1e-9));
        }
    
        [Fact]
        public void ZeroRidgeOnGridLine_NotLost()
        {
            // h = −|x − 10|: chỉ đường x = 10 có h = 0 (trùng đường lưới), hai bên đều đào
            var r = ZeroContour.Trace(Rect(0, 0, 30, 20), 5, 0, 0, (x, y) => 0.0, (x, y) => -Math.Abs(x - 10));
            var line = Assert.Single(r.Lines);
            Assert.Equal(20, r.TotalLength, 6);
            Assert.All(line, p => Assert.Equal(10, p.X, 9));
        }

        [Fact]
        public void FineCellSelection_MatchesForLargeCoordinates()
        {
            // Tọa độ lớn (VN2000) và ranh nhiều đỉnh: kết quả bằng khi dịch về gốc
            var circle = Enumerable.Range(0, 200).Select(k => new Pt2(500000 + (30 * Math.Cos(k * Math.PI / 100)), 1200000 + (30 * Math.Sin(k * Math.PI / 100)))).ToArray();
            var r = ZeroContour.Trace(circle, 2.5, 500000, 1200000, (x, y) => 0.0, (x, y) => (x - 500000) - 3.3);
            Assert.Single(r.Lines);
            Assert.Equal(2 * Math.Sqrt((30 * 30) - (3.3 * 3.3)), r.TotalLength, 1);
        }
    }
}
