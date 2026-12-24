using System;
using System.Collections.Generic;
using System.ComponentModel;
using YFaster.Core.ThoatNuoc;

namespace YFaster.Core.CapNuoc
{
    /// <summary>Loại phụ kiện, thiết bị trên mạng cấp nước.</summary>
    public enum CnPartKind
    {
        ChuaPhanLoai = 0,
        Te = 1,
        Thap = 2,
        Cut = 3,
        Con = 4,
        NutBit = 5,
        MoiNoi = 6,
        Van = 10,
        TruCuuHoa = 11,
        DongHo = 12,
    }

    [Description("Ống cấp nước (Pressure Pipe) đọc từ Civil 3D. Cao độ là cao độ TÂM ống.")]
    public sealed class CnPipe
    {
        public string Handle { get; set; } = string.Empty;
        public string Network { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string StartNode { get; set; } = string.Empty;
        public string EndNode { get; set; } = string.Empty;
        [Description("Đường kính danh nghĩa (mm); 0 = không đọc được.")] public int DiameterMm { get; set; }
        [Description("Đường kính ngoài (m).")] public double OuterDiameter { get; set; }
        public string Material { get; set; } = string.Empty;
        [Description("Họ ống (Part Family).")] public string Family { get; set; } = string.Empty;
        [Description("Chiều dài 3D giữa tâm hai phụ kiện (m).")] public double Length3D { get; set; }
        [Description("Chiều dài bằng giữa tâm hai phụ kiện (m).")] public double Length2D { get; set; }
        public double StartX { get; set; }
        public double StartY { get; set; }
        public double StartZ { get; set; }
        public double EndX { get; set; }
        public double EndY { get; set; }
        public double EndZ { get; set; }
        [Description("Độ cong mặt bằng theo quy ước polyline (tan của 1/4 góc ở tâm); 0 = thẳng.")] public double Bulge { get; set; }
        [Description("Ống cong đứng: cao độ giữa ống là gần đúng.")] public bool VerticalCurve { get; set; }
        [Description("Mặt tham chiếu của ống; rỗng = chưa gán.")] public string ReferenceSurface { get; set; } = string.Empty;
        [Description("Độ sâu chôn nhỏ nhất do Civil 3D tính (m).")] public double? C3dMinCover { get; set; }
        [Description("Độ sâu chôn lớn nhất do Civil 3D tính (m).")] public double? C3dMaxCover { get; set; }
        [Description("Cao độ mặt tham chiếu dọc ống.")] public List<TnGroundSample> CoverGround { get; set; } = new List<TnGroundSample>();
        [Description("Cao độ mặt đất dùng tính hào dọc ống.")] public List<TnGroundSample> TrenchGround { get; set; } = new List<TnGroundSample>();
    }

