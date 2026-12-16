using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Core;
using YFaster.Core.Cad;
using YFaster.Core.Services;
using YFaster.UI.Cad;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.AutoCAD.CadTools.TitleBlockCommands))]

namespace YFaster.AutoCAD.CadTools
{
    /// <summary>YT_KHUNGTEN: sửa thuộc tính khung tên mọi tờ trên một bảng, đánh số tờ, xuất/nhập Excel.</summary>
    public sealed class TitleBlockCommands
    {
        [CommandMethod("YT_KHUNGTEN")]
        [RibbonCommand(Discipline.InAn, "Khung tên\nhàng loạt", Glyph = "KT", Order = 20,
            TooltipTitle = "Điền khung tên hàng loạt",
            Tooltip = "Mọi khung tên (Model và các layout) trên một bảng: sửa trực tiếp, đánh số tờ, điền xuống, xuất/nhập Excel, ghi lại bản vẽ.",
            Description = "Đọc block khung tên (tên theo cài đặt YT_CAIDAT, rỗng = mọi block có thuộc tính) trong Model và mọi layout, "
                + "theo thứ tự tờ. Dịch vụ đọc: TitleBlockReadService. Ghi: TitleBlockWriteService nhận danh sách (Handle, Tag, Value), "
                + "chỉ ghi thuộc tính có giá trị khác, một lần U hoàn tác toàn bộ.",
            Access = CommandAccess.Write,
            Service = typeof(TitleBlockWriteService))]
        public void KhungTen()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var ed = doc.Editor;
            var settings = CadSettings.Load(CadSettings.DefaultPath, out var settingsError);
            if (settingsError != null) ed.WriteMessage("\n[YFaster] " + settingsError);

            TitleBlockReadResult read;
            try
            {
                read = ServiceRunner.Run(new TitleBlockReadService(), new TitleBlockReadInput { NameFilter = settings.TitleBlockNames });
            }
            catch (ServiceException ex)
            {
                ed.WriteMessage("\n[YFaster] " + ex.Message);
                return;
            }
            catch (System.Exception ex)
            {
                Log.Error("YT_KHUNGTEN: không đọc được khung tên", ex);
                return;
            }

            if (read.Sheets.Count == 0 && (settings.TextTemplates?.Count ?? 0) == 0)
            {
                var kw = new Autodesk.AutoCAD.EditorInput.PromptKeywordOptions(
                    "\nKhông thấy khung tên có thuộc tính. Khung tên là XREF/block, chữ gõ đè lên ô: lập mẫu ô chữ ngay? [Co/Khong] <Co>: ", "Co Khong")
                { AllowNone = true };
                var kr = ed.GetKeywords(kw);
                if (kr.Status == Autodesk.AutoCAD.EditorInput.PromptStatus.None
                    || (kr.Status == Autodesk.AutoCAD.EditorInput.PromptStatus.OK && kr.StringResult == "Co"))
                {
                    if (!TextTemplateCommands.BuildTemplate(doc, settings)) return;
                    read = ServiceRunner.Run(new TitleBlockReadService(), new TitleBlockReadInput { NameFilter = settings.TitleBlockNames, TextTemplates = settings.TextTemplates });
                }
            }

            if (read.Sheets.Count == 0)
            {
                string why;
                try { why = TitleBlockReadService.Diagnose(doc); }
                catch (System.Exception ex) { why = string.Empty; Log.Error("YT_KHUNGTEN: không chẩn đoán được", ex); }
                string msg = "Không tìm thấy khung tên"
                    + (string.IsNullOrEmpty(settings.TitleBlockNames) ? " (block có thuộc tính)." : " khớp \"" + settings.TitleBlockNames + "\". Sửa tên block trong YT_CAIDAT.");
                ed.WriteMessage("\n[YFaster] " + msg + why);
                return;
            }
            ed.WriteMessage("\n[YFaster] {0} khung tên, {1} loại block.", read.Sheets.Count, read.BlockNames.Count);

