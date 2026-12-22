using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace YFaster.Core.SanNen
{
    /// <summary>Đại lượng cần tìm khi cân bằng đào đắp.</summary>
    public enum BalanceMode
    {
        /// <summary>Cốt san phẳng Z của lô (mặt thiết kế phẳng).</summary>
        CotSanPhang = 0,
        /// <summary>Độ nâng (+) / hạ (−) đều mặt thiết kế hiện có.</summary>
        NangMatTK = 1,
    }

    [Description("Tham số YT_SN_CANBANG: tìm cốt san phẳng hoặc độ nâng mặt TK để đất đào dùng lại vừa đủ đắp.")]
    public sealed class BalanceInput
    {
        [Description("Tên lô. Rỗng = mọi lô.")] public List<string> LotNames { get; set; } = new List<string>();
        [Description("CotSanPhang = tìm cốt san phẳng; NangMatTK = tìm độ nâng/hạ đều mặt thiết kế hiện có.")] public BalanceMode Mode { get; set; } = BalanceMode.CotSanPhang;
        [Description("true = một giá trị chung cho mọi lô đã chọn (cân bằng tổng); false = từng lô cân bằng riêng.")] public bool Joint { get; set; }
        [Description("Hệ số dùng lại đất đào: đất đào dùng được để đắp = V đào × hệ số. Người dùng nhập theo hồ sơ địa chất. Mặc định 1.")]
        public double ReuseFactor { get; set; } = 1;
        [Description("Hệ số đầm nén: đất cần cho đắp = V đắp × hệ số. Người dùng nhập theo yêu cầu đầm nén. Mặc định 1.")]
        public double CompactionFactor { get; set; } = 1;
        [Description("Sai số dừng tìm (m). Mặc định 0,001.")] public double Tolerance { get; set; } = 0.001;
        [Description("Chỉ với CotSanPhang: lưu cốt tìm được làm cốt san phẳng của lô (thay mặt thiết kế của lô).")] public bool Apply { get; set; }
        [Description("Chỉ lưu, không tìm lại: tên lô → cốt san phẳng (m) lấy từ lần chạy trước. Khác rỗng thì bỏ qua các trường tìm.")]
        public Dictionary<string, double> ApplyElevations { get; set; } = new Dictionary<string, double>();
    }

    [Description("Kết quả cân bằng của một lô (hoặc nhóm lô khi Joint).")]
    public sealed class BalanceLotResult
    {
        [Description("Tên lô (các lô, cách nhau dấu phẩy, khi Joint).")] public string Name { get; set; } = string.Empty;
        [Description("Các lô của kết quả này.")] public List<string> LotNames { get; set; } = new List<string>();
        [Description("Cốt san phẳng (CotSanPhang) hoặc độ nâng mặt TK (NangMatTK), m.")] public double Value { get; set; }
        [Description("Khối lượng đắp tại giá trị tìm được (m³).")] public double Fill { get; set; }
        [Description("Khối lượng đào tại giá trị tìm được (m³).")] public double Cut { get; set; }
        [Description("Đất cần cho đắp − đất đào dùng lại (m³), ≈ 0 khi cân bằng.")] public double Residual { get; set; }
        [Description("Số lần tính.")] public int Iterations { get; set; }
        [Description("Tìm được trong sai số.")] public bool Converged { get; set; }
    }

    [Description("Kết quả YT_SN_CANBANG.")]
    public sealed class BalanceResult
    {
        public BalanceMode Mode { get; set; }
        public List<BalanceLotResult> Lots { get; set; } = new List<BalanceLotResult>();
        [Description("Đã lưu cốt san phẳng vào lô.")] public bool Applied { get; set; }
        public List<string> Notes { get; set; } = new List<string>();
    }

    /// <summary>
    /// Tìm giá trị x (cốt san hoặc độ nâng) để Đắp(x) × kĐầm = Đào(x) × kDùngLại. Đắp tăng, đào giảm khi x tăng
    /// nên hàm lệch đơn điệu tăng: chia đôi khoảng, tự nới khoảng nếu chưa đổi dấu.
    /// </summary>
    public static class EarthBalance
    {
        public static BalanceLotResult Solve(Func<double, (double Fill, double Cut)> volumes, double lo, double hi,
                                             double reuse, double compaction, double tolerance = 0.001, int maxIterations = 80)
        {
            if (volumes == null) throw new ArgumentNullException(nameof(volumes));
            if (!(reuse > 0) || !(compaction > 0)) throw new ArgumentException("Hệ số dùng lại và hệ số đầm nén phải > 0.");
            if (!(tolerance > 0)) tolerance = 0.001;
            if (hi < lo) { var t = lo; lo = hi; hi = t; }
            if (hi - lo < tolerance) hi = lo + 1;
            int it = 0;
            double F(double x, out (double Fill, double Cut) v)
            {
                it++;
                v = volumes(x);
                return v.Fill * compaction - v.Cut * reuse;
            }
            double flo = F(lo, out var vlo), fhi = F(hi, out var vhi);
            // Không có diện tích tính được: đắp = đào = 0 ở mọi giá trị, không có nghiệm
            if (vlo.Fill + vlo.Cut < 1e-9 && vhi.Fill + vhi.Cut < 1e-9)
                return new BalanceLotResult { Value = lo, Iterations = it, Converged = false };
            // Nới khoảng (gấp đôi bề rộng về phía thiếu) cho tới khi hai đầu trái dấu
            for (int k = 0; k < 20 && flo > 0; k++) { double w = hi - lo; hi = lo; fhi = flo; vhi = vlo; lo -= w * 2; flo = F(lo, out vlo); }
            for (int k = 0; k < 20 && fhi < 0; k++) { double w = hi - lo; lo = hi; flo = fhi; vlo = vhi; hi += w * 2; fhi = F(hi, out vhi); }
            if (flo > 0 || fhi < 0)
                return new BalanceLotResult { Value = flo > 0 ? lo : hi, Fill = (flo > 0 ? vlo : vhi).Fill, Cut = (flo > 0 ? vlo : vhi).Cut,
                                              Residual = flo > 0 ? flo : fhi, Iterations = it, Converged = false };
            double x = lo, fx = flo;
            var vx = vlo;
            while (hi - lo > tolerance && it < maxIterations)
            {
                x = 0.5 * (lo + hi);
                fx = F(x, out vx);
                if (fx == 0) { lo = hi = x; break; }
                if (fx < 0) lo = x; else hi = x;
            }
            x = 0.5 * (lo + hi);
            fx = F(x, out vx);
            return new BalanceLotResult { Value = x, Fill = vx.Fill, Cut = vx.Cut, Residual = fx, Iterations = it, Converged = hi - lo <= tolerance * 1.0000001 };
        }

        /// <summary>Khoảng tìm ban đầu từ cao độ tự nhiên (CotSanPhang) hoặc chênh cao (NangMatTK) tại các nút của lần tính đầu.</summary>
        public static (double Lo, double Hi) InitialBracket(IEnumerable<GridVolumeResult> lots, BalanceMode mode)
        {
            var vals = new List<double>();
            foreach (var l in lots)
                foreach (var n in l.Nodes)
                {
                    if (mode == BalanceMode.CotSanPhang) { if (n.ExistingZ.HasValue) vals.Add(n.ExistingZ.Value); }
                    else if (n.Height.HasValue) vals.Add(-n.Height.Value);
                }
            if (vals.Count == 0) return mode == BalanceMode.CotSanPhang ? (0, 100) : (-10, 10);
            return (vals.Min() - 1, vals.Max() + 1);
        }
    }
}

namespace YFaster.Core.SanNen
{
    [Description("Tham số YT_SN_BIENMAT: vẽ biên ngoài của mặt (mặc định mặt thiết kế chung) thành polyline 2D, tùy chọn tạo lô theo biên này.")]
    public sealed class SurfaceBorderInput
    {
        [Description("Tên mặt. Bỏ trống = mặt thiết kế chung.")] public string? SurfaceName { get; set; }
        [Description("Tên lô cần tạo từ biên lớn nhất. Bỏ trống = chỉ vẽ biên.")] public string? LotName { get; set; }
    }

    [Description("Kết quả YT_SN_BIENMAT.")]
    public sealed class SurfaceBorderResult
    {
        [Description("Handle các polyline biên đã vẽ (lớn nhất trước).")] public List<string> Handles { get; set; } = new List<string>();
        [Description("Diện tích từng biên (m²).")] public List<double> Areas { get; set; } = new List<double>();
        [Description("Tên lô đã tạo (nếu có).")] public string? LotName { get; set; }
    }
}
