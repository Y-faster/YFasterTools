using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Core.CapDien;
using YFaster.Core.Export;
using YFaster.Core.Services;

namespace YFaster.AutoCAD.CapDien
{
    /// <summary>YT_CD_CAP: chiều dài cáp có dự phòng. Chỉ đọc bản vẽ; ghi .xlsx nếu có ExcelPath.</summary>
    public sealed class CableLengthService : CommandService<CableInput, CableResult>
    {
        public override string CommandName => "YT_CD_CAP";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override CableResult Execute(CableInput input, ServiceContext context)
        {
            var ctx = CdReader.Require(context, CommandName);
            var res = Compute(ctx, input);
            res.ExcelPath = CdExcel.Write(context, input.ExcelPath, () => CableCalculator.ToWorkbook(res));
            foreach (string w in res.Warnings) context.Warn(w);
            context.Info(res.Cables.Count + " đường cáp, tổng " + res.TotalLength.ToString("N1", CultureInfo.CurrentCulture) + " m.");
            return res;
        }

        internal static CableResult Compute(AcadServiceContext ctx, CableInput input)
        {
            input.Layers ??= new List<CableLayerSpec>();
            var catalog = DeviceCatalog.Index(CdStore.Devices(), input.Devices);
            var nodes = CdReader.Nodes(ctx, catalog);
            int failed = 0;
            var all = CdReader.Paths(ctx, CdReader.Ids(ctx, input.Handles), ref failed);
            var trench = new HashSet<string>((input.TrenchLayers ?? new List<string>()).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()), StringComparer.OrdinalIgnoreCase);
            var trenches = all.Where(p => trench.Contains(p.Layer)).ToList();
            var paths = all.Where(p => !trench.Contains(p.Layer)).ToList();
            bool selected = input.Handles != null && input.Handles.Any(h => !string.IsNullOrWhiteSpace(h));
            // Quét cả bản vẽ: đường chưa có loại cáp chỉ báo khi có đầu nối vào cột hoặc tủ (có thể là cáp bị quên gán); đường khác không phải cáp
            if (!selected)
                paths = paths.Where(p => CableCalculator.EffectiveSpec(p, input.Layers) != null
                                         || (p.Points.Count > 1 && nodes.Any(n => Near(n, p.Points[0], input.Tolerance) || Near(n, p.Points[p.Points.Count - 1], input.Tolerance)))).ToList();

            CableResult res;
            try
            {
                res = CableCalculator.Build(paths, nodes, trenches, input);
            }
            catch (ArgumentException ex)
            {
                throw new ServiceException(ex.Message, ex);
            }
            if (failed > 0) res.Warnings.Add(failed + " đường có hình học lỗi (các đỉnh trùng nhau), không đọc được.");
            if (res.Cables.Count == 0) res.Notes.Add("Không có đường nào có loại cáp. Khai loại cáp theo layer, hoặc gán cho từng đường.");
            if (nodes.Count == 0) res.Notes.Add("Bản vẽ chưa có cột, tủ nào được khai báo, nên không có đầu cáp nào được nối.");
            if (selected && trench.Count > 0 && trenches.Count == 0) res.Notes.Add("Phần đã chọn không có đường nào trên layer hào.");
            return res;
        }

