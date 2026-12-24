using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.CapDien;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.GiaoThong;
using CivilDb = Autodesk.Civil.DatabaseServices;

[assembly: ExtensionApplication(typeof(YFaster.Civil3D.CapDien.CdCivilInit))]

namespace YFaster.Civil3D.CapDien
{
    /// <summary>Chạy khi YFaster.Civil3D.dll được nạp: cung cấp cách tra tuyến, lý trình cho YT_CD_THONGKE (nằm ở YFaster.AutoCAD).</summary>
    public sealed class CdCivilInit : IExtensionApplication
    {
        public void Initialize() => CdRoutes.Factory = CdRouteLocator.Create;

        public void Terminate() { }
    }

    /// <summary>Tra tuyến tim gần nhất với một điểm.</summary>
    internal static class CdRouteLocator
    {
        /// <summary>Chỉ tim đường và tim đường sắt; bỏ tuyến mép đường, bó vỉa, tuyến ống.</summary>
        public static bool IsRoute(CivilDb.Alignment al) => al.AlignmentType == CivilDb.AlignmentType.Centerline || al.AlignmentType == CivilDb.AlignmentType.Rail;

        public static Func<double, double, RoutePosition?>? Create(AcadServiceContext ctx, double maxDistance)
        {
            var routes = new List<(CivilDb.Alignment Al, Extents3d? Box)>();
            foreach (var al in AlignmentReader.All(ctx).Where(IsRoute))
            {
                Extents3d? box = null;
                try { box = al.GeometricExtents; }
                catch (Autodesk.AutoCAD.Runtime.Exception) { /* tuyến không có khung bao: luôn xét */ }
                routes.Add((al, box));
            }
            if (routes.Count == 0) return null;
            return (x, y) =>
            {
                RoutePosition? best = null;
                double bestOffset = maxDistance;
                foreach (var (al, box) in routes)
                {
                    if (box is Extents3d b && (x < b.MinPoint.X - maxDistance || x > b.MaxPoint.X + maxDistance || y < b.MinPoint.Y - maxDistance || y > b.MaxPoint.Y + maxDistance)) continue;
                    double s = 0, o = 0;
                    try { al.StationOffset(x, y, ref s, ref o); }
                    catch (System.Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Autodesk.AutoCAD.Runtime.Exception) { continue; }
                    if (Math.Abs(o) > bestOffset) continue;
                    bestOffset = Math.Abs(o);
                    best = new RoutePosition { AlignmentName = al.Name, Station = s };
                }
                return best;
            };
        }
    }
}