            HostInfo.ApplyThemeToUi();
            using (var form = new TitleBlockForm(read.Sheets, System.IO.Path.GetFileNameWithoutExtension(doc.Name), settings.SheetNumberFormat))
            {
                // Ghi từ form (modal): ServiceRunner tự khóa document. Mọi lần bấm Ghi đều nằm trong lệnh YT_KHUNGTEN
                // nên một lần U sau khi đóng form hoàn tác toàn bộ các lần ghi của phiên này.
                var textTags = read.Sheets.ToDictionary(x => x.Handle,
                    x => new HashSet<string>(x.TextFields ?? new List<string>(), StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
                form.ApplyChanges = changes =>
                {
                    bool IsText(AttributeChange c) => textTags.TryGetValue(c.Handle ?? string.Empty, out var t) && t.Contains(c.Tag ?? string.Empty);
                    var attChanges = changes.Where(c => !IsText(c)).ToList();
                    var txtChanges = changes.Where(IsText).ToList();
                    var total = new TitleBlockWriteResult();
                    if (attChanges.Count > 0)
                        Merge(total, ServiceRunner.RunDetailed(new TitleBlockWriteService(), new TitleBlockWriteInput { Changes = attChanges }).Result);
                    if (txtChanges.Count > 0)
                        Merge(total, ServiceRunner.RunDetailed(new TitleBlockTextWriteService(), new TitleBlockWriteInput { Changes = txtChanges }).Result);
                    ed.Regen();
                    string msg = "Đã ghi " + total.Updated + " ô/thuộc tính trên " + total.Sheets + " khung tên.";
                    if (total.Skipped.Count > 0) msg += " Bỏ qua " + total.Skipped.Count + ": " + string.Join("; ", total.Skipped.Take(5));
                    ed.WriteMessage("\n[YFaster] " + msg);
                    return total;
                };
                AcApp.ShowModalDialog(form);
            }
        }

        private static void Merge(TitleBlockWriteResult total, TitleBlockWriteResult part)
        {
            total.Updated += part.Updated;
            total.Sheets += part.Sheets; // khung có cả thuộc tính và ô chữ có thể đếm 2 lần: chỉ dùng để báo
            total.Skipped.AddRange(part.Skipped);
            total.SkippedChanges.AddRange(part.SkippedChanges);
        }
    }

    /// <summary>Đọc khung tên (chỉ đọc). Dùng cho YT_KHUNGTEN và YT_IN_PDF.</summary>
    public sealed class TitleBlockReadService : CommandService<TitleBlockReadInput, TitleBlockReadResult>
    {
        public override string CommandName => "YT_KHUNGTEN";
        public override CommandAccess Access => CommandAccess.ReadOnly;

        protected override TitleBlockReadResult Execute(TitleBlockReadInput input, ServiceContext context)
        {
            var ctx = context as AcadServiceContext ?? throw new ServiceException(CommandName + " cần chạy trong AutoCAD.");
            var sheets = Read(ctx.Transaction, ctx.Database, input.NameFilter, input.IncludeModel, input.IncludeLayouts, SheetOrder.Rows);
            var templates = input.TextTemplates ?? CadSettings.Load().TextTemplates;
            if (templates != null && templates.Count > 0)
            {
                var byHandle = sheets.ToDictionary(x => x.Handle, StringComparer.OrdinalIgnoreCase);
                foreach (var f in TextFieldReader.Find(ctx.Transaction, ctx.Database, templates, input.IncludeModel, input.IncludeLayouts))
                {
                    var ts = TextFieldReader.ToSheet(ctx.Transaction, f);
                    if (byHandle.TryGetValue(ts.Handle, out var existing))
                    {
                        // Khung vừa có thuộc tính vừa có mẫu ô chữ: thêm cột ô chữ (không trùng thẻ)
                        foreach (var a in ts.Attributes)
                        {
                            if (existing.Attributes.Any(x => string.Equals(x.Tag, a.Tag, StringComparison.OrdinalIgnoreCase))) continue;
                            existing.Attributes.Add(a);
                            existing.TextFields.Add(a.Tag);
                        }
                    }
                    else
                    {
                        sheets.Add(ts);
                        byHandle[ts.Handle] = ts;
                    }
                }
                sheets = TitleBlockTable.OrderSheets(sheets, SheetOrder.Rows);
            }
            return new TitleBlockReadResult
            {
                Sheets = sheets,
                BlockNames = sheets.Select(s => s.BlockName).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            };
        }

