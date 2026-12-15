using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core;
using YFaster.Core.Geometry;
using YFaster.Core.GiaoThong;
using YFaster.Core.Services;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.GiaoThong
{
    /// <summary>Đọc tuyến Civil 3D thành <see cref="AlignmentGeometry"/> thuần (Core tính toán, kiểm thử được).</summary>
    internal static class AlignmentReader
    {
        /// <summary>Tìm tuyến theo tên (không phân biệt hoa thường). Không có → ServiceException liệt kê tên có.</summary>
        public static CivilDb.Alignment RequireAlignment(AcadServiceContext ctx, string? name)
        {
            var names = new List<string>();
            foreach (ObjectId id in CivilHelpers.CivilDoc(ctx).GetAlignmentIds())
            {
                if (!(ctx.Transaction.GetObject(id, OpenMode.ForRead) is CivilDb.Alignment al)) continue;
                if (string.Equals(al.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase)) return al;
                names.Add(al.Name);
            }
            throw new ServiceException("Không tìm thấy tuyến \"" + name + "\". Có: " + (names.Count == 0 ? "(không có tuyến nào)" : string.Join(", ", names)) + ".");
        }

        public static List<CivilDb.Alignment> All(AcadServiceContext ctx)
        {
            var list = new List<CivilDb.Alignment>();
            foreach (ObjectId id in CivilHelpers.CivilDoc(ctx).GetAlignmentIds())
                if (ctx.Transaction.GetObject(id, OpenMode.ForRead) is CivilDb.Alignment al) list.Add(al);
            return list.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static AlignmentGeometry Read(CivilDb.Alignment al, List<string> notes)
        {
            var segs = new List<AlignmentSegment>();
            foreach (CivilDb.AlignmentEntity ent in al.Entities)
            {
                for (int j = 0; j < ent.SubEntityCount; j++)
                {
                    CivilDb.AlignmentSubEntity sub = ent[j];
                    var seg = new AlignmentSegment { StartStation = sub.StartStation, EndStation = sub.EndStation };
                    switch (sub.SubEntityType)
                    {
                        case CivilDb.AlignmentSubEntityType.Arc:
                            seg.Kind = SegmentKind.Cung;
                            seg.Radius = ((CivilDb.AlignmentSubEntityArc)sub).Radius;
                            break;
                        case CivilDb.AlignmentSubEntityType.Spiral:
                            seg.Kind = SegmentKind.ChuyenTiep;
                            break;
                        default:
                            seg.Kind = SegmentKind.Thang;
                            break;
                    }
                    segs.Add(seg);
                }
            }

            if (al.StationEquations.Count > 0)
                notes.Add("Tuyến \"" + al.Name + "\" có " + al.StationEquations.Count + " phương trình lý trình (station equation): bảng dùng lý trình gốc chưa xét phương trình.");

            return new AlignmentGeometry(al.StartingStation, al.EndingStation, segs, s =>
            {
                double e = 0, n = 0;
                al.PointLocation(s, 0.0, ref e, ref n);
                return new Pt2(e, n);
            });
        }

        public static List<string> ProfileNames(Transaction tr, CivilDb.Alignment al)
        {
            var list = new List<string>();
            foreach (ObjectId id in al.GetProfileIds())
                if (tr.GetObject(id, OpenMode.ForRead) is CivilDb.Profile p) list.Add(p.Name);
            return list;
        }

        public static CivilDb.Profile RequireProfile(Transaction tr, CivilDb.Alignment al, string name)
        {
            foreach (ObjectId id in al.GetProfileIds())
                if (tr.GetObject(id, OpenMode.ForRead) is CivilDb.Profile p && string.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))
                    return p;
            throw new ServiceException("Tuyến \"" + al.Name + "\" không có trắc dọc \"" + name + "\". Có: " + string.Join(", ", ProfileNames(tr, al)) + ".");
        }
    }

    /// <summary>YT_GT_CONG: bảng yếu tố đường cong nằm. Chỉ đọc.</summary>
    public sealed class CurveTableService : CommandService<CurveTableInput, CurveTableResult>
    {
        public override string CommandName => "YT_GT_CONG";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override CurveTableResult Execute(CurveTableInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var wanted = (input.AlignmentNames ?? new List<string>()).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            var alignments = wanted.Count == 0
                ? AlignmentReader.All(ctx)
                : wanted.Select(n => AlignmentReader.RequireAlignment(ctx, n)).ToList();
            if (alignments.Count == 0) throw new ServiceException("Bản vẽ không có tuyến (Alignment) nào.");

            var res = new CurveTableResult { AlignmentCount = alignments.Count };
            foreach (var al in alignments)
            {
                try
                {
                    var geom = AlignmentReader.Read(al, res.Notes);
                    var groups = CurveGrouper.Group(geom.Segments);
                    res.Curves.AddRange(CurveElementCalculator.Compute(al.Name, geom, groups));
                    if (groups.Count == 0) res.Notes.Add("Tuyến \"" + al.Name + "\" không có đường cong.");
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
                {
                    res.Notes.Add("Bỏ tuyến \"" + al.Name + "\": " + ex.Message);
                }
            }

            if (!context.DryRun && !string.IsNullOrWhiteSpace(input.ExcelPath))
            {
                CurveTable.ToWorkbook(res).Save(input.ExcelPath!);
                res.ExcelPath = input.ExcelPath!;
            }
            context.Info(res.AlignmentCount + " tuyến, " + res.Curves.Count + " đường cong.");
            foreach (var n in res.Notes) context.Warn(n);
            return res;
        }
    }

    /// <summary>YT_GT_COC: rải cọc, bảng tọa độ cọc, vẽ vạch cọc.</summary>
    public sealed class StakeoutService : CommandService<StakeoutInput, StakeoutResult>
    {
        /// <summary>Tên ứng dụng XData đánh dấu đối tượng do YFaster Giao thông vẽ.</summary>
        public const string XDataApp = "YT_GT";

        public override string CommandName => "YT_GT_COC";
        public override CommandAccess Access => CommandAccess.Write;

        protected override StakeoutResult Execute(StakeoutInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var tr = ctx.Transaction;
            var al = AlignmentReader.RequireAlignment(ctx, input.AlignmentName);
            var res = new StakeoutResult { AlignmentName = al.Name, StartStation = al.StartingStation, EndStation = al.EndingStation };

            var geom = AlignmentReader.Read(al, res.Notes);
            var curves = CurveGrouper.Group(geom.Segments);
            res.CurveCount = curves.Count;
            try
            {
                res.Stakes = StakeoutBuilder.Build(geom.StartStation, geom.EndStation, curves, input, res.Notes);
            }
            catch (ArgumentException ex)
            {
                throw new ServiceException(ex.Message, ex);
            }

            CivilDb.Profile? profile = string.IsNullOrWhiteSpace(input.ProfileName) ? null : AlignmentReader.RequireProfile(tr, al, input.ProfileName!);
            CivilDb.Surface? surface = string.IsNullOrWhiteSpace(input.SurfaceName) ? null : CivilHelpers.RequireSurface(ctx, input.SurfaceName, "tự nhiên");
            var sampler = surface == null ? null : CivilHelpers.Sampler(surface);
            int noEg = 0, noFg = 0;
            foreach (var s in res.Stakes)
            {
                var p = geom.PointAt(s.Station);
                s.Easting = p.X;
                s.Northing = p.Y;
                if (sampler != null)
                {
                    s.ExistingZ = sampler(p.X, p.Y);
                    if (!s.ExistingZ.HasValue) noEg++;
                }
                if (profile != null)
                {
                    s.DesignZ = ProfileElevation(profile, s.Station);
                    if (!s.DesignZ.HasValue) noFg++;
                }
                s.UpdateHeight();
            }
            if (noEg > 0) res.Notes.Add(noEg + " cọc nằm ngoài mặt \"" + input.SurfaceName + "\": không có cao độ tự nhiên.");
            if (noFg > 0) res.Notes.Add(noFg + " cọc nằm ngoài phạm vi trắc dọc \"" + input.ProfileName + "\": không có cao độ thiết kế.");

            if (context.DryRun)
            {
                context.Info("Xem trước: " + res.Stakes.Count + " cọc, " + res.CurveCount + " đường cong. Không vẽ, không ghi tệp.");
                return res;
            }

            if (input.Draw)
            {
                if (!(input.TickLength > 0) || !(input.TextHeight > 0)) throw new ServiceException("Chiều dài vạch cọc và chiều cao chữ phải > 0.");
                string layer = string.IsNullOrWhiteSpace(input.LayerName) ? "YT_GT_COC" : input.LayerName.Trim();
                if (IsLayerLocked(tr, ctx.Database, layer)) throw new ServiceException("Layer \"" + layer + "\" đang khóa: mở khóa rồi chạy lại.");
                if (input.ReplaceOld) res.ErasedCount = EraseOld(ctx, al.Handle.ToString(), al.Name, res.Notes);
                res.DrawnCount = Draw(ctx, al, geom, res.Stakes, layer, input.TickLength, input.TextHeight);
            }

            if (!string.IsNullOrWhiteSpace(input.ExcelPath))
            {
                StakeTable.ToWorkbook(res).Save(input.ExcelPath!);
                res.ExcelPath = input.ExcelPath!;
            }

            context.Info("Tuyến " + al.Name + ": " + res.Stakes.Count + " cọc, " + res.CurveCount + " đường cong"
                         + (input.Draw ? ", đã vẽ " + res.DrawnCount + " cọc" + (res.ErasedCount > 0 ? " (xóa " + res.ErasedCount + " đối tượng cọc cũ)" : string.Empty) : string.Empty)
                         + ".");
            foreach (var n in res.Notes) context.Warn(n);
            return res;
        }

        private static double? ProfileElevation(CivilDb.Profile profile, double station)
        {
            if (station < profile.StartingStation - 1e-6 || station > profile.EndingStation + 1e-6) return null;
            try { return profile.ElevationAt(station); }
            catch (Exception) { return null; } // ngoài phạm vi / trắc dọc có khoảng trống
        }

        private static bool IsLayerLocked(Transaction tr, Database db, string layer)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            return lt.Has(layer) && ((LayerTableRecord)tr.GetObject(lt[layer], OpenMode.ForRead)).IsLocked;
        }

        /// <summary>Xóa vạch/tên cọc YFaster của tuyến (khớp handle hoặc tên tuyến). Đối tượng trên layer khóa: giữ, có ghi chú.</summary>
        private static int EraseOld(AcadServiceContext ctx, string alignmentHandle, string alignmentName, List<string> notes)
        {
            int locked = 0;
            var tr = ctx.Transaction;
            var bt = (BlockTable)tr.GetObject(ctx.Database.BlockTableId, OpenMode.ForRead);
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            int n = 0;
            foreach (ObjectId id in ms)
            {
                var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                using (var rb = ent.GetXDataForApplication(XDataApp))
                {
                    if (rb == null) continue;
                    var v = rb.AsArray();
                    bool mine = v.Length >= 3 && Equals(v[1].Value, "COC")
                                && (Equals(v[2].Value, alignmentHandle) || (v.Length >= 5 && Equals(v[4].Value, alignmentName)));
                    if (mine)
                    {
                        var ltr = (LayerTableRecord)tr.GetObject(ent.LayerId, OpenMode.ForRead);
                        if (ltr.IsLocked) { locked++; continue; }
                        ent.UpgradeOpen();
                        ent.Erase();
                        n++;
                    }
                }
            }
            if (locked > 0) notes.Add(locked + " đối tượng cọc cũ nằm trên layer khóa: không xóa.");
            return n;
        }

        private static int Draw(AcadServiceContext ctx, CivilDb.Alignment al, AlignmentGeometry geom, List<StakeRow> stakes,
                                string layer, double tick, double textHeight)
        {
            var tr = ctx.Transaction;
            var db = ctx.Database;
            DrawingHelpers.EnsureLayer(tr, db, layer, 1);
            var style = DrawingHelpers.EnsureUnicodeTextStyle(tr, db);
            EnsureRegApp(tr, db);
            string handle = al.Handle.ToString();
            int count = 0;
            foreach (var s in stakes)
            {
                Pt2 d;
                try { d = geom.DirectionAt(s.Station, s.Station - (2 * AlignmentGeometry.DirectionStep) >= geom.StartStation); }
                catch (InvalidOperationException) { continue; }
                // Pháp tuyến trái (theo chiều tăng lý trình)
                var nx = -d.Y;
                var ny = d.X;
                var c = new Point3d(s.Easting, s.Northing, 0);
                var half = tick / 2;
                var a = new Point3d(c.X + (nx * half), c.Y + (ny * half), 0);
                var b = new Point3d(c.X - (nx * half), c.Y - (ny * half), 0);
                var line = new Line(a, b) { Layer = layer };
                Tag(line, handle, s.Name, al.Name);
                DrawingHelpers.AddToModelSpace(tr, db, line);

                // Chữ đặt nối tiếp đầu vạch phía trái, chạy theo pháp tuyến; lật 180° nếu bị ngược để luôn đọc được.
                double ang = Math.Atan2(ny, nx);
                bool flip = ang > (Math.PI / 2) + 1e-9 || ang <= -(Math.PI / 2) + 1e-9;
                var at = new Point3d(a.X + (nx * textHeight * 0.4), a.Y + (ny * textHeight * 0.4), 0);
                var text = new DBText
                {
                    TextString = s.Name,
                    Height = textHeight,
                    Layer = layer,
                    TextStyleId = style,
                    Position = at,
                    Rotation = flip ? ang + Math.PI : ang,
                    Justify = flip ? AttachmentPoint.MiddleRight : AttachmentPoint.MiddleLeft,
                    AlignmentPoint = at,
                };
                Tag(text, handle, s.Name, al.Name);
                DrawingHelpers.AddToModelSpace(tr, db, text);
                text.AdjustAlignment(db);
                count++;
            }
            return count;
        }

        private static void EnsureRegApp(Transaction tr, Database db)
        {
            var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (rat.Has(XDataApp)) return;
            rat.UpgradeOpen();
            var r = new RegAppTableRecord { Name = XDataApp };
            rat.Add(r);
            tr.AddNewlyCreatedDBObject(r, true);
        }

        // XData: [app, "COC", handle tuyến, tên cọc, tên tuyến]. Khớp theo tên khi handle đổi (WBLOCK, chép sang bản vẽ khác).
        private static void Tag(Entity e, string alignmentHandle, string stakeName, string alignmentName)
        {
            e.XData = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, XDataApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "COC"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, alignmentHandle),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, stakeName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, alignmentName));
        }
    }
}
