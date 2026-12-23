using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core.Services;
using YFaster.Core.ThoatNuoc;
using AcDb = Autodesk.AutoCAD.DatabaseServices;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.ThoatNuoc
{
    /// <summary>YT_TN_QAQC: soát mạng cống theo ngưỡng TCVN 7957 trong cấu hình. Chỉ đọc.</summary>
    public sealed class PipeCheckService : CommandService<PipeCheckInput, PipeCheckResult>
    {
        public override string CommandName => "YT_TN_QAQC";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override PipeCheckResult Execute(PipeCheckInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var ground = string.IsNullOrWhiteSpace(input.GroundSurfaceName) ? null : CivilHelpers.RequireSurface(ctx, input.GroundSurfaceName, "đất");
            var snap = TnReader.Read(ctx, input.NetworkNames, ground, input.SampleStep);
            // Đọc mới mỗi lần (StandardsProvider giữ cache cả phiên): sửa tệp ghi đè xong chạy lại là có hiệu lực
            var th = TnThresholds.FromConfig(TnStandards.Load());
            var res = PipeNetworkChecker.Check(snap.Pipes, snap.Structures, th, input);
            if (ground == null && input.CheckCover)
                res.Notes.Insert(0, "Cao độ đất lấy theo cao độ nắp giếng hai đầu cống (không chọn mặt).");
            var cmp = input.CheckCover ? TnPipeMath.CoverSourceNote(snap.Pipes, ground == null ? null : input.GroundSurfaceName) : null;
            if (cmp != null) res.Notes.Add(cmp);
            context.Info(res.PipeCount + " cống, " + res.StructureCount + " giếng: " + res.ErrorCount + " lỗi, " + res.WarningCount + " cảnh báo.");
            return res;
        }
    }

    /// <summary>YT_TN_THONGKE: bảng cống, giếng, tổng hợp và khối lượng hào. Chỉ đọc bản vẽ; ghi .xlsx nếu có ExcelPath.</summary>
    public sealed class PipeScheduleService : CommandService<PipeScheduleInput, PipeScheduleResult>
    {
        public override string CommandName => "YT_TN_THONGKE";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override PipeScheduleResult Execute(PipeScheduleInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            var ground = string.IsNullOrWhiteSpace(input.GroundSurfaceName) ? null : CivilHelpers.RequireSurface(ctx, input.GroundSurfaceName, "đất");
            var snap = TnReader.Read(ctx, input.NetworkNames, ground, input.SampleStep);
            PipeScheduleResult res;
            try
            {
                res = PipeSchedule.Build(snap.Pipes, snap.Structures, input.Trench, input.SegmentRules);
            }
            catch (ArgumentException ex)
            {
                throw new ServiceException(ex.Message, ex);
            }
            if (ground == null && (input.Trench?.Compute ?? false))
                res.Notes.Insert(0, "Cao độ đất lấy theo cao độ nắp giếng hai đầu cống (không chọn mặt).");
            // Độ sâu ĐÀO theo mặt chọn (thường mặt tự nhiên); độ sâu CHÔN theo Reference Surface của từng cống (thường mặt thiết kế)
            int onRef = res.Pipes.Count(p => p.MinCoverOnRefSurface);
            string digOn = ground == null ? "cao độ nắp giếng" : "mặt " + input.GroundSurfaceName;
            res.Notes.Add("Độ sâu đào, khối lượng hào tính theo " + digOn + ". Độ sâu chôn (Chôn min) tính theo Reference Surface của từng cống"
                          + (onRef < res.Pipes.Count ? " (" + (res.Pipes.Count - onRef) + " cống chưa gán Reference Surface: tính theo " + digOn + ", không so Civil 3D)" : string.Empty)
                          + "; cột Lệch = Chôn min − Minimum Cover của Civil 3D trên cùng mặt.");
            if (!string.IsNullOrWhiteSpace(input.ExcelPath) && !context.DryRun)
            {
                PipeSchedule.ToWorkbook(res).Save(input.ExcelPath!);
                res.ExcelPath = input.ExcelPath!;
            }
            context.Info(res.Pipes.Count + " cống, tổng " + res.TotalLength.ToString("N2", CultureInfo.CurrentCulture) + " m; "
                         + res.Structures.Count + " giếng.");
            return res;
        }
    }

    /// <summary>YT_TN_GIENG: đánh số lại giếng (và tùy chọn cống). Ghi bản vẽ; DryRun = xem trước.</summary>
    public sealed class StructureNumberingService : CommandService<StructureNumberingInput, StructureNumberingResult>
    {
        public override string CommandName => "YT_TN_GIENG";
        public override CommandAccess Access => CommandAccess.Write;

        protected override StructureNumberingResult Execute(StructureNumberingInput input, ServiceContext context)
        {
            var ctx = CivilHelpers.RequireContext(context, CommandName);
            if (string.IsNullOrWhiteSpace(input.NetworkName)) throw new ServiceException("Chưa chọn mạng cống (NetworkName).");
            var snap = TnReader.Read(ctx, new List<string> { input.NetworkName }, null, 0);

            if (input.ClearNumberedMarks)
            {
                var marked = snap.Structures.Where(s => s.Numbered).ToList();
                var cr = new StructureNumberingResult { Applied = !context.DryRun };
                cr.Notes.Add(marked.Count + " giếng trong mạng " + input.NetworkName + " có dấu \"đã đánh số\"" + (context.DryRun ? "." : ": đã xóa dấu, lần sau đánh số lại từ đầu."));
                if (!context.DryRun)
                    foreach (var s in marked)
                        TnMarks.Clear(ctx.Transaction.GetObject(DrawingHelpers.FromHandle(ctx.Database, s.Handle, "giếng " + s.Name), AcDb.OpenMode.ForWrite));
                context.Info(cr.Notes[0]);
                return cr;
            }

            Func<TnStructure, StationOffset?>? stationOf = null;
            if (input.Mode == NumberingMode.TheoTuyen)
            {
                var al = TnReader.RequireAlignment(ctx, input.AlignmentName);
                stationOf = s =>
                {
                    double st = 0, off = 0;
                    try
                    {
                        al.StationOffset(s.X, s.Y, ref st, ref off);
                        return new StationOffset(st, off);
                    }
                    catch (Exception)
                    {
                        return null; // ngoài phạm vi lý trình
                    }
                };
            }

            StructureNumberingResult res;
            try
            {
                res = StructureNumbering.Plan(snap.Pipes, snap.Structures, input, stationOf);
            }
            catch (ArgumentException ex)
            {
                throw new ServiceException(ex.Message, ex);
            }

            if (context.DryRun)
            {
                context.Info("Xem trước: " + res.ChangedCount + " đối tượng sẽ đổi tên. Chưa ghi bản vẽ.");
                return res;
            }

            Apply(ctx, res.Items.Where(i => !string.Equals(i.OldName, i.NewName, StringComparison.Ordinal)).ToList());
            foreach (var i in res.Items.Where(i => i.Kind == "Giếng"))
                TnMarks.Mark(ctx.Transaction, ctx.Database,
                    ctx.Transaction.GetObject(DrawingHelpers.FromHandle(ctx.Database, i.Handle, "giếng " + i.NewName), AcDb.OpenMode.ForWrite));
            res.Applied = true;
            context.Info("Đã đổi tên " + res.ChangedCount + " đối tượng trong mạng " + input.NetworkName + ". Ctrl+Z để hoàn tác.");
            foreach (var n in res.Notes) context.Warn(n);
            return res;
        }

        /// <summary>Đổi tên 2 bước: tên tạm duy nhất rồi tên mới, để hoán đổi tên (G1 ↔ G2) không bị trùng giữa chừng.</summary>
        private static void Apply(AcadServiceContext ctx, List<RenameItem> items)
        {
            var tr = ctx.Transaction;
            var objs = new List<(AcDb.DBObject Obj, string NewName)>();
            foreach (var i in items)
            {
                var id = DrawingHelpers.FromHandle(ctx.Database, i.Handle, i.Kind.ToLowerInvariant() + " " + i.OldName);
                var o = tr.GetObject(id, AcDb.OpenMode.ForWrite);
                if (!(o is CivilDb.Pipe) && !(o is CivilDb.Structure))
                    throw new ServiceException("Đối tượng " + i.OldName + " không phải cống/giếng Civil 3D.");
                objs.Add((o, i.NewName));
            }
            string tag = "~YT" + DateTime.Now.Ticks.ToString("x", CultureInfo.InvariantCulture) + "_";
            for (int k = 0; k < objs.Count; k++) SetName(objs[k].Obj, tag + k.ToString(CultureInfo.InvariantCulture));
            foreach (var (o, name) in objs) SetName(o, name);
        }

        private static void SetName(AcDb.DBObject o, string name)
        {
            if (o is CivilDb.Pipe p) p.Name = name;
            else if (o is CivilDb.Structure s) s.Name = name;
        }
    }
}
