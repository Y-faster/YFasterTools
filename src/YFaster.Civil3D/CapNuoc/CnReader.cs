using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Autodesk.Civil.ApplicationServices;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core.CapNuoc;
using YFaster.Core.SanNen;
using YFaster.Core.Services;
using YFaster.Core.ThoatNuoc;
using AcDb = Autodesk.AutoCAD.DatabaseServices;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.CapNuoc
{
    /// <summary>Đọc Pressure Network của Civil 3D thành dữ liệu thuần (CnPipe, CnPart) cho lõi YFaster.Core.CapNuoc. Chỉ đọc.</summary>
    internal static class CnReader
    {
        public sealed class Snapshot
        {
            public List<string> Networks { get; } = new List<string>();
            public List<CnPipe> Pipes { get; } = new List<CnPipe>();
            public List<CnPart> Parts { get; } = new List<CnPart>();
            public List<CnRawProperty> RawProperties { get; } = new List<CnRawProperty>();
        }

        private static IEnumerable<CivilDb.PressurePipeNetwork> Networks(AcadServiceContext ctx)
        {
            foreach (AcDb.ObjectId id in CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(CivilHelpers.CivilDoc(ctx)))
                if (ctx.Transaction.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.PressurePipeNetwork n) yield return n;
        }

        public static List<string> NetworkNames(AcadServiceContext ctx)
            => Networks(ctx).Select(n => n.Name).OrderBy(n => n, NaturalComparer.Instance).ToList();

        /// <summary>
        /// Đọc các mạng theo tên (rỗng = mọi mạng). <paramref name="ground"/> null = lấy cao độ đất tính hào trên mặt tham chiếu của từng ống.
        /// </summary>
        public static Snapshot Read(AcadServiceContext ctx, IList<string>? networkNames, CivilDb.Surface? ground, double step, bool raw)
        {
            var tr = ctx.Transaction;
            var snap = new Snapshot();
            var want = new HashSet<string>((networkNames ?? new List<string>()).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()),
                                           StringComparer.OrdinalIgnoreCase);
            var groundSampler = ground != null ? CivilHelpers.Sampler(ground) : null;
            var refs = new Dictionary<AcDb.ObjectId, ElevationSampler?>();
            var rawSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var net in Networks(ctx))
            {
                if (want.Count > 0 && !want.Contains(net.Name)) continue;
                snap.Networks.Add(net.Name);
                var names = new Dictionary<AcDb.ObjectId, string>();

                foreach (AcDb.ObjectId id in net.GetFittingIds())
                    if (tr.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.PressureFitting f)
                    {
                        names[id] = f.Name;
                        var part = Part(f, net.Name, false);
                        // Góc ghi trong catalog đúng với tên hàng hơn góc hình học (cút có thể lệch khớp nối vài độ)
                        part.AngleDeg = CnClassifier.AngleFromText(part.Description)
                                        ?? CnMath.CombinedAngleDeg(SafeD(() => f.ResultantHorizontalAngle), SafeD(() => f.ResultantVerticalAngle));
                        snap.Parts.Add(part);
                        if (raw) AddRaw(snap, rawSeen, "Phụ kiện", f, part.Family);
                    }

                foreach (AcDb.ObjectId id in net.GetAppurtenanceIds())
                    if (tr.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.PressureAppurtenance a)
                    {
                        names[id] = a.Name;
                        var part = Part(a, net.Name, true);
                        snap.Parts.Add(part);
                        if (raw) AddRaw(snap, rawSeen, "Thiết bị", a, part.Family);
                    }

                foreach (AcDb.ObjectId id in net.GetPipeIds())
                    if (tr.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.PressurePipe p)
                    {
                        var cp = Pipe(tr, p, net.Name, names);
                        Sample(tr, p, cp, groundSampler, refs, step);
                        snap.Pipes.Add(cp);
                        if (raw) AddRaw(snap, rawSeen, "Ống", p, cp.Family);
                    }
            }

            var missing = want.Where(w => !snap.Networks.Contains(w, StringComparer.OrdinalIgnoreCase)).ToList();
            if (missing.Count > 0)
                throw new ServiceException("Không có mạng cấp nước: " + string.Join(", ", missing) + ". Có: " + string.Join(", ", NetworkNames(ctx)) + ".");
            if (snap.Networks.Count == 0)
                throw new ServiceException("Bản vẽ chưa có mạng cấp nước (Pressure Network) nào.");
            return snap;
        }

        private static CnPipe Pipe(AcDb.Transaction tr, CivilDb.PressurePipe p, string network, Dictionary<AcDb.ObjectId, string> names)
        {
            double outerMm = CnMath.ToMm(SafeD(() => p.OuterDiameter) ?? 0);
            double dn = CnMath.ToMm(SafeD(() => p.NominalDiameter) ?? 0);
            var start = p.StartPoint;
            var end = p.EndPoint;
            var cp = new CnPipe
            {
                Handle = p.Handle.ToString(),
                Network = network,
                Name = p.Name,
                StartNode = NodeName(tr, names, () => p.StartPartId),
                EndNode = NodeName(tr, names, () => p.EndPartId),
                DiameterMm = CnMath.RoundMm(dn > 0 ? dn : outerMm),
                OuterDiameter = (outerMm > 0 ? outerMm : dn) / 1000,
                Material = RawProperties(p).Where(x => IsMaterial(x.Name) || IsMaterial(x.DisplayName)).Select(x => x.Value).FirstOrDefault(v => v.Length > 0) ?? string.Empty,
                Family = Safe(() => p.PartFamilyName),
                StartX = start.X, StartY = start.Y, StartZ = start.Z,
                EndX = end.X, EndY = end.Y, EndZ = end.Z,
                Bulge = SafeD(() => p.IsCurve ? p.Bulge : 0) ?? 0,
                VerticalCurve = SafeB(() => p.IsVerticalCurve) || SafeB(() => p.HasVerticalSegments),
            };
            double plan = CnMath.PlanLength(cp);
            double dz = cp.EndZ - cp.StartZ;
            cp.Length2D = SafeD(() => p.Length2DCenterToCenter) ?? plan;
            cp.Length3D = SafeD(() => p.Length3DCenterToCenter) ?? Math.Sqrt((plan * plan) + (dz * dz));
            return cp;
        }

        private static void Sample(AcDb.Transaction tr, CivilDb.PressurePipe p, CnPipe cp, ElevationSampler? ground,
                                   Dictionary<AcDb.ObjectId, ElevationSampler?> refs, double step)
        {
            ElevationSampler? reference = null;
            AcDb.ObjectId sid;
            try { sid = p.ReferenceSurfaceId; }
            catch (Exception) { sid = AcDb.ObjectId.Null; }
            if (!sid.IsNull && sid.IsValid && !sid.IsErased)
            {
                if (!refs.TryGetValue(sid, out reference))
                    refs[sid] = reference = tr.GetObject(sid, AcDb.OpenMode.ForRead) is CivilDb.Surface s ? CivilHelpers.Sampler(s) : null;
                if (reference != null) cp.ReferenceSurface = Safe(() => p.ReferenceSurfaceName);
                if (reference != null && cp.ReferenceSurface.Length == 0) cp.ReferenceSurface = "(không tên)";
            }

            double L = CnMath.PlanLength(cp);
            if (reference != null)
            {
                Fill(cp.CoverGround, reference, cp, L, 1.0);
                // Ống có đoạn ngoài mặt: Civil 3D có thể trả số không thật, chỉ dùng khi mọi điểm lấy mẫu đều có cao độ
                if (cp.CoverGround.All(g => g.Z.HasValue))
                {
                    cp.C3dMinCover = SafeD(() => p.MinimumCover);
                    cp.C3dMaxCover = SafeD(() => p.MaximumCover);
                }
            }
            var forTrench = ground ?? reference;
            if (forTrench != null) Fill(cp.TrenchGround, forTrench, cp, L, step);
        }

        private static void Fill(List<TnGroundSample> target, ElevationSampler sampler, CnPipe cp, double length, double step)
        {
            foreach (double d in TnPipeMath.SampleStations(length, step))
            {
                var (x, y) = CnMath.PointAt(cp, d);
                target.Add(new TnGroundSample { Distance = d, Z = sampler(x, y) });
            }
        }

        private static CnPart Part(CivilDb.PressurePart p, string network, bool appurtenance)
        {
            var pos = p.Position;
            var part = new CnPart
            {
                Handle = p.Handle.ToString(), Network = network, Name = p.Name, IsAppurtenance = appurtenance,
                PartType = Safe(() => p.PartType.ToString()), Family = Safe(() => p.PartFamilyName), Description = Safe(() => p.PartDescription),
                X = pos.X, Y = pos.Y, Z = pos.Z,
            };
            int n = 0;
            try { n = p.ConnectionCount; }
            catch (Exception) { /* không đọc được cổng: để trống cỡ */ }
            for (int i = 0; i < n; i++)
            {
                try
                {
                    var c = p.GetConnectionAt(i);
                    int mm = CnMath.RoundMm(CnMath.ToMm(c.NominalDiameter, Prop(c, "NominalDiameterUnit")));
                    if (mm > 0) part.PortDiametersMm.Add(mm);
                }
                catch (Exception) { /* cổng này không có đường kính */ }
            }
            return part;
        }

        private static string NodeName(AcDb.Transaction tr, Dictionary<AcDb.ObjectId, string> names, Func<AcDb.ObjectId> get)
        {
            try
            {
                var id = get();
                if (id.IsNull || !id.IsValid || id.IsErased) return string.Empty;
                if (names.TryGetValue(id, out var n)) return n;
                return tr.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.PressurePart p ? p.Name : string.Empty;
            }
            catch (Exception) { return string.Empty; }
        }

        private static bool IsMaterial(string name)
            => name.Trim().Equals("Material", StringComparison.OrdinalIgnoreCase) || name.Trim().Equals("Vật liệu", StringComparison.OrdinalIgnoreCase);

        private static void AddRaw(Snapshot snap, HashSet<string> seen, string category, CivilDb.PressurePart p, string family)
        {
            if (!seen.Add(category + "|" + family)) return;
            foreach (var x in RawProperties(p))
            {
                x.Category = category;
                x.Family = family;
                snap.RawProperties.Add(x);
            }
        }

        /// <summary>
        /// Mọi thuộc tính trong Part Data (GetAllPropertyIds + GetProperty). Đọc qua reflection vì tài liệu API không nêu đủ chữ ký;
        /// phiên bản nào không có thì trả danh sách rỗng.
        /// </summary>
        private static List<CnRawProperty> RawProperties(CivilDb.PressurePart part)
        {
            var list = new List<CnRawProperty>();
            try
            {
                object? data = part.GetType().GetProperty("PartData")?.GetValue(part);
                var ids = data?.GetType().GetMethod("GetAllPropertyIds", Type.EmptyTypes)?.Invoke(data, null) as System.Collections.IEnumerable;
                var get = data?.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "GetProperty" && m.GetParameters().Length == 1);
                if (ids == null || get == null) return list;
                foreach (object id in ids)
                {
                    try
                    {
                        object? prop = get.Invoke(data, new[] { id });
                        if (prop == null || Prop(prop, "HasValue") == bool.FalseString) continue;
                        list.Add(new CnRawProperty
                        {
                            Name = Prop(prop, "Name"), DisplayName = Prop(prop, "DisplayName"), Value = Prop(prop, "Value").Trim(),
                        });
                    }
                    catch (Exception) { /* bỏ thuộc tính không đọc được */ }
                }
            }
            catch (Exception) { /* phiên bản không có Part Data */ }
            return list;
        }

        private static string Prop(object o, string name)
        {
            try { return Convert.ToString(o.GetType().GetProperty(name)?.GetValue(o), CultureInfo.InvariantCulture) ?? string.Empty; }
            catch (Exception) { return string.Empty; }
        }

        private static string Safe(Func<string?> f)
        {
            try { return f() ?? string.Empty; }
            catch (Exception) { return string.Empty; }
        }

        private static bool SafeB(Func<bool> f)
        {
            try { return f(); }
            catch (Exception) { return false; }
        }

        private static double? SafeD(Func<double> f)
        {
            try
            {
                double v = f();
                return double.IsNaN(v) || double.IsInfinity(v) ? (double?)null : v;
            }
            catch (Exception) { return null; }
        }
    }
}