        /// <summary>
        /// Khi không tìm thấy khung tên: liệt kê block trong các layout giấy (và Model) theo loại để biết vì sao
        /// (khung tên là XREF, block không có thuộc tính, thuộc tính nằm trong block lồng).
        /// </summary>
        internal static string Diagnose(Autodesk.AutoCAD.ApplicationServices.Document doc)
        {
            var xrefs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var noAtt = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var nested = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int layouts = 0, inserts = 0;
            using (doc.LockDocument())
            using (var tr = doc.TransactionManager.StartTransaction())
            {
                foreach (var sp in CadBlockReader.Spaces(tr, doc.Database, true, true))
                {
                    if (!sp.IsModel) layouts++;
                    var btr = (BlockTableRecord)tr.GetObject(sp.BlockTableRecordId, OpenMode.ForRead);
                    foreach (ObjectId id in btr)
                    {
                        if (id.ObjectClass.DxfName != "INSERT") continue;
                        inserts++;
                        var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                        BlockTableRecord def;
                        try { def = CadBlockReader.EffectiveDefinition(tr, br); }
                        catch (Autodesk.AutoCAD.Runtime.Exception) { continue; }
                        if (def.IsFromExternalReference || def.IsDependent) { Bump(xrefs, def.Name); continue; }
                        if (br.AttributeCollection.Count > 0) continue;
                        if (sp.IsModel) continue; // Model nhiều block thường, chỉ thống kê block trên layout
                        if (HasNestedAttributes(tr, def, 0)) Bump(nested, def.Name);
                        else Bump(noAtt, def.Name);
                    }
                }
                tr.Abort();
            }

            var sb = new System.Text.StringBuilder();
            sb.Append("\n  Bản vẽ có ").Append(layouts).Append(" layout giấy, ").Append(inserts).Append(" block.");
            if (xrefs.Count > 0) sb.Append("\n  XREF: ").Append(Top(xrefs)).Append(". Nếu khung tên là XREF có chữ gõ đè lên ô: chạy YT_KHUNGTEN_MAU để chọn mẫu ô chữ.");
            if (nested.Count > 0) sb.Append("\n  Block có thuộc tính nằm bên trong block khác (chưa hỗ trợ): ").Append(Top(nested));
            if (noAtt.Count > 0) sb.Append("\n  Block trên layout không có thuộc tính: ").Append(Top(noAtt));
            if (layouts == 0) sb.Append("\n  Không có layout giấy.");
            return sb.ToString();
        }

        private static bool HasNestedAttributes(Transaction tr, BlockTableRecord def, int depth)
        {
            if (depth > 3) return false;
            foreach (ObjectId id in def)
            {
                if (id.ObjectClass.DxfName != "INSERT") continue;
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (br.AttributeCollection.Count > 0) return true;
                var inner = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                if (!inner.IsFromExternalReference && HasNestedAttributes(tr, inner, depth + 1)) return true;
            }
            return false;
        }

        private static void Bump(Dictionary<string, int> d, string name) => d[name] = d.TryGetValue(name, out var n) ? n + 1 : 1;

        private static string Top(Dictionary<string, int> d) =>
            string.Join(", ", d.OrderByDescending(p => p.Value).Take(8).Select(p => p.Key + " (" + p.Value + ")"))
            + (d.Count > 8 ? ", ..." : string.Empty);

        /// <summary>Đọc và sắp khung tên theo thứ tự tờ.</summary>
        internal static List<TitleBlockSheet> Read(Transaction tr, Database db, string? nameFilter, bool includeModel,
                                                   bool includeLayouts, SheetOrder order)
        {
            var match = WildcardMatcher.Create(nameFilter);
            bool anyBlock = string.IsNullOrWhiteSpace(nameFilter);
            var list = new List<TitleBlockSheet>();
            foreach (var sp in CadBlockReader.Spaces(tr, db, includeModel, includeLayouts))
            {
                var btr = (BlockTableRecord)tr.GetObject(sp.BlockTableRecordId, OpenMode.ForRead);
                foreach (ObjectId id in btr)
                {
                    if (id.ObjectClass.DxfName != "INSERT") continue;
                    var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    BlockTableRecord def;
                    try { def = CadBlockReader.EffectiveDefinition(tr, br); }
                    catch (Autodesk.AutoCAD.Runtime.Exception) { continue; }
                    if (!CadBlockReader.IsCountable(def, false) || !match(def.Name)) continue;
                    if (anyBlock && !CadBlockReader.HasEditableAttributes(br)) continue;

                    var locked = new List<string>();
                    var sheet = new TitleBlockSheet
                    {
                        Handle = br.Handle.ToString(),
                        BlockName = def.Name,
                        Space = sp.Name,
                        TabOrder = sp.TabOrder,
                        Attributes = CadBlockReader.ReadAttributes(tr, br, locked),
                        LockedTags = locked,
                    };
                    if (CadBlockReader.TryFrameGeometry(tr, br, out var box, out _, out _, out _))
                    {
                        sheet.MinX = box.MinX;
                        sheet.MinY = box.MinY;
                        sheet.MaxX = box.MaxX;
                        sheet.MaxY = box.MaxY;
                    }
                    list.Add(sheet);
                }
            }
            return TitleBlockTable.OrderSheets(list, order);
        }
    }

