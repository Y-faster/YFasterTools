using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.CadTools;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Core.CapDien;
using YFaster.Core.Geometry;
using YFaster.Core.Services;

namespace YFaster.AutoCAD.CapDien
{
    /// <summary>Tuyến và lý trình của một điểm trên bản vẽ.</summary>
    public sealed class RoutePosition
    {
        public string AlignmentName { get; set; } = string.Empty;
        public double Station { get; set; }
    }

    /// <summary>
    /// Tra tuyến gần nhất. AutoCAD thuần không có Alignment nên <see cref="Factory"/> = null; YFaster.Civil3D gán khi được nạp.
    /// </summary>
    public static class CdRoutes
    {
        /// <summary>(ngữ cảnh, khoảng cách lớn nhất tới tim) → hàm tra (x, y) → tuyến, lý trình; null nếu không có tuyến đủ gần.</summary>
        public static Func<AcadServiceContext, double, Func<double, double, RoutePosition?>?>? Factory { get; set; }
    }

    /// <summary>Đọc block thiết bị và đường cáp từ Model Space.</summary>
    public static class CdReader
    {
        /// <summary>Thẻ thuộc tính chứa tên cột, tên thiết bị, theo thứ tự ưu tiên.</summary>
        public static readonly string[] NameTags =
            { "TENCOT", "TEN_COT", "SOCOT", "SO_COT", "TENTU", "TEN_TU", "TENDEN", "TEN_DEN", "TENTHIETBI", "TEN_THIET_BI", "SOHIEU", "SO_HIEU", "TEN", "NAME" };

        public const string RouteTag = "TUYEN", StationTag = "LYTRINH";

        private const string CurveTypes = "|LINE|ARC|LWPOLYLINE|POLYLINE|SPLINE|ELLIPSE|";

        /// <summary>Bộ lọc loại đường cho lệnh chọn trên bản vẽ.</summary>
        public const string CurveFilter = "LINE,ARC,LWPOLYLINE,POLYLINE,SPLINE,ELLIPSE";

        public static AcadServiceContext Require(ServiceContext context, string command)
            => context as AcadServiceContext ?? throw new ServiceException(command + " cần chạy trong AutoCAD.");

        /// <summary>Đối tượng theo handle, hoặc mọi đối tượng Model Space khi danh sách rỗng.</summary>
        public static List<ObjectId> Ids(AcadServiceContext ctx, IEnumerable<string>? handles)
        {
            var hs = handles?.Where(h => !string.IsNullOrWhiteSpace(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (hs != null && hs.Count > 0) return hs.Select(h => DrawingHelpers.FromHandle(ctx.Database, h, "đối tượng")).ToList();
            var bt = (BlockTable)ctx.Transaction.GetObject(ctx.Database.BlockTableId, OpenMode.ForRead);
            var ms = (BlockTableRecord)ctx.Transaction.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            return ms.Cast<ObjectId>().ToList();
        }

        private static IEnumerable<(BlockReference Ref, BlockTableRecord Def)> References(AcadServiceContext ctx, IEnumerable<ObjectId> ids)
        {
            foreach (var id in ids)
            {
                if (id.ObjectClass.DxfName != "INSERT" || !(ctx.Transaction.GetObject(id, OpenMode.ForRead) is BlockReference br)) continue;
                var def = CadBlockReader.EffectiveDefinition(ctx.Transaction, br);
                if (CadBlockReader.IsCountable(def, false)) yield return (br, def);
            }
        }

        /// <summary>Tên block có trong Model Space kèm số lượng (bỏ XREF, block ẩn danh).</summary>
        public static Dictionary<string, int> BlockCounts(AcadServiceContext ctx)
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var (_, def) in References(ctx, Ids(ctx, null)))
            {
                d.TryGetValue(def.Name, out int n);
                d[def.Name] = n + 1;
            }
            return d;
        }

        /// <summary>Block thiết bị. Cột do YT_CD_COT rải lấy tuyến, lý trình đã ghi; block khác tra tuyến gần nhất qua <paramref name="locate"/>.</summary>
        public static List<CdBlock> Blocks(AcadServiceContext ctx, IEnumerable<string>? handles, IReadOnlyDictionary<string, CdDevice> catalog,
                                           Func<double, double, RoutePosition?>? locate)
        {
            var list = new List<CdBlock>();
            foreach (var (br, def) in References(ctx, Ids(ctx, handles)))
            {
                var b = new CdBlock { Handle = br.Handle.ToString(), BlockName = def.Name, Layer = br.Layer, X = br.Position.X, Y = br.Position.Y };
                list.Add(b);
                if (!catalog.TryGetValue(def.Name, out var dev) || dev.Kind == CdKind.BoQua) continue; // chỉ đếm theo tên, không cần đọc thêm
                b.Name = NameOf(ctx.Transaction, br);
                var tag = CdXData.ReadPole(br);
                if (tag != null && !IsMoved(br, tag))
                {
                    b.AlignmentName = tag.AlignmentName;
                    b.Station = tag.Station;
                    continue;
                }
                var at = locate?.Invoke(b.X, b.Y);
                if (at != null) { b.AlignmentName = at.AlignmentName; b.Station = at.Station; }
                if (tag != null) b.Note = "Cột đã dời tay" + (at == null ? ", chưa có lý trình mới" : string.Empty);
            }
            return list;
        }

