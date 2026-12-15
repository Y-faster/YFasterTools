using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Core;
using YFaster.Core.Cad;
using YFaster.Core.Services;
using YFaster.UI.Cad;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.AutoCAD.CadTools.BlockCountCommands))]

namespace YFaster.AutoCAD.CadTools
{
    /// <summary>YT_DEMBLOCK: đếm block theo tên, layer, thuộc tính (đèn, trụ, hố ga, van, thiết bị...).</summary>
    public sealed class BlockCountCommands
    {
        [CommandMethod("YT_DEMBLOCK", CommandFlags.UsePickSet)]
        [RibbonCommand(Discipline.ThongKe, "Đếm\nblock", Glyph = "#", Order = 30,
            TooltipTitle = "Đếm block theo tên, layer, thuộc tính",
            Tooltip = "Chọn vùng hoặc cả bản vẽ. Bảng kết quả đổi cách nhóm ngay (theo layer, theo thuộc tính), xuất Excel được.",
            Description = "Đếm block reference theo tên hiệu lực (block động hiện tên gốc), tùy chọn nhóm thêm theo layer và theo giá trị "
                + "một thẻ thuộc tính. Handles rỗng = toàn bộ Model Space (AllLayouts = true: thêm mọi layout giấy). NameFilter lọc tên "
                + "theo * ?; Layers lọc layer. Bỏ block ẩn danh và XREF (trừ khi IncludeXrefs). Chỉ đọc.",
            Access = CommandAccess.ReadOnly,
            Service = typeof(BlockCountService))]
        public void DemBlock()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var ed = doc.Editor;

            var input = new BlockCountInput { ReturnInstances = true };
            string scope;

            var implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value.Count > 0)
            {
                input.Handles = implied.Value.GetObjectIds().Select(id => id.Handle.ToString()).ToList();
                scope = implied.Value.Count + " đối tượng đã chọn sẵn";
            }
            else
            {
                var kw = new PromptKeywordOptions("\nĐếm block trong [Chon/Model/TatCaLayout] <Chon>: ", "Chon Model TatCaLayout")
                {
                    AllowNone = true,
                };
                var k = ed.GetKeywords(kw);
                if (k.Status != PromptStatus.OK && k.Status != PromptStatus.None) return;
                string mode = k.Status == PromptStatus.None || string.IsNullOrEmpty(k.StringResult) ? "Chon" : k.StringResult;

                if (mode == "Chon")
                {
                    var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "INSERT") });
                    var sel = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nChọn block cần đếm: " }, filter);
                    if (sel.Status != PromptStatus.OK) return;
                    input.Handles = sel.Value.GetObjectIds().Select(id => id.Handle.ToString()).ToList();
                    scope = sel.Value.Count + " đối tượng được chọn";
                }
                else
                {
                    input.AllLayouts = mode == "TatCaLayout";
                    scope = input.AllLayouts ? "Model và mọi layout" : "toàn bộ Model";
                }
            }

            BlockCountResult res;
            try
            {
                res = ServiceRunner.Run(new BlockCountService(), input);
            }
            catch (ServiceException ex)
            {
                ed.WriteMessage("\n[YFaster] " + ex.Message);
                return;
            }
            catch (System.Exception ex)
            {
                Log.Error("YT_DEMBLOCK thất bại", ex);
                return;
            }

            ed.WriteMessage("\n[YFaster] {0} block, {1} loại ({2}).", res.Total, res.DistinctNames, scope);
            if (res.Total == 0) return;

            HostInfo.ApplyThemeToUi();
            using (var form = new BlockCountForm(res.Instances, "Phạm vi: " + scope + ". Bản vẽ: " + doc.Name))
                AcApp.ShowModalDialog(form);
        }
    }

    /// <summary>Dịch vụ headless của YT_DEMBLOCK.</summary>
    public sealed class BlockCountService : CommandService<BlockCountInput, BlockCountResult>
    {
        public override string CommandName => "YT_DEMBLOCK";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override BlockCountResult Execute(BlockCountInput input, ServiceContext context)
        {
            var ctx = context as AcadServiceContext ?? throw new ServiceException(CommandName + " cần chạy trong AutoCAD.");
            var tr = ctx.Transaction;
            var db = ctx.Database;

            // (id, tên không gian)
            var items = new List<KeyValuePair<ObjectId, string>>();
            if (input.Handles != null && input.Handles.Count > 0)
            {
                var spaceNames = CadBlockReader.Spaces(tr, db).ToDictionary(s => s.BlockTableRecordId, s => s.Name);
                foreach (var h in input.Handles)
                {
                    var id = DrawingHelpers.FromHandle(db, h, "đối tượng");
                    string space = string.Empty;
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity ent && spaceNames.TryGetValue(ent.OwnerId, out var n)) space = n;
                    items.Add(new KeyValuePair<ObjectId, string>(id, space));
                }
            }
            else
            {
                foreach (var sp in CadBlockReader.Spaces(tr, db, true, input.AllLayouts))
                {
                    var btr = (BlockTableRecord)tr.GetObject(sp.BlockTableRecordId, OpenMode.ForRead);
                    foreach (ObjectId id in btr)
                        if (id.ObjectClass.DxfName == "INSERT") items.Add(new KeyValuePair<ObjectId, string>(id, sp.Name));
                }
            }

            var instances = new List<BlockInstance>();
            int skipped = 0;
            foreach (var it in items)
            {
                if (!(tr.GetObject(it.Key, OpenMode.ForRead) is BlockReference br)) continue;
                BlockTableRecord def;
                try { def = CadBlockReader.EffectiveDefinition(tr, br); }
                catch (Autodesk.AutoCAD.Runtime.Exception) { skipped++; continue; }
                if (!CadBlockReader.IsCountable(def, input.IncludeXrefs)) { skipped++; continue; }
                instances.Add(new BlockInstance
                {
                    Handle = br.Handle.ToString(),
                    Name = def.Name,
                    Layer = br.Layer,
                    Space = it.Value,
                    Attributes = CadBlockReader.ReadAttributes(tr, br),
                });
            }

            var result = BlockCounter.Group(instances, new BlockCountOptions
            {
                NameFilter = input.NameFilter,
                Layers = input.Layers,
                GroupByLayer = input.GroupByLayer,
                GroupByAttribute = input.GroupByAttribute,
            });
            if (input.ReturnInstances)
            {
                var match = WildcardMatcher.Create(input.NameFilter);
                var layerOk = YFaster.Core.ThongKe.LayerStatsBuilder.LayerFilter(input.Layers);
                result.Instances = instances.Where(i => match(i.Name) && layerOk(i.Layer)).ToList();
            }
            if (skipped > 0) context.Info("Bỏ qua " + skipped + " block ẩn danh/XREF.");
            return result;
        }
    }
}
