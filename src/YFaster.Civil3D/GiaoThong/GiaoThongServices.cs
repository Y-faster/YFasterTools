using System;
using System.Collections;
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

        public static List<string> SampleLineGroupNames(Transaction tr, CivilDb.Alignment al)
        {
            var list = new List<string>();
            foreach (ObjectId id in al.GetSampleLineGroupIds())
                if (tr.GetObject(id, OpenMode.ForRead) is CivilDb.SampleLineGroup g) list.Add(g.Name);
            return list;
        }

        /// <summary>Tên các style trong một tập style của Civil 3D (đã nạp từ template).</summary>
        public static List<string> StyleNames(Transaction tr, IEnumerable ids)
        {
            var list = new List<string>();
            foreach (ObjectId id in ids)
                if (tr.GetObject(id, OpenMode.ForRead) is Autodesk.Civil.DatabaseServices.Styles.StyleBase st) list.Add(st.Name);
            list.Sort(StringComparer.CurrentCultureIgnoreCase);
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

            if (input.CreateSampleLines)
            {
                if (!(input.SwathLeft >= 0) || !(input.SwathRight >= 0) || input.SwathLeft + input.SwathRight <= 0)
                    throw new ServiceException("Bề rộng lấy mẫu trái/phải phải ≥ 0 và tổng > 0.");
                CreateSampleLines(ctx, al, geom, res, input, surface);
            }

            if (!string.IsNullOrWhiteSpace(input.ExcelPath))
            {
                StakeTable.ToWorkbook(res).Save(input.ExcelPath!);
                res.ExcelPath = input.ExcelPath!;
            }

            context.Info("Tuyến " + al.Name + ": " + res.Stakes.Count + " cọc, " + res.CurveCount + " đường cong"
                         + (input.CreateSampleLines ? ", tạo " + res.CreatedCount + " Sample Line trong nhóm \"" + res.SampleLineGroupName + "\""
                            + (res.ErasedCount > 0 ? " (xóa " + res.ErasedCount + " cọc cũ)" : string.Empty) : string.Empty)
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

        /// <summary>Tên mặc định của nhóm Sample Line cọc.</summary>
        public static string DefaultGroupName(string alignmentName) => alignmentName + " - Cọc";

        private static void CreateSampleLines(AcadServiceContext ctx, CivilDb.Alignment al, AlignmentGeometry geom, StakeoutResult res,
                                              StakeoutInput input, CivilDb.Surface? surface)
        {
            var tr = ctx.Transaction;
            var civil = CivilHelpers.CivilDoc(ctx);
            string groupName = string.IsNullOrWhiteSpace(input.SampleLineGroupName) ? DefaultGroupName(al.Name) : input.SampleLineGroupName!.Trim();
            res.SampleLineGroupName = groupName;

            // Style lấy theo tên từ bản vẽ (đã có sẵn từ template)
            ObjectId styleId = ObjectId.Null, labelStyleId = ObjectId.Null;
            if (!string.IsNullOrWhiteSpace(input.SampleLineStyleName))
            {
                var styles = civil.Styles.SampleLineStyles;
                if (!styles.Contains(input.SampleLineStyleName)) throw new ServiceException("Bản vẽ không có Sample Line Style \"" + input.SampleLineStyleName + "\".");
                styleId = styles[input.SampleLineStyleName];
            }
            if (!string.IsNullOrWhiteSpace(input.LabelStyleName))
            {
                var labels = civil.Styles.LabelStyles.SampleLineLabelStyles.LabelStyles;
                if (!labels.Contains(input.LabelStyleName)) throw new ServiceException("Bản vẽ không có Sample Line Label Style \"" + input.LabelStyleName + "\".");
                labelStyleId = labels[input.LabelStyleName];
            }

            // Nhóm: tìm theo tên trên tuyến, chưa có thì tạo
            ObjectId groupId = ObjectId.Null;
            foreach (ObjectId id in al.GetSampleLineGroupIds())
                if (tr.GetObject(id, OpenMode.ForRead) is CivilDb.SampleLineGroup g && string.Equals(g.Name, groupName, StringComparison.OrdinalIgnoreCase))
                {
                    groupId = id;
                    res.SampleLineGroupName = g.Name;
                    break;
                }
            bool newGroup = groupId.IsNull;
            if (newGroup)
            {
                try { groupId = CivilDb.SampleLineGroup.Create(groupName, al.ObjectId); }
                catch (ArgumentException ex) { throw new ServiceException("Không tạo được Sample Line Group \"" + groupName + "\": " + ex.Message, ex); }
            }
            var group = (CivilDb.SampleLineGroup)tr.GetObject(groupId, OpenMode.ForWrite);

            if (input.ReplaceOld) res.ErasedCount = EraseOld(ctx, al, group, res.Notes);

            var existing = new List<string>();
            foreach (ObjectId id in group.GetSampleLineIds())
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is CivilDb.SampleLine old) existing.Add(old.Name);
            StakeoutBuilder.AssignSampleLineNames(res.Stakes, existing);

            EnsureRegApp(tr, ctx.Database);
            string handle = al.Handle.ToString();
            foreach (var s in res.Stakes)
            {
                Pt2 d;
                try { d = geom.DirectionAt(s.Station, s.Station - (2 * AlignmentGeometry.DirectionStep) >= geom.StartStation); }
                catch (InvalidOperationException) { res.Notes.Add("Bỏ cọc " + s.Name + ": không xác định được hướng tuyến."); continue; }
                double nx = -d.Y, ny = d.X; // pháp tuyến trái
                var pts = new Point2dCollection
                {
                    new Point2d(s.Easting + (nx * input.SwathLeft), s.Northing + (ny * input.SwathLeft)),
                    new Point2d(s.Easting - (nx * input.SwathRight), s.Northing - (ny * input.SwathRight)),
                };
                ObjectId slId;
                try { slId = CivilDb.SampleLine.Create(s.SampleLineName, groupId, pts); }
                catch (ArgumentException ex)
                {
                    res.Notes.Add("Không tạo được Sample Line " + s.SampleLineName + " (" + s.StationText + "): " + ex.Message);
                    continue;
                }
                var sl = (CivilDb.SampleLine)tr.GetObject(slId, OpenMode.ForWrite);
                if (!styleId.IsNull) sl.StyleId = styleId;
                sl.XData = new ResultBuffer(
                    new TypedValue((int)DxfCode.ExtendedDataRegAppName, XDataApp),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, "COC"),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, handle),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, s.Name),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, al.Name),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, res.SampleLineGroupName));
                res.CreatedCount++;
            }

            if (newGroup && !labelStyleId.IsNull)
            {
                try { CivilDb.SampleLineLabelGroup.Create(groupId, labelStyleId); }
                catch (ArgumentException ex) { res.Notes.Add("Không tạo được nhãn Sample Line: " + ex.Message); }
            }

            if (surface != null && input.SampleSurface)
            {
                bool found = false;
                foreach (CivilDb.SectionSource src in group.GetSectionSources())
                {
                    if (src.SourceId != surface.ObjectId) continue;
                    src.IsSampled = true;
                    found = true;
                }
                if (!found) res.Notes.Add("Nhóm \"" + res.SampleLineGroupName + "\" không có nguồn lấy mẫu là mặt \"" + surface.Name + "\".");
            }
        }

        /// <summary>
        /// Xóa cọc YFaster cũ của tuyến: Sample Line có XData trong đúng nhóm, và vạch/chữ cọc của bản trước (không thuộc nhóm nào).
        /// Đối tượng trên layer khóa: giữ lại, có ghi chú.
        /// </summary>
        private static int EraseOld(AcadServiceContext ctx, CivilDb.Alignment al, CivilDb.SampleLineGroup group, List<string> notes)
        {
            var tr = ctx.Transaction;
            string handle = al.Handle.ToString();
            int n = 0, locked = 0;
            var candidates = new List<ObjectId>();
            foreach (ObjectId id in group.GetSampleLineIds()) candidates.Add(id);
            var bt = (BlockTable)tr.GetObject(ctx.Database.BlockTableId, OpenMode.ForRead);
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in ms)
                if (id.ObjectClass.DxfName == "LINE" || id.ObjectClass.DxfName == "TEXT") candidates.Add(id);

            foreach (var id in candidates)
            {
                if (id.IsErased) continue;
                var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                using (var rb = ent.GetXDataForApplication(XDataApp))
                {
                    if (rb == null) continue;
                    var v = rb.AsArray();
                    if (v.Length < 3 || !Equals(v[1].Value, "COC")) continue;
                    bool sameAlignment = Equals(v[2].Value, handle) || (v.Length >= 5 && Equals(v[4].Value, al.Name));
                    bool isSampleLine = ent is CivilDb.SampleLine;
                    if (!sameAlignment) continue;
                    if (isSampleLine && v.Length >= 6 && !string.Equals(v[5].Value as string, group.Name, StringComparison.OrdinalIgnoreCase)) continue;
                    var ltr = (LayerTableRecord)tr.GetObject(ent.LayerId, OpenMode.ForRead);
                    if (ltr.IsLocked) { locked++; continue; }
                    ent.UpgradeOpen();
                    ent.Erase();
                    n++;
                }
            }
            if (locked > 0) notes.Add(locked + " đối tượng cọc cũ nằm trên layer khóa: không xóa.");
            return n;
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
    }
}
