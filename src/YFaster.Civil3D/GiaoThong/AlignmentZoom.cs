using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.GiaoThong
{
    /// <summary>
    /// Vị trí tuyến để phóng màn hình từ bảng kết quả/hộp thoại không modal (nhấp đúp dòng).
    /// Trả khung WCS {minX, minY, maxX, maxY}; null khi không tìm thấy tuyến hoặc lý trình ngoài tuyến.
    /// </summary>
    internal static class AlignmentZoom
    {
        /// <summary>Khung bao cả tuyến.</summary>
        public static double[]? Extents(Document doc, string? name)
            => With(doc, name, al =>
            {
                var e = al.GeometricExtents;
                return new[] { e.MinPoint.X, e.MinPoint.Y, e.MaxPoint.X, e.MaxPoint.Y };
            });

        /// <summary>Khung vuông cạnh 2 × <paramref name="half"/> quanh điểm lý trình <paramref name="station"/> trên tuyến.</summary>
        public static double[]? AtStation(Document doc, string? name, double station, double half = 25)
            => With(doc, name, al =>
            {
                if (station < al.StartingStation - 1e-6 || station > al.EndingStation + 1e-6) return null;
                double e = 0, n = 0;
                al.PointLocation(Math.Min(Math.Max(station, al.StartingStation), al.EndingStation), 0.0, ref e, ref n);
                return new[] { e - half, n - half, e + half, n + half };
            });

        private static double[]? With(Document doc, string? name, Func<CivilDb.Alignment, double[]?> f)
        {
            if (doc == null || string.IsNullOrWhiteSpace(name)) return null;
            var cdoc = CivilDocument.GetCivilDocument(doc.Database);
            if (cdoc == null) return null;
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in cdoc.GetAlignmentIds())
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is CivilDb.Alignment al
                        && string.Equals(al.Name, name!.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        var r = f(al);
                        tr.Commit();
                        return r;
                    }
                }
                tr.Commit();
            }
            return null;
        }
    }
}
