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

        /// <summary>Tình trạng cọc của tuyến để hiện trong hộp thoại: số Sample Line YFaster và tổng Sample Line trong mọi nhóm.</summary>
        public static string StakeStatus(Transaction tr, CivilDb.Alignment al)
        {
            int ours = 0, total = 0, groups = 0;
            foreach (ObjectId gid in al.GetSampleLineGroupIds())
            {
                if (!(tr.GetObject(gid, OpenMode.ForRead) is CivilDb.SampleLineGroup g)) continue;
                groups++;
                foreach (ObjectId id in g.GetSampleLineIds())
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is CivilDb.SampleLine sl)) continue;
                    total++;
                    if (StakeXData.Read(sl) != null) ours++;
                }
            }
            if (groups == 0 || total == 0) return YFaster.UI.Forms.StakeoutFormChoices.NotStaked;
            return ours > 0 ? "Đã rải " + ours + " cọc" + (total > ours ? " (+" + (total - ours) + " tay)" : string.Empty)
                            : total + " Sample Line (tay)";
        }

        /// <summary>Nhóm Sample Line theo tên; tên rỗng = nhóm "&lt;tuyến&gt; - Cọc", không có thì nhóm có cọc YFaster, rồi nhóm đầu tiên.</summary>
        public static CivilDb.SampleLineGroup? FindGroup(Transaction tr, CivilDb.Alignment al, string? name)
        {
            var groups = new List<CivilDb.SampleLineGroup>();
            foreach (ObjectId id in al.GetSampleLineGroupIds())
                if (tr.GetObject(id, OpenMode.ForRead) is CivilDb.SampleLineGroup g) groups.Add(g);
            if (!string.IsNullOrWhiteSpace(name))
                return groups.FirstOrDefault(g => string.Equals(g.Name, name!.Trim(), StringComparison.OrdinalIgnoreCase));
            return groups.FirstOrDefault(g => string.Equals(g.Name, StakeoutService.DefaultGroupName(al.Name), StringComparison.OrdinalIgnoreCase))
                   ?? groups.FirstOrDefault(g => StakeXData.ReadGroup(g) != null)
                   ?? groups.FirstOrDefault();
        }

        public static CivilDb.Profile? FindProfile(Transaction tr, CivilDb.Alignment al, string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            foreach (ObjectId id in al.GetProfileIds())
                if (tr.GetObject(id, OpenMode.ForRead) is CivilDb.Profile p && string.Equals(p.Name, name!.Trim(), StringComparison.OrdinalIgnoreCase))
                    return p;
            return null;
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

    /// <summary>YT_GT_COC: rải cọc thành Sample Line trên một hoặc nhiều tuyến.</summary>
    public sealed class StakeoutService : CommandService<StakeoutInput, StakeoutBatchResult>
    {
        /// <summary>Tên ứng dụng XData đánh dấu đối tượng do YFaster Giao thông tạo.</summary>
        public const string XDataApp = "YT_GT";

        public override string CommandName => "YT_GT_COC";
        public override CommandAccess Access => CommandAccess.Write;

        /// <summary>Báo tiến trình (tuyến thứ i từ 0, tổng số tuyến, tên tuyến) cho thanh tiến trình của hộp thoại. Không bắt buộc.</summary>
        public Action<int, int, string>? Progress { get; set; }

        /// <summary>Chi tiết lỗi từng cọc (loại lỗi Civil 3D, lý trình, tọa độ) để ghi tệp nhật ký chẩn đoán. Không vào kết quả JSON.</summary>
        public List<string> Diagnostics { get; } = new List<string>();

        protected override StakeoutBatchResult Execute(StakeoutInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var targets = input.EffectiveTargets();
            if (targets.Count == 0) throw new ServiceException("Chưa chọn tuyến nào để rải cọc (Alignments).");
            if (input.CreateSampleLines && (!(input.SwathLeft >= 0) || !(input.SwathRight >= 0) || input.SwathLeft + input.SwathRight <= 0))
                throw new ServiceException("Bề rộng lấy mẫu trái/phải phải ≥ 0 và tổng > 0.");

            // Kiểm tra chung trước khi sửa bản vẽ: mặt, style có trong bản vẽ (tuyến kiểm tra trong vòng lặp: tuyến thiếu chỉ bỏ tuyến đó)
            CivilDb.Surface? surface = string.IsNullOrWhiteSpace(input.SurfaceName) ? null : CivilHelpers.RequireSurface(ctx, input.SurfaceName, "tự nhiên");
            var styles = input.CreateSampleLines ? ResolveStyles(ctx, input) : default;

            var batch = new StakeoutBatchResult();
            batch.Notes.AddRange(StakeoutBuilder.ExtraNotes(input));

            // Cọc nút giao tự phát sinh (chạy headless/AI; hộp thoại tìm trước rồi gửi vào ExtraStakes để người dùng xem, xóa)
            var auto = new List<ExtraStake>();
            if (input.AutoIntersections || input.AutoCurbReturns)
            {
                try
                {
                    auto = JunctionReader.Find(ctx, input, targets.Select(t => t.AlignmentName), batch.Notes);
                    context.Info("Tự phát sinh " + auto.Count + " cọc nút giao/bó vỉa.");
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Autodesk.AutoCAD.Runtime.Exception)
                {
                    batch.Notes.Add("Không tìm được cọc nút giao (" + ex.Message + "): rải cọc không có cọc nút giao tự động.");
                }
            }
            for (int k = 0; k < targets.Count; k++)
            {
                Progress?.Invoke(k, targets.Count, targets[k].AlignmentName);
                StakeoutResult res;
                try
                {
                    var al = AlignmentReader.RequireAlignment(ctx, targets[k].AlignmentName);
                    var extras = StakeoutBuilder.ExtrasFor(input, al.Name)
                        .Concat(auto.Where(x => string.Equals(x.AlignmentName, al.Name, StringComparison.OrdinalIgnoreCase))).ToList();
                    res = StakeOne(ctx, al, targets[k], input, surface, styles, extras, Diagnostics);
                }
                catch (ServiceException ex) when (targets.Count > 1)
                {
                    batch.Notes.Add("Bỏ tuyến \"" + targets[k].AlignmentName + "\": " + ex.Message);
                    continue;
                }
                catch (Exception ex) when (targets.Count > 1 && (ex is ArgumentException || ex is InvalidOperationException
                                                                 || ex is Autodesk.AutoCAD.Runtime.Exception))
                {
                    // Lỗi giữa chừng của Civil 3D (layer khóa, đối tượng đang mở...): giữ kết quả các tuyến khác
                    Log.Error("YT_GT_COC: tuyến " + targets[k].AlignmentName, ex);
                    batch.Notes.Add("Tuyến \"" + targets[k].AlignmentName + "\" lỗi giữa chừng (" + ex.Message
                                    + "): có thể còn Sample Line dở trong nhóm, hãy rải lại riêng tuyến này.");
                    continue;
                }
                batch.Alignments.Add(res);
                if (res.FailedCount > 0 && res.CreatedCount == 0 && input.CreateSampleLines && !context.DryRun)
                    batch.Notes.Add("Tuyến \"" + res.AlignmentName + "\": KHÔNG tạo được Sample Line nào (" + res.FailedCount + " cọc). Xem ghi chú của tuyến.");
                batch.StakeCount += res.Stakes.Count;
                batch.CreatedCount += res.CreatedCount;
                context.Info("Tuyến " + res.AlignmentName + ": " + res.Stakes.Count + " cọc, " + res.CurveCount + " đường cong"
                             + (input.CreateSampleLines && !context.DryRun
                                ? ", tạo " + res.CreatedCount + " Sample Line trong nhóm \"" + res.SampleLineGroupName + "\""
                                  + (res.ErasedCount > 0 ? " (xóa " + res.ErasedCount + " cọc cũ)" : string.Empty)
                                : string.Empty) + ".");
                foreach (var n in res.Notes) context.Warn(res.AlignmentName + ": " + n);
            }
            if (context.DryRun) context.Info("Xem trước: không tạo Sample Line.");
            if (targets.Count > 1)
            {
                int ok = batch.Alignments.Count(a => !input.CreateSampleLines || context.DryRun || a.FailedCount == 0);
                context.Info("Tổng: " + ok + "/" + targets.Count + " tuyến đủ cọc, " + batch.StakeCount + " cọc, tạo " + batch.CreatedCount + " Sample Line.");
            }
            foreach (var n in batch.Notes) context.Warn(n);
            return batch;
        }

        private static StakeoutResult StakeOne(AcadServiceContext ctx, CivilDb.Alignment al, StakeoutTarget target, StakeoutInput input,
                                               CivilDb.Surface? surface, (ObjectId Style, ObjectId Label) styles, List<ExtraStake> extras,
                                               List<string> diagnostics)
        {
            var tr = ctx.Transaction;
            var res = new StakeoutResult { AlignmentName = al.Name, StartStation = al.StartingStation, EndStation = al.EndingStation };
            var geom = AlignmentReader.Read(al, res.Notes);
            var curves = CurveGrouper.Group(geom.Segments);
            res.CurveCount = curves.Count;
            try
            {
                res.Stakes = StakeoutBuilder.Build(geom.StartStation, geom.EndStation, curves, input, res.Notes, extras);
            }
            catch (ArgumentException ex)
            {
                throw new ServiceException(ex.Message, ex);
            }

            CivilDb.Profile? profile = string.IsNullOrWhiteSpace(target.ProfileName) ? null : AlignmentReader.RequireProfile(tr, al, target.ProfileName!);
            res.ProfileName = profile?.Name ?? string.Empty;
            StakeElevations.Fill(s => geom.PointAt(s), res, profile, surface);

            if (ctx.DryRun || !input.CreateSampleLines) return res;
            CreateSampleLines(ctx, al, geom, res, target, input, surface, styles, diagnostics);
            return res;
        }

        /// <summary>Style và label style theo tên trong bản vẽ (nạp từ template). Thiếu → ServiceException trước khi sửa bản vẽ.</summary>
        private static (ObjectId Style, ObjectId Label) ResolveStyles(AcadServiceContext ctx, StakeoutInput input)
        {
            var civil = CivilHelpers.CivilDoc(ctx);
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
            return (styleId, labelStyleId);
        }

        /// <summary>Tên mặc định của nhóm Sample Line cọc.</summary>
        public static string DefaultGroupName(string alignmentName) => alignmentName + " - Cọc";

        private static void CreateSampleLines(AcadServiceContext ctx, CivilDb.Alignment al, AlignmentGeometry geom, StakeoutResult res,
                                              StakeoutTarget target, StakeoutInput input, CivilDb.Surface? surface, (ObjectId Style, ObjectId Label) styles,
                                              List<string> diagnostics)
        {
            var tr = ctx.Transaction;
            string groupName = string.IsNullOrWhiteSpace(target.SampleLineGroupName) ? DefaultGroupName(al.Name) : target.SampleLineGroupName!.Trim();
            res.SampleLineGroupName = groupName;

            // Nhóm: tìm theo tên trên tuyến, chưa có thì tạo
            ObjectId groupId = ObjectId.Null;
            foreach (ObjectId id in al.GetSampleLineGroupIds())
                if (tr.GetObject(id, OpenMode.ForRead) is CivilDb.SampleLineGroup g && string.Equals(g.Name, groupName, StringComparison.OrdinalIgnoreCase))
                {
                    groupId = id;
                    res.SampleLineGroupName = g.Name;
                    break;
                }
            if (groupId.IsNull)
            {
                try { groupId = CivilDb.SampleLineGroup.Create(groupName, al.ObjectId); }
                catch (ArgumentException ex) { throw new ServiceException("Không tạo được Sample Line Group \"" + groupName + "\": " + ex.Message, ex); }
            }
            var group = (CivilDb.SampleLineGroup)tr.GetObject(groupId, OpenMode.ForWrite);

            // Style mặc định của nhóm: Sample Line tạo sau (kể cả tạo tay trong Civil 3D) theo đúng style đã chọn
            if (!styles.Style.IsNull) TrySet(() => group.DefaultSamplineStyleId = styles.Style, "style mặc định của nhóm", res.Notes);
            if (input.RemoveLabels) TrySet(() => group.DefaultSamplineLabelStyleId = ObjectId.Null, "bỏ label style mặc định của nhóm", res.Notes);
            else if (!styles.Label.IsNull) TrySet(() => group.DefaultSamplineLabelStyleId = styles.Label, "label style mặc định của nhóm", res.Notes);

            EnsureRegApp(tr, ctx.Database);
            if (input.ReplaceOld) res.ErasedCount = EraseOld(ctx, al, group, res.Notes);

            // Tên Sample Line phải duy nhất trong cả bản vẽ (mọi nhóm, mọi tuyến), không chỉ trong nhóm
            var existing = new List<string>();
            foreach (ObjectId aid in CivilHelpers.CivilDoc(ctx).GetAlignmentIds())
            {
                if (!(tr.GetObject(aid, OpenMode.ForRead) is CivilDb.Alignment any)) continue;
                foreach (ObjectId gid in any.GetSampleLineGroupIds())
                {
                    if (gid.IsErased || !(tr.GetObject(gid, OpenMode.ForRead) is CivilDb.SampleLineGroup g)) continue;
                    foreach (ObjectId id in g.GetSampleLineIds())
                        if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is CivilDb.SampleLine old) existing.Add(old.Name);
                }
            }
            StakeoutBuilder.AssignSampleLineNames(res.Stakes, existing, al.Name, input.SampleLineNameWithAlignment);
            var used = new HashSet<string>(existing.Concat(res.Stakes.Select(x => x.SampleLineName)), StringComparer.OrdinalIgnoreCase);

            string handle = al.Handle.ToString();
            string? firstError = null;
            var fallbacks = new Dictionary<string, int>();
            foreach (var s in res.Stakes)
            {
                Pt2 d;
                try { d = geom.DirectionAt(s.Station, s.Station - (2 * AlignmentGeometry.DirectionStep) >= geom.StartStation); }
                catch (InvalidOperationException) { res.Notes.Add("Bỏ cọc " + s.Name + ": không xác định được hướng tuyến."); res.FailedCount++; continue; }
                ObjectId slId = CreateSampleLine(groupId, s, d, input, al.Name, used, diagnostics, ref firstError, out string? how);
                if (slId.IsNull)
                {
                    res.FailedCount++;
                    continue;
                }
                if (how != null) fallbacks[how] = fallbacks.TryGetValue(how, out int c) ? c + 1 : 1;
                var sl = (CivilDb.SampleLine)tr.GetObject(slId, OpenMode.ForWrite);
                if (!styles.Style.IsNull) sl.StyleId = styles.Style;
                sl.XData = new ResultBuffer(
                    new TypedValue((int)DxfCode.ExtendedDataRegAppName, XDataApp),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, "COC"),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, handle),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, s.Name),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, al.Name),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, res.SampleLineGroupName),
                    new TypedValue((int)DxfCode.ExtendedDataInteger32, (int)s.Kind),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, s.SampleLineName));
                res.CreatedCount++;
            }
            if (res.FailedCount > 0)
                res.Notes.Add("Không tạo được " + res.FailedCount + "/" + res.Stakes.Count + " Sample Line. Lỗi Civil 3D đầu tiên: " + firstError);
            foreach (var f in fallbacks)
                res.Notes.Add(f.Value + " cọc tạo bằng cách dự phòng \"" + f.Key + "\" (cách thường bị Civil 3D từ chối).");

            ApplyLabels(tr, group, styles.Label, input.RemoveLabels, res.Notes);

            // Ghi trắc dọc/mặt đã dùng vào nhóm: YT_GT_BANGCOC đọc lại làm mặc định
            group.XData = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, XDataApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "NHOM"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, res.ProfileName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, surface?.Name ?? string.Empty));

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
        /// Tạo Sample Line của một cọc. Civil 3D (SampleLine.Create) từ chối khi không chiếu vuông góc được đầu mút về tuyến (bề rộng
        /// lớn hơn bán kính cong, sát đầu/cuối tuyến) hoặc tên không hợp lệ: thử lần lượt các cách dự phòng, ghi lỗi chi tiết
        /// vào <paramref name="diagnostics"/>. Trả ObjectId.Null nếu mọi cách đều lỗi; <paramref name="how"/> = cách dự phòng đã dùng.
        /// </summary>
        private static ObjectId CreateSampleLine(ObjectId groupId, StakeRow s, Pt2 d, StakeoutInput input, string alignmentName,
                                                 HashSet<string> used, List<string> diagnostics, ref string? firstError, out string? how)
        {
            how = null;
            double nx = -d.Y, ny = d.X; // pháp tuyến trái
            Point2d P(double off) => new Point2d(s.Easting + (nx * off), s.Northing + (ny * off));
            Point2dCollection Pts(double left, double right) => new Point2dCollection { P(left), P(-right) };
            double l5 = Math.Min(input.SwathLeft, 5), r5 = Math.Min(input.SwathRight, 5);
            string name = s.SampleLineName;
            // Tên dự phòng: bỏ ký tự lạ, không trùng tên đã có trong nhóm
            string safe = new string(name.Select(ch => char.IsLetterOrDigit(ch) || ch == ' ' || ch == '-' || ch == '_' || ch == '.' ? ch : '_').ToArray()).Trim();
            if (safe.Length == 0) safe = "Coc";
            string renamed = safe + "_YT";
            for (int k = 2; used.Contains(renamed); k++) renamed = safe + "_YT" + k.ToString(CultureInfo.InvariantCulture);
            var attempts = new List<(string? How, Func<ObjectId> Make)>
            {
                (null, () => CivilDb.SampleLine.Create(name, groupId, Pts(input.SwathLeft, input.SwathRight))),
                ("3 điểm qua tim", () => CivilDb.SampleLine.Create(name, groupId, new Point2dCollection { P(input.SwathLeft), P(0), P(-input.SwathRight) })),
                ("đổi tên", () => CivilDb.SampleLine.Create(renamed, groupId, Pts(input.SwathLeft, input.SwathRight))),
                ("bề rộng 5 m", () => CivilDb.SampleLine.Create(name, groupId, Pts(l5, r5))),
                ("tạo theo lý trình", () => CivilDb.SampleLine.Create(name, groupId, s.Station)),
            };
            foreach (var a in attempts)
            {
                if (a.How == "bề rộng 5 m" && (l5 + r5 <= 0 || (l5 >= input.SwathLeft && r5 >= input.SwathRight))) continue;
                try
                {
                    var id = a.Make();
                    if (id.IsNull) continue;
                    how = a.How;
                    if (how == "đổi tên")
                    {
                        s.SampleLineName = renamed;
                        used.Add(renamed);
                    }
                    return id;
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
                {
                    string msg = ex.GetType().Name + ": " + ex.Message;
                    diagnostics.Add(alignmentName + " | " + name + " | " + s.StationText + " | " + (a.How ?? "2 điểm")
                                    + " | E=" + s.Easting.ToString("0.000", CultureInfo.InvariantCulture)
                                    + " N=" + s.Northing.ToString("0.000", CultureInfo.InvariantCulture)
                                    + " hướng=(" + d.X.ToString("0.0000", CultureInfo.InvariantCulture) + "," + d.Y.ToString("0.0000", CultureInfo.InvariantCulture)
                                    + ") | " + msg);
                    if (firstError == null) firstError = msg + " (cọc " + name + ", " + s.StationText + ")";
                }
            }
            return ObjectId.Null;
        }

        /// <summary>
        /// Nhãn của nhóm: có label style → đổi mọi nhóm nhãn đang có sang style đó (chưa có thì tạo); <paramref name="remove"/> → xóa nhãn
        /// của nhóm; không chọn gì → giữ nguyên. Sửa lỗi bản trước: rải lại trên nhóm đã có thì nhãn giữ style cũ.
        /// </summary>
        private static void ApplyLabels(Transaction tr, CivilDb.SampleLineGroup group, ObjectId labelStyleId, bool remove, List<string> notes)
        {
            if (!remove && labelStyleId.IsNull) return;
            var labelGroups = new List<ObjectId>();
            try
            {
                foreach (ObjectId id in group.GetAvailableSampleLineLabelGroupIds())
                    if (!id.IsErased) labelGroups.Add(id);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Autodesk.AutoCAD.Runtime.Exception)
            {
                notes.Add("Không đọc được nhãn của nhóm: " + ex.Message);
            }

            int changed = 0, erased = 0;
            foreach (var id in labelGroups)
            {
                if (!(tr.GetObject(id, OpenMode.ForWrite) is CivilDb.SampleLineLabelGroup lg)) continue;
                if (remove)
                {
                    lg.Erase();
                    erased++;
                }
                else if (lg.StyleId != labelStyleId)
                {
                    lg.StyleId = labelStyleId;
                    changed++;
                }
            }

            if (!remove && labelGroups.Count == 0)
            {
                try { CivilDb.SampleLineLabelGroup.Create(group.ObjectId, labelStyleId); }
                catch (ArgumentException ex) { notes.Add("Không tạo được nhãn Sample Line: " + ex.Message); }
            }
            if (changed > 0) notes.Add("Đổi " + changed + " nhóm nhãn sang label style mới.");
            if (erased > 0) notes.Add("Xóa " + erased + " nhóm nhãn (đã chọn xóa nhãn).");
        }

        private static void TrySet(Action set, string what, List<string> notes)
        {
            try { set(); }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Autodesk.AutoCAD.Runtime.Exception)
            {
                notes.Add("Không đặt được " + what + ": " + ex.Message);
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
            int n = 0, locked = 0, renamed = 0;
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
                    if (ent is CivilDb.SampleLine old && StakeXData.Read(old) is StakeXData.Stake sx && StakeXData.Renamed(old.Name, sx)) renamed++;
                    ent.UpgradeOpen();
                    ent.Erase();
                    n++;
                }
            }
            if (locked > 0) notes.Add(locked + " đối tượng cọc cũ nằm trên layer khóa: không xóa.");
            if (renamed > 0) notes.Add(renamed + " cọc YFaster đã bị đổi tên tay được xóa và tạo lại theo tên chuẩn.");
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

    /// <summary>XData "YT_GT" trên Sample Line cọc và trên nhóm Sample Line.</summary>
    internal static class StakeXData
    {
        /// <summary>Dữ liệu cọc YFaster trên Sample Line, null nếu Sample Line người dùng tự tạo.</summary>
        public sealed class Stake
        {
            public string AlignmentHandle = string.Empty;
            public string StakeName = string.Empty;
            public string AlignmentName = string.Empty;
            public string GroupName = string.Empty;
            public StakeKind? Kind;
            public string SampleLineName = string.Empty;
        }

        public static Stake? Read(Entity ent)
        {
            using (var rb = ent.GetXDataForApplication(StakeoutService.XDataApp))
            {
                if (rb == null) return null;
                var v = rb.AsArray();
                if (v.Length < 4 || !Equals(v[1].Value, "COC")) return null;
                var s = new Stake
                {
                    AlignmentHandle = v[2].Value as string ?? string.Empty,
                    StakeName = v[3].Value as string ?? string.Empty,
                    AlignmentName = v.Length > 4 ? v[4].Value as string ?? string.Empty : string.Empty,
                    GroupName = v.Length > 5 ? v[5].Value as string ?? string.Empty : string.Empty,
                    SampleLineName = v.Length > 7 ? v[7].Value as string ?? string.Empty : string.Empty,
                };
                if (v.Length > 6 && v[6].Value is int k && Enum.IsDefined(typeof(StakeKind), k)) s.Kind = (StakeKind)k;
                return s;
            }
        }

        /// <summary>
        /// Sample Line đã bị người dùng đổi tên so với lúc YFaster tạo. XData bản cũ (chưa ghi tên Sample Line): chấp nhận tên cọc
        /// và dạng có hậu tố duy nhất "H1 (Km1)", "C5_2".
        /// </summary>
        public static bool Renamed(string sampleLineName, Stake x)
        {
            if (x.SampleLineName.Length > 0) return !string.Equals(sampleLineName, x.SampleLineName, StringComparison.Ordinal);
            return !(string.Equals(sampleLineName, x.StakeName, StringComparison.Ordinal)
                     || sampleLineName.StartsWith(x.StakeName + " (", StringComparison.Ordinal)
                     || sampleLineName.StartsWith(x.StakeName + "_", StringComparison.Ordinal));
        }

        /// <summary>(trắc dọc, mặt) đã dùng khi rải cọc vào nhóm; null nếu nhóm không do YT_GT_COC ghi.</summary>
        public static (string Profile, string Surface)? ReadGroup(Entity group)
        {
            using (var rb = group.GetXDataForApplication(StakeoutService.XDataApp))
            {
                if (rb == null) return null;
                var v = rb.AsArray();
                if (v.Length < 4 || !Equals(v[1].Value, "NHOM")) return null;
                return (v[2].Value as string ?? string.Empty, v[3].Value as string ?? string.Empty);
            }
        }
    }

    /// <summary>Điền tọa độ, cao độ TN (mặt), cao độ TK (trắc dọc) và đào/đắp cho các cọc của một tuyến.</summary>
    internal static class StakeElevations
    {
        public static void Fill(Func<double, Pt2> pointAt, StakeoutResult res, CivilDb.Profile? profile, CivilDb.Surface? surface)
        {
            var sampler = surface == null ? null : CivilHelpers.Sampler(surface);
            int noEg = 0, noFg = 0;
            foreach (var s in res.Stakes)
            {
                var p = pointAt(s.Station);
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
            if (noEg > 0) res.Notes.Add(noEg + " cọc nằm ngoài mặt \"" + surface!.Name + "\": không có cao độ tự nhiên.");
            if (noFg > 0) res.Notes.Add(noFg + " cọc nằm ngoài phạm vi trắc dọc \"" + profile!.Name + "\": không có cao độ thiết kế.");
        }

        private static double? ProfileElevation(CivilDb.Profile profile, double station)
        {
            if (station < profile.StartingStation - 1e-6 || station > profile.EndingStation + 1e-6) return null;
            try { return profile.ElevationAt(station); }
            catch (Exception) { return null; } // ngoài phạm vi / trắc dọc có khoảng trống
        }
    }

    /// <summary>
    /// YT_GT_BANGCOC: đọc lại Sample Line đã chốt (gồm cọc người dùng dời, thêm, đổi tên) của các tuyến, lập bảng tọa độ + cao độ.
    /// Chỉ đọc.
    /// </summary>
    public sealed class StakeExportService : CommandService<StakeExportInput, StakeExportResult>
    {
        public override string CommandName => "YT_GT_BANGCOC";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        /// <summary>Báo tiến trình (tuyến thứ i từ 0, tổng số tuyến, tên tuyến). Không bắt buộc.</summary>
        public Action<int, int, string>? Progress { get; set; }

        protected override StakeExportResult Execute(StakeExportInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var tr = ctx.Transaction;
            var targets = (input.Alignments ?? new List<StakeExportTarget>()).Where(t => t != null && !string.IsNullOrWhiteSpace(t.AlignmentName))
                .GroupBy(t => t.AlignmentName.Trim(), StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            if (targets.Count == 0)
                targets = AlignmentReader.All(ctx).Where(a => a.GetSampleLineGroupIds().Count > 0)
                                                  .Select(a => new StakeExportTarget { AlignmentName = a.Name }).ToList();
            if (targets.Count == 0) throw new ServiceException("Chưa có tuyến nào có nhóm Sample Line (chạy YT_GT_COC trước).");
            CivilDb.Surface? surface = string.IsNullOrWhiteSpace(input.SurfaceName) ? null : CivilHelpers.RequireSurface(ctx, input.SurfaceName, "tự nhiên");

            var res = new StakeExportResult();
            for (int k = 0; k < targets.Count; k++)
            {
                var t = targets[k];
                Progress?.Invoke(k, targets.Count, t.AlignmentName);
                CivilDb.Alignment al;
                try { al = AlignmentReader.RequireAlignment(ctx, t.AlignmentName); }
                catch (ServiceException) when (targets.Count > 1)
                {
                    res.Notes.Add("Bỏ tuyến \"" + t.AlignmentName + "\": không còn trong bản vẽ.");
                    continue;
                }
                var group = AlignmentReader.FindGroup(tr, al, t.SampleLineGroupName);
                if (group == null)
                {
                    res.Notes.Add("Bỏ tuyến \"" + al.Name + "\": không có nhóm Sample Line" + (string.IsNullOrWhiteSpace(t.SampleLineGroupName) ? "." : " \"" + t.SampleLineGroupName + "\"."));
                    continue;
                }
                var one = new StakeoutResult
                {
                    AlignmentName = al.Name, StartStation = al.StartingStation, EndStation = al.EndingStation, SampleLineGroupName = group.Name,
                };
                string? profileName = t.ProfileName ?? StakeXData.ReadGroup(group)?.Profile;
                var profile = AlignmentReader.FindProfile(tr, al, profileName);
                if (profile == null && !string.IsNullOrWhiteSpace(profileName)) one.Notes.Add("Không có trắc dọc \"" + profileName + "\": bỏ cao độ thiết kế.");
                one.ProfileName = profile?.Name ?? string.Empty;
                try
                {
                    one.CurveCount = CurveGrouper.Group(AlignmentReader.Read(al, one.Notes).Segments).Count;
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is ServiceException)
                {
                    one.Notes.Add("Không đọc được đường cong: " + ex.Message);
                }

                var rows = new List<StakeRow>();
                int outside = 0;
                foreach (ObjectId id in group.GetSampleLineIds())
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is CivilDb.SampleLine sl)) continue;
                    double sta = sl.Station;
                    if (sta < al.StartingStation - 1e-6 || sta > al.EndingStation + 1e-6) { outside++; continue; }
                    var x = StakeXData.Read(sl);
                    rows.Add(new StakeRow
                    {
                        Station = sta,
                        Name = x != null && !StakeXData.Renamed(sl.Name, x) ? x.StakeName : sl.Name,
                        Kind = x == null ? StakeKind.SampleLine : x.Kind ?? StakeoutBuilder.GuessKind(x.StakeName),
                        Note = x == null ? "Sample Line thêm tay" : string.Empty,
                    });
                }
                if (outside > 0) one.Notes.Add(outside + " Sample Line ngoài phạm vi lý trình tuyến: bỏ.");
                one.Stakes = StakeoutBuilder.Renumber(rows, al.StartingStation);
                StakeElevations.Fill(s =>
                {
                    double e = 0, n = 0;
                    al.PointLocation(s, 0.0, ref e, ref n);
                    return new Pt2(e, n);
                }, one, profile, surface);
                res.Alignments.Add(one);
                res.StakeCount += one.Stakes.Count;
            }

            if (!context.DryRun && !string.IsNullOrWhiteSpace(input.ExcelPath))
            {
                StakeTable.ToWorkbook(res.Alignments).Save(input.ExcelPath!);
                res.ExcelPath = input.ExcelPath!;
            }
            context.Info(res.Alignments.Count + " tuyến, " + res.StakeCount + " cọc.");
            foreach (var a in res.Alignments)
                foreach (var n in a.Notes) context.Warn(a.AlignmentName + ": " + n);
            foreach (var n in res.Notes) context.Warn(n);
            return res;
        }
    }
}