        private static bool Near(CableNode n, Core.Geometry.Pt2 p, double tol)
            => ((n.X - p.X) * (n.X - p.X)) + ((n.Y - p.Y) * (n.Y - p.Y)) <= tol * tol;
    }

    /// <summary>YT_CD_GANCAP: gán hoặc xóa loại cáp riêng của từng đường (ghi XData).</summary>
    public sealed class CableAssignService : CommandService<CableAssignInput, CableAssignResult>
    {
        public override string CommandName => "YT_CD_GANCAP";
        public override CommandAccess Access => CommandAccess.Write;

        protected override CableAssignResult Execute(CableAssignInput input, ServiceContext context)
        {
            var ctx = CdReader.Require(context, CommandName);
            if (input.Handles == null || input.Handles.Count == 0) throw new ServiceException("Chưa chọn đường nào.");
            var spec = input.Spec ?? new CableSpec();
            if (!input.Clear)
            {
                if (spec.IsEmpty) throw new ServiceException("Nhập loại cáp hoặc tiết diện.");
                if (spec.Strands < 1 || spec.Strands > 100) throw new ServiceException("Số sợi phải từ 1 đến 100.");
                CdXData.CheckText(spec.CableType, "Loại cáp");
                CdXData.CheckText(spec.Section, "Tiết diện");
                CdXData.CheckText(spec.Conduit, "Ống luồn");
            }
            var res = new CableAssignResult();
            foreach (var id in CdReader.Ids(ctx, input.Handles))
            {
                if (!(ctx.Transaction.GetObject(id, OpenMode.ForRead) is Curve c) || CdLayers.IsLocked(ctx.Transaction, c)) { res.Skipped++; continue; }
                if (input.Clear && CdXData.ReadCable(c) == null) continue;
                c.UpgradeOpen();
                if (input.Clear) CdXData.Clear(c);
                else CdXData.WriteCable(ctx.Transaction, ctx.Database, c, spec);
                res.Count++;
            }
            if (res.Skipped > 0) context.Warn(res.Skipped + " đối tượng bị bỏ: không phải đường, hoặc nằm trên layer khóa.");
            context.Info((input.Clear ? "Đã xóa loại cáp gán riêng của " : "Đã gán loại cáp cho ") + res.Count + " đường.");
            return res;
        }
    }

    /// <summary>YT_CD_THONGKE: thiết bị, vật tư đi kèm, công suất đặt, bảng cáp. Chỉ đọc bản vẽ; ghi .xlsx nếu có ExcelPath.</summary>
    public sealed class DeviceScheduleService : CommandService<DeviceScheduleInput, DeviceScheduleResult>
    {
        public override string CommandName => "YT_CD_THONGKE";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override DeviceScheduleResult Execute(DeviceScheduleInput input, ServiceContext context)
        {
            var ctx = CdReader.Require(context, CommandName);
            var catalog = DeviceCatalog.Index(CdStore.Devices(), input.Devices);
            var locate = input.MaxRouteDistance > 0 ? CdRoutes.Factory?.Invoke(ctx, input.MaxRouteDistance) : null;
            var res = DeviceSchedule.Build(CdReader.Blocks(ctx, input.Handles, catalog, locate), catalog);
            if (input.IncludeCables)
            {
                res.Cables = CableLengthService.Compute(ctx, input.Cable ?? new CableInput());
                if (input.Handles != null && input.Handles.Count > 0) res.Notes.Add("Bảng cáp tính trên cả bản vẽ, không theo các block đã chọn.");
                res.Notes.AddRange(res.Cables.Warnings.Select(w => "Cáp: " + w));
            }
            res.ExcelPath = CdExcel.Write(context, input.ExcelPath, () => DeviceSchedule.ToWorkbook(res));
            foreach (string n in res.Notes) context.Warn(n);
            context.Info(res.Devices.Count + " thiết bị, công suất đặt " + res.TotalPowerKw.ToString("0.###", CultureInfo.CurrentCulture) + " kW.");
            return res;
        }
    }

    public static class CdLayers
    {
        public static bool IsLocked(Transaction tr, Entity e) => ((LayerTableRecord)tr.GetObject(e.LayerId, OpenMode.ForRead)).IsLocked;
    }

    public static class CdExcel
    {
        /// <summary>Ghi workbook nếu có đường dẫn và không phải chạy thử; trả đường dẫn đã ghi hoặc chuỗi rỗng.</summary>
        public static string Write(ServiceContext context, string? path, Func<XlsxWorkbook> build)
        {
            if (string.IsNullOrWhiteSpace(path) || context.DryRun) return string.Empty;
            try
            {
                build().Save(path!);
                return path!;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException)
            {
                throw new ServiceException("Không ghi được tệp Excel " + path + ": " + ex.Message, ex);
            }
        }
    }
}