        /// <summary>Người dùng đã dời cột sau lần lệnh đặt gần nhất.</summary>
        public static bool IsMoved(BlockReference br, PoleTag t)
            => Math.Abs(br.Position.X - t.X) > 0.01 || Math.Abs(br.Position.Y - t.Y) > 0.01;

        /// <summary>Tên thiết bị: thuộc tính theo <see cref="NameTags"/>, không có thì tên YT_CD_COT đã ghi.</summary>
        public static string NameOf(Transaction tr, BlockReference br)
        {
            var atts = CadBlockReader.ReadAttributes(tr, br);
            foreach (string t in NameTags)
            {
                string? v = atts.Where(a => string.Equals(a.Tag, t, StringComparison.OrdinalIgnoreCase)).Select(a => a.Value).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
                if (v != null) return v.Trim();
            }
            return CdXData.ReadPole(br)?.PoleName ?? string.Empty;
        }

        /// <summary>Cột và tủ trong Model Space: block đã khai báo, hoặc cột do YT_CD_COT rải dù chưa khai báo.</summary>
        public static List<CableNode> Nodes(AcadServiceContext ctx, IReadOnlyDictionary<string, CdDevice> catalog)
        {
            var list = new List<CableNode>();
            foreach (var (br, def) in References(ctx, Ids(ctx, null)))
            {
                CdKind kind = catalog.TryGetValue(def.Name, out var d) ? d.Kind : CdXData.ReadPole(br) != null ? CdKind.Cot : CdKind.ChuaKhaiBao;
                if (kind != CdKind.Cot && kind != CdKind.Tu) continue;
                list.Add(new CableNode { Kind = kind, Name = NameOf(ctx.Transaction, br), X = br.Position.X, Y = br.Position.Y });
            }
            return list;
        }

        /// <summary>Các đường trong danh sách, kèm loại cáp gán riêng.</summary>
        public static List<CablePath> Paths(AcadServiceContext ctx, IEnumerable<ObjectId> ids, ref int failed)
        {
            var list = new List<CablePath>();
            foreach (var id in ids)
            {
                if (CurveTypes.IndexOf("|" + id.ObjectClass.DxfName + "|", StringComparison.Ordinal) < 0) continue;
                if (!(ctx.Transaction.GetObject(id, OpenMode.ForRead) is Curve c)) continue;
                try
                {
                    list.Add(new CablePath
                    {
                        Handle = c.Handle.ToString(), Layer = c.Layer, Points = Flatten(c), Spec = CdXData.ReadCable(c),
                        Length = c.GetDistanceAtParameter(c.EndParam) - c.GetDistanceAtParameter(c.StartParam),
                    });
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    failed++; // hình học suy biến (đường có mọi đỉnh trùng nhau...)
                }
            }
            return list;
        }

        /// <summary>Đường thành chuỗi điểm mặt bằng: giữ mọi đỉnh, cung chia không quá 2° mỗi đoạn, spline và elip lấy 256 điểm.</summary>
        private static List<Pt2> Flatten(Curve c)
        {
            var pts = new List<Pt2>();
            void Add(Point3d p) => pts.Add(new Pt2(p.X, p.Y));
            double d0 = c.GetDistanceAtParameter(c.StartParam), d1 = c.GetDistanceAtParameter(c.EndParam);
            void Sample(double a, double b, int steps)
            {
                for (int k = 1; k < steps; k++) Add(c.GetPointAtDist(a + ((b - a) * k / steps)));
            }
            int Steps(double sweep) => Math.Max(2, (int)Math.Ceiling(sweep / (2 * Math.PI / 180)));

            Add(c.StartPoint);
            switch (c)
            {
                case Line _:
                    break;
                case Polyline pl:
                    int segs = pl.Closed ? pl.NumberOfVertices : pl.NumberOfVertices - 1;
                    for (int i = 0; i < segs; i++)
                    {
                        double bulge = pl.GetBulgeAt(i);
                        if (Math.Abs(bulge) > 1e-12) Sample(pl.GetDistanceAtParameter(i), pl.GetDistanceAtParameter(i + 1), Steps(4 * Math.Atan(Math.Abs(bulge))));
                        if (i + 1 < segs) Add(pl.GetPoint3dAt(i + 1));
                    }
                    break;
                case Arc arc:
                    Sample(d0, d1, Steps(arc.TotalAngle));
                    break;
                case Polyline3d _:
                    for (int i = (int)c.StartParam + 1; i < c.EndParam - 1e-9; i++) Add(c.GetPointAtParameter(i));
                    break;
                case Polyline2d _:
                    // Có thể có cung hoặc đường cong làm trơn giữa hai đỉnh
                    for (int i = (int)c.StartParam; i < c.EndParam - 1e-9; i++)
                    {
                        double next = Math.Min(i + 1, c.EndParam);
                        if (i > (int)c.StartParam) Add(c.GetPointAtParameter(i));
                        Sample(c.GetDistanceAtParameter(i), c.GetDistanceAtParameter(next), 16);
                    }
                    break;
                default:
                    Sample(d0, d1, 256);
                    break;
            }
            Add(c.EndPoint);
            return pts;
        }
    }
}