    /// <summary>Ghi giá trị thuộc tính khung tên (YT_KHUNGTEN).</summary>
    public sealed class TitleBlockWriteService : CommandService<TitleBlockWriteInput, TitleBlockWriteResult>
    {
        public override string CommandName => "YT_KHUNGTEN";
        public override CommandAccess Access => CommandAccess.Write;

        protected override TitleBlockWriteResult Execute(TitleBlockWriteInput input, ServiceContext context)
        {
            var ctx = context as AcadServiceContext ?? throw new ServiceException(CommandName + " cần chạy trong AutoCAD.");
            var tr = ctx.Transaction;
            var db = ctx.Database;
            var result = new TitleBlockWriteResult();
            var touched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var byHandle in (input.Changes ?? new List<AttributeChange>()).GroupBy(c => c.Handle ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                ObjectId id;
                try { id = DrawingHelpers.FromHandle(db, byHandle.Key, "khung tên"); }
                catch (ServiceException)
                {
                    foreach (var c in byHandle) Skip(result, c, "không còn trong bản vẽ");
                    continue;
                }
                if (!(tr.GetObject(id, OpenMode.ForRead) is BlockReference br))
                {
                    foreach (var c in byHandle) Skip(result, c, "không phải block");
                    continue;
                }

                var refs = new Dictionary<string, ObjectId>(StringComparer.OrdinalIgnoreCase);
                foreach (ObjectId aid in br.AttributeCollection)
                {
                    if (aid.IsErased) continue;
                    var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead);
                    if (!refs.ContainsKey(ar.Tag)) refs[ar.Tag] = aid;
                }

                bool onLockedLayer = IsOnLockedLayer(tr, br);
                foreach (var c in byHandle)
                {
                    if (!refs.TryGetValue(c.Tag ?? string.Empty, out var aid))
                    {
                        Skip(result, c, "không có thẻ (hoặc thẻ hằng)");
                        continue;
                    }
                    var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead);
                    if (onLockedLayer || IsOnLockedLayer(tr, ar))
                    {
                        Skip(result, c, "nằm trên layer khóa");
                        continue;
                    }
                    string value = c.Value ?? string.Empty;
                    if (string.Equals(CadBlockReader.AttributeText(ar), value, StringComparison.Ordinal)) continue;
                    if (context.DryRun) { result.Updated++; touched.Add(c.Handle!); continue; }

                    ar.UpgradeOpen();
                    if (ar.IsMTextAttribute)
                    {
                        using (var mt = ar.MTextAttribute)
                        {
                            mt.Contents = EscapeMText(value);
                            ar.MTextAttribute = mt;
                        }
                        ar.UpdateMTextAttribute();
                    }
                    else
                    {
                        ar.TextString = value;
                    }
                    if (!ar.IsMTextAttribute) ar.AdjustAlignment(db);
                    result.Updated++;
                    touched.Add(c.Handle!);
                }
            }
            result.Sheets = touched.Count;
            return result;
        }

        private static void Skip(TitleBlockWriteResult result, AttributeChange c, string reason)
        {
            result.Skipped.Add(c.Handle + ":" + c.Tag + " " + reason);
            result.SkippedChanges.Add(c);
        }

        /// <summary>Chữ thường → nội dung MText: thoát \ { } để không bị hiểu là mã định dạng, xuống dòng → \P.</summary>
        internal static string EscapeMText(string value) =>
            value.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}")
                 .Replace("\r\n", "\\P").Replace("\n", "\\P");

        private static bool IsOnLockedLayer(Transaction tr, Entity ent)
        {
            var ltr = (LayerTableRecord)tr.GetObject(ent.LayerId, OpenMode.ForRead);
            return ltr.IsLocked;
        }
    }
}