    [Description("Phụ kiện (Fitting) hoặc thiết bị (Appurtenance) đọc từ Civil 3D.")]
    public sealed class CnPart
    {
        public string Handle { get; set; } = string.Empty;
        public string Network { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        [Description("true = Appurtenance (van, trụ, đồng hồ), false = Fitting.")] public bool IsAppurtenance { get; set; }
        [Description("PartType của Civil 3D.")] public string PartType { get; set; } = string.Empty;
        [Description("Họ phụ kiện (Part Family).")] public string Family { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        [Description("Đường kính danh nghĩa các cổng (mm).")] public List<int> PortDiametersMm { get; set; } = new List<int>();
        [Description("Góc cút (độ); null = không có.")] public double? AngleDeg { get; set; }
        [Description("Tọa độ bản vẽ x (Đông).")] public double X { get; set; }
        [Description("Tọa độ bản vẽ y (Bắc).")] public double Y { get; set; }
        [Description("Cao độ (m).")] public double Z { get; set; }
    }

    [Description("Loại do người dùng gán cho một họ phụ kiện/thiết bị.")]
    public sealed class CnKindRule
    {
        [Description("Khóa họ phụ kiện: \"F|PartType|họ\" (phụ kiện) hoặc \"A|PartType|họ\" (thiết bị); lấy từ trường Key của dòng chưa phân loại.")] public string Key { get; set; } = string.Empty;
        public CnPartKind Kind { get; set; }
    }

    [Description("Một thuộc tính gốc trong Part Data của Civil 3D (để đối chiếu catalog).")]
    public sealed class CnRawProperty
    {
        [Description("Ống, Phụ kiện hoặc Thiết bị.")] public string Category { get; set; } = string.Empty;
        public string Family { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    /// <summary>Phép tính hình học và đổi đơn vị cho ống áp lực.</summary>
    public static class CnMath
    {
        /// <summary>Chiều dài mặt bằng giữa hai đầu ống, kể cả ống cong (cung theo bulge).</summary>
        public static double PlanLength(CnPipe p)
        {
            double chord = Math.Sqrt(((p.EndX - p.StartX) * (p.EndX - p.StartX)) + ((p.EndY - p.StartY) * (p.EndY - p.StartY)));
            double b = Math.Abs(p.Bulge);
            if (b < 1e-9 || chord < 1e-9) return chord;
            double theta = 4 * Math.Atan(b);
            return chord * theta / (2 * Math.Sin(theta / 2));
        }

        /// <summary>Điểm mặt bằng cách đầu ống <paramref name="distance"/> m (đo dọc ống).</summary>
        public static (double X, double Y) PointAt(CnPipe p, double distance)
        {
            double L = PlanLength(p);
            if (L < 1e-9) return (p.StartX, p.StartY);
            double t = Math.Max(0, Math.Min(1, distance / L));
            double dx = p.EndX - p.StartX, dy = p.EndY - p.StartY;
            if (Math.Abs(p.Bulge) < 1e-9) return (p.StartX + (dx * t), p.StartY + (dy * t));

            // Dây cung từ đầu tới điểm: góc ở tâm t·θ, lệch so với dây cả ống một góc (1 − t)·θ/2 về phía bụng cung
            double theta = 4 * Math.Atan(p.Bulge);
            double chord = Math.Sqrt((dx * dx) + (dy * dy));
            double sub = chord * Math.Sin(t * theta / 2) / Math.Sin(theta / 2);
            double dir = Math.Atan2(dy, dx) - ((1 - t) * theta / 2);
            return (p.StartX + (sub * Math.Cos(dir)), p.StartY + (sub * Math.Sin(dir)));
        }

        /// <summary>
        /// Đường kính ra mm. Đơn vị đọc được từ Civil 3D thì đổi theo đơn vị đó; không có đơn vị thì giá trị trên 5 hiểu là mm,
        /// còn lại là mét (ống cấp nước nằm trong khoảng DN15 đến DN3000).
        /// </summary>
        public static double ToMm(double value, string? unit = null)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0) return 0;
            string u = (unit ?? string.Empty).ToLowerInvariant();
            if (u.Contains("inch")) return value * 25.4;
            if (u.Contains("milli")) return value;
            if (u.Contains("centi")) return value * 10;
            if (u.Contains("foot") || u.Contains("feet")) return value * 304.8;
            if (u.Contains("meter") || u.Contains("metre")) return value * 1000;
            return value > 5 ? value : value * 1000;
        }

        public static int RoundMm(double mm) => (int)Math.Round(mm, MidpointRounding.AwayFromZero);

        /// <summary>Góc chuyển hướng (độ) từ góc ngang và góc đứng (radian).</summary>
        public static double? CombinedAngleDeg(double? horizontal, double? vertical)
        {
            if (!horizontal.HasValue && !vertical.HasValue) return null;
            double c = Math.Cos(horizontal ?? 0) * Math.Cos(vertical ?? 0);
            double deg = Math.Acos(Math.Max(-1, Math.Min(1, c))) * 180 / Math.PI;
            return deg < 0.05 ? (double?)null : deg;
        }
    }
}
