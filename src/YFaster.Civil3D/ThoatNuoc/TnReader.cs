using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core.SanNen;
using YFaster.Core.Services;
using YFaster.Core.ThoatNuoc;
using AcDb = Autodesk.AutoCAD.DatabaseServices;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.ThoatNuoc
{
    /// <summary>Đọc Pipe Network của Civil 3D thành dữ liệu thuần (TnPipe, TnStructure) cho lõi YFaster.Core.ThoatNuoc.</summary>
    internal static class TnReader
    {
        public sealed class Snapshot
        {
            public List<TnPipe> Pipes { get; } = new List<TnPipe>();
            public List<TnStructure> Structures { get; } = new List<TnStructure>();
            public List<string> Networks { get; } = new List<string>();
        }

        /// <summary>Tên mọi mạng cống trong bản vẽ.</summary>
        public static List<string> NetworkNames(AcadServiceContext ctx)
        {
            var list = new List<string>();
            foreach (AcDb.ObjectId id in CivilHelpers.CivilDoc(ctx).GetPipeNetworkIds())
                if (ctx.Transaction.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.Network n) list.Add(n.Name);
            return list.OrderBy(n => n, NaturalComparer.Instance).ToList();
        }

        public static List<string> AlignmentNames(AcadServiceContext ctx)
        {
            var list = new List<string>();
            foreach (AcDb.ObjectId id in CivilHelpers.CivilDoc(ctx).GetAlignmentIds())
                if (ctx.Transaction.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.Alignment a) list.Add(a.Name);
            return list.OrderBy(n => n, NaturalComparer.Instance).ToList();
        }

        public static CivilDb.Alignment RequireAlignment(AcadServiceContext ctx, string? name)
        {
            foreach (AcDb.ObjectId id in CivilHelpers.CivilDoc(ctx).GetAlignmentIds())
                if (ctx.Transaction.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.Alignment a
                    && string.Equals(a.Name, (name ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
                    return a;
            throw new ServiceException("Không tìm thấy tuyến (Alignment) \"" + name + "\".");
        }

        /// <summary>
        /// Đọc các mạng theo tên (rỗng = mọi mạng). <paramref name="ground"/> khác null thì lấy mẫu cao độ đất dọc mỗi cống
        /// cách nhau <paramref name="step"/> m.
        /// </summary>
        public static Snapshot Read(AcadServiceContext ctx, IList<string>? networkNames, CivilDb.Surface? ground, double step)
        {
            var tr = ctx.Transaction;
            var snap = new Snapshot();
            var want = new HashSet<string>((networkNames ?? new List<string>()).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()),
                                           StringComparer.OrdinalIgnoreCase);
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sampler = ground != null ? CivilHelpers.Sampler(ground) : null;
            var refSamplers = new Dictionary<AcDb.ObjectId, ElevationSampler>();

            foreach (AcDb.ObjectId nid in CivilHelpers.CivilDoc(ctx).GetPipeNetworkIds())
            {
                if (!(tr.GetObject(nid, AcDb.OpenMode.ForRead) is CivilDb.Network net)) continue;
                if (want.Count > 0 && !want.Contains(net.Name)) continue;
                found.Add(net.Name);
                snap.Networks.Add(net.Name);

                var structNames = new Dictionary<AcDb.ObjectId, string>();
                foreach (AcDb.ObjectId sid in net.GetStructureIds())
                {
                    if (!(tr.GetObject(sid, AcDb.OpenMode.ForRead) is CivilDb.Structure s)) continue;
                    structNames[sid] = s.Name;
                    string size = Safe(() => s.PartSizeName);
                    string desc = Safe(() => s.Description);
                    snap.Structures.Add(new TnStructure
                    {
                        Handle = s.Handle.ToString(),
                        Name = s.Name,
                        Network = net.Name,
                        SizeName = size,
                        Description = desc,
                        X = s.Position.X,
                        Y = s.Position.Y,
                        RimElevation = SafeD(() => s.RimElevation),
                        SumpElevation = SafeD(() => s.SumpElevation),
                        IsNullStructure = size.IndexOf("null", StringComparison.OrdinalIgnoreCase) >= 0
                                          || Prop(s, "PartFamilyName").IndexOf("null", StringComparison.OrdinalIgnoreCase) >= 0,
                        StyleName = Prop(s, "StyleName"),
                        Numbered = TnMarks.IsNumbered(s),
                        GroundElevation = sampler?.Invoke(s.Position.X, s.Position.Y),
                    });
                }

                foreach (AcDb.ObjectId pid in net.GetPipeIds())
                {
                    if (!(tr.GetObject(pid, AcDb.OpenMode.ForRead) is CivilDb.Pipe p)) continue;
                    var tp = new TnPipe
                    {
                        Handle = p.Handle.ToString(),
                        Name = p.Name,
                        Network = net.Name,
                        SizeName = Safe(() => p.PartSizeName),
                        Material = Material(p),
                        Shape = Prop(p, "CrossSectionalShape"),
                        InnerDiameter = p.InnerDiameterOrWidth,
                        InnerHeight = p.InnerHeight > 0 ? p.InnerHeight : p.InnerDiameterOrWidth,
                        OuterDiameter = p.OuterDiameterOrWidth,
                        OuterHeight = p.OuterHeight > 0 ? p.OuterHeight : p.OuterDiameterOrWidth,
                        WallThickness = SafeD(() => p.WallThickness) ?? Math.Max(0, (p.OuterDiameterOrWidth - p.InnerDiameterOrWidth) / 2),
                        StartX = p.StartPoint.X,
                        StartY = p.StartPoint.Y,
                        StartZ = p.StartPoint.Z,
                        EndX = p.EndPoint.X,
                        EndY = p.EndPoint.Y,
                        EndZ = p.EndPoint.Z,
                        CenterToCenterLength = SafeD(() => p.Length2DCenterToCenter) ?? 0,
                        StartStructure = NameOf(tr, structNames, p.StartStructureId),
                        EndStructure = NameOf(tr, structNames, p.EndStructureId),
                        FlowMethod = FlowMethod(p),
                        StyleName = Prop(p, "StyleName"),
                    };
                    ReadC3dCover(tr, p, tp, refSamplers);
                    if (sampler != null)
                    {
                        double L = tp.Length2D;
                        foreach (double d in TnPipeMath.SampleStations(L, step))
                        {
                            double t = L > 1e-9 ? d / L : 0;
                            tp.Ground.Add(new TnGroundSample
                            {
                                Distance = d,
                                Z = sampler(tp.StartX + ((tp.EndX - tp.StartX) * t), tp.StartY + ((tp.EndY - tp.StartY) * t)),
                            });
                        }
                    }
                    snap.Pipes.Add(tp);
                }
            }

            var missing = want.Where(w => !found.Contains(w)).ToList();
            if (missing.Count > 0)
                throw new ServiceException("Không có mạng cống: " + string.Join(", ", missing) + ". Có: " + string.Join(", ", NetworkNames(ctx)) + ".");
            if (snap.Networks.Count == 0)
                throw new ServiceException("Bản vẽ chưa có mạng cống (Pipe Network) nào.");
            return snap;
        }

        private static string NameOf(AcDb.Transaction tr, Dictionary<AcDb.ObjectId, string> cache, AcDb.ObjectId id)
        {
            if (id.IsNull || id.IsErased) return string.Empty;
            if (cache.TryGetValue(id, out var n)) return n;
            return tr.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.Structure s ? s.Name : string.Empty;
        }

        /// <summary>
        /// Vật liệu từ Part Data (trường ngữ cảnh Material) nếu có. Đọc qua reflection để không phụ thuộc chữ ký API
        /// giữa các phiên bản Civil 3D; không đọc được thì để trống.
        /// </summary>
        private static string Material(CivilDb.Pipe p)
        {
            try
            {
                object? record = p.GetType().GetProperty("PartData")?.GetValue(p);
                if (record == null) return string.Empty;
                var method = record.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "GetDataFieldBy" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsEnum);
                if (method == null) return string.Empty;
                var enumType = method.GetParameters()[0].ParameterType;
                if (!Enum.GetNames(enumType).Contains("Material")) return string.Empty;
                object? field = method.Invoke(record, new[] { Enum.Parse(enumType, "Material") });
                return field?.GetType().GetProperty("Value")?.GetValue(field)?.ToString() ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string FlowMethod(CivilDb.Pipe p)
        {
            string fm = Prop(p, "FlowDirectionMethod");
            return fm.Length > 0 ? fm : "BySlope";
        }

        /// <summary>Đọc thuộc tính theo tên (ToString), không có hoặc lỗi → chuỗi rỗng.</summary>
        /// <summary>
        /// Minimum Cover và Reference Surface do Civil 3D tính cho cống (đọc qua reflection để không phụ thuộc phiên bản API).
        /// Cống chưa gán Reference Surface thì để trống (Civil 3D không có độ sâu chôn để so).
        /// </summary>
        private static void ReadC3dCover(AcDb.Transaction tr, CivilDb.Pipe p, TnPipe tp, Dictionary<AcDb.ObjectId, ElevationSampler> samplers)
        {
            try
            {
                var t = p.GetType();
                if (t.GetProperty("RefSurfaceId")?.GetValue(p) is AcDb.ObjectId sid && !sid.IsNull && sid.IsValid && !sid.IsErased)
                {
                    var so = tr.GetObject(sid, AcDb.OpenMode.ForRead);
                    tp.C3dReferenceSurface = Prop(so, "Name");
                    // Tool tự tính độ sâu chôn trên CHÍNH mặt đó (mỗi 1 m) để so cùng mặt với Minimum Cover của Civil 3D
                    if (so is CivilDb.Surface surf)
                    {
                        if (!samplers.TryGetValue(sid, out var smp)) samplers[sid] = smp = CivilHelpers.Sampler(surf);
                        var tmp = new TnPipe
                        {
                            StartX = tp.StartX, StartY = tp.StartY, StartZ = tp.StartZ, EndX = tp.EndX, EndY = tp.EndY, EndZ = tp.EndZ,
                            OuterHeight = tp.OuterHeight, InnerHeight = tp.InnerHeight,
                        };
                        double L = tmp.Length2D;
                        foreach (double d in TnPipeMath.SampleStations(L, 1.0))
                        {
                            double k = L > 1e-9 ? d / L : 0;
                            tmp.Ground.Add(new TnGroundSample { Distance = d, Z = smp(tmp.StartX + ((tmp.EndX - tmp.StartX) * k), tmp.StartY + ((tmp.EndY - tmp.StartY) * k)) });
                        }
                        tp.RefMinCover = TnPipeMath.MinCover(tmp, null, out _, out _, out _);
                    }
                    if (t.GetProperty("MinimumCover")?.GetValue(p) is double v && !double.IsNaN(v) && !double.IsInfinity(v))
                        tp.C3dMinCover = v;
                }
            }
            catch (Exception)
            {
                // Bỏ qua: cột Civil 3D để trống
            }
        }

        private static string Prop(object o, string name)
        {
            try { return o.GetType().GetProperty(name)?.GetValue(o)?.ToString() ?? string.Empty; }
            catch (Exception) { return string.Empty; }
        }

        private static string Safe(Func<string?> f)
        {
            try { return f() ?? string.Empty; }
            catch (Exception) { return string.Empty; }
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
