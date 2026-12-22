using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Civil.ApplicationServices;
using YFaster.AutoCAD.Services;
using YFaster.Core.KhaoSat;
using YFaster.Core.SanNen;
using YFaster.Core.Services;
using AcDb = Autodesk.AutoCAD.DatabaseServices;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.Common
{
    /// <summary>Tiện ích Civil 3D dùng chung cho các dịch vụ GĐ1.</summary>
    internal static class CivilHelpers
    {
        public static AcadServiceContext RequireContext(ServiceContext context, string command)
            => context as AcadServiceContext
               ?? throw new ServiceException(command + " cần chạy trong Civil 3D (AcadServiceContext).");

        public static CivilDocument CivilDoc(AcadServiceContext ctx)
            => CivilDocument.GetCivilDocument(ctx.Database)
               ?? throw new ServiceException("Bản vẽ hiện hành không phải bản vẽ Civil 3D.");

        /// <summary>Tìm mặt (TIN, Grid, TIN Volume...) theo tên, không phân biệt hoa thường. Không có → null.</summary>
        public static CivilDb.Surface? FindSurface(AcadServiceContext ctx, string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            foreach (AcDb.ObjectId id in CivilDoc(ctx).GetSurfaceIds())
            {
                if (ctx.Transaction.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.Surface s
                    && string.Equals(s.Name, name!.Trim(), StringComparison.OrdinalIgnoreCase))
                    return s;
            }
            return null;
        }

        public static CivilDb.Surface RequireSurface(AcadServiceContext ctx, string? name, string what)
            => FindSurface(ctx, name) ?? throw new ServiceException("Không tìm thấy mặt " + what + " \"" + name + "\". Có: "
                                                                   + string.Join(", ", SurfaceNames(ctx)) + ".");

        public static List<string> SurfaceNames(AcadServiceContext ctx) => SurfaceNames(ctx.Database, ctx.Transaction);

        /// <summary>Tên các mặt trong bản vẽ (rỗng nếu không phải bản vẽ Civil 3D).</summary>
        public static List<string> SurfaceNames(AcDb.Database db, AcDb.Transaction tr)
        {
            var names = new List<string>();
            var cdoc = CivilDocument.GetCivilDocument(db);
            if (cdoc == null) return names;
            foreach (AcDb.ObjectId id in cdoc.GetSurfaceIds())
                if (tr.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.Surface s) names.Add(s.Name);
            names.Sort(StringComparer.CurrentCultureIgnoreCase);
            return names;
        }

        /// <summary>
        /// Đọc TEXT/MTEXT trong Model Space (hoặc theo danh sách handle). Vị trí: TEXT căn trái dưới → Position,
        /// căn khác → AlignmentPoint; MTEXT → Location. Nội dung MTEXT lấy dạng thuần (Text).
        /// </summary>
        public static List<TextSample> ReadTexts(AcadServiceContext ctx, IEnumerable<string>? handles)
        {
            var tr = ctx.Transaction;
            IEnumerable<AcDb.ObjectId> ids;
            var hs = handles?.Where(h => !string.IsNullOrWhiteSpace(h)).ToList();
            if (hs != null && hs.Count > 0)
            {
                ids = hs.Select(h => YFaster.AutoCAD.Infrastructure.DrawingHelpers.FromHandle(ctx.Database, h, "chữ")).ToList();
            }
            else
            {
                var bt = (AcDb.BlockTable)tr.GetObject(ctx.Database.BlockTableId, AcDb.OpenMode.ForRead);
                var ms = (AcDb.BlockTableRecord)tr.GetObject(bt[AcDb.BlockTableRecord.ModelSpace], AcDb.OpenMode.ForRead);
                ids = ms.Cast<AcDb.ObjectId>().ToList();
            }

            var list = new List<TextSample>();
            foreach (var id in ids)
            {
                var obj = tr.GetObject(id, AcDb.OpenMode.ForRead);
                if (obj is AcDb.DBText t)
                {
                    var p = t.Justify == AcDb.AttachmentPoint.BaseLeft ? t.Position : t.AlignmentPoint;
                    list.Add(new TextSample { Text = t.TextString, X = p.X, Y = p.Y, Z = p.Z, Layer = t.Layer, Handle = t.Handle.ToString() });
                }
                else if (obj is AcDb.MText m)
                {
                    list.Add(new TextSample { Text = m.Text, X = m.Location.X, Y = m.Location.Y, Z = m.Location.Z, Layer = m.Layer, Handle = m.Handle.ToString() });
                }
            }
            return list;
        }

        /// <summary>Hàm lấy cao độ trên mặt; điểm ngoài mặt → null.</summary>
        public static ElevationSampler Sampler(CivilDb.Surface surface)
        {
            // Civil 3D có lúc trả 0 (không báo lỗi) cho điểm nằm trong vùng ẩn/ngoài biên của mặt.
            // Cao độ ngoài khoảng [min, max] của mặt là không có thật: coi như ngoài mặt.
            double lo = double.NegativeInfinity, hi = double.PositiveInfinity;
            try
            {
                var g = surface.GetGeneralProperties();
                lo = g.MinimumElevation - 0.001;
                hi = g.MaximumElevation + 0.001;
            }
            catch (Exception) { /* mặt chưa dựng: không lọc */ }
            return (x, y) =>
            {
                double z;
                try { z = surface.FindElevationAtXY(x, y); }
                catch (Exception) { return null; } // PointNotOnEntityException: ngoài phạm vi mặt
                if (double.IsNaN(z) || z < lo || z > hi) return null;
                return z;
            };
        }

        /// <summary>Hàm cao độ thiết kế theo nguồn: mặt thiết kế hoặc mặt phẳng.</summary>
        public static ElevationSampler DesignSampler(AcadServiceContext ctx, DesignSource source, string? surfaceName, DesignPlane? plane)
        {
            if (source == DesignSource.MatPhang)
            {
                var p = plane ?? throw new ServiceException("Chưa nhập mặt phẳng thiết kế (Plane).");
                return (x, y) => p.ElevationAt(x, y);
            }
            return Sampler(RequireSurface(ctx, surfaceName, "thiết kế"));
        }

        /// <summary>Đọc điểm theo nguồn: tệp TXT/CSV hoặc COGO point (lọc theo Point Group).</summary>
        public static List<SurveyPoint> ReadPoints(AcadServiceContext ctx, PointSourceInput src, List<PointParseError> errors, List<string> notes)
        {
            src ??= new PointSourceInput();
            if (src.Source == PointSource.Tep)
            {
                if (string.IsNullOrWhiteSpace(src.FilePath) || !System.IO.File.Exists(src.FilePath))
                    throw new ServiceException("Không tìm thấy tệp điểm: " + src.FilePath);
                var parsed = PointFileParser.ParseFile(src.FilePath!, src.Order, src.Delimiter);
                errors.AddRange(parsed.Errors);
                notes.AddRange(parsed.Notes);
                return parsed.Points;
            }

            if (src.Source == PointSource.ChuCaoDo)
            {
                var conv = TextElevation.ToPoints(ReadTexts(ctx, null), src.TextLayers);
                notes.AddRange(conv.Notes);
                if (conv.Points.Count == 0) notes.Add("Không có chữ cao độ nào (TEXT/MTEXT chứa một số) trên layer đã chọn.");
                return conv.Points;
            }

            var doc = CivilDoc(ctx);
            var list = new List<SurveyPoint>();
            IEnumerable<AcDb.ObjectId> ids;
            if (!string.IsNullOrWhiteSpace(src.PointGroupName))
            {
                if (!doc.PointGroups.Contains(src.PointGroupName))
                    throw new ServiceException("Không có Point Group \"" + src.PointGroupName + "\".");
                var pg = (CivilDb.PointGroup)ctx.Transaction.GetObject(doc.PointGroups[src.PointGroupName], AcDb.OpenMode.ForRead);
                ids = pg.GetPointNumbers().Select(n => doc.CogoPoints.GetPointByPointNumber(n));
            }
            else
            {
                ids = doc.CogoPoints.Cast<AcDb.ObjectId>();
            }

            foreach (var id in ids)
            {
                if (id.IsNull || id.IsErased) continue;
                if (!(ctx.Transaction.GetObject(id, AcDb.OpenMode.ForRead) is CivilDb.CogoPoint cp)) continue;
                list.Add(new SurveyPoint
                {
                    Name = string.IsNullOrEmpty(cp.PointName) ? cp.PointNumber.ToString(System.Globalization.CultureInfo.InvariantCulture) : cp.PointName,
                    Northing = cp.Northing,
                    Easting = cp.Easting,
                    Elevation = cp.Elevation,
                    Description = cp.RawDescription ?? string.Empty,
                });
            }
            if (list.Count == 0) notes.Add("Không có COGO point nào trong nguồn đã chọn.");
            return list;
        }
    }
}
