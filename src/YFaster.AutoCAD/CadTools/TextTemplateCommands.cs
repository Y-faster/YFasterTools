using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Core;
using YFaster.Core.Cad;
using YFaster.Core.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.AutoCAD.CadTools.TextTemplateCommands))]

namespace YFaster.AutoCAD.CadTools
{
    /// <summary>
    /// YT_KHUNGTEN_MAU: lập mẫu ô chữ cho khung tên XREF (hoặc block không thuộc tính) có chữ TEXT/MTEXT gõ đè lên ô.
    /// Chọn một khung rồi lần lượt chọn chữ của từng ô và đặt tên cột. Mẫu lưu trong cad.settings.json theo tên khung.
    /// </summary>
    public sealed class TextTemplateCommands
    {
        [CommandMethod("YT_KHUNGTEN_MAU")]
        [RibbonCommand(Discipline.InAn, "Mẫu ô\nkhung tên", Glyph = "MK", Order = 21, Large = false,
            TooltipTitle = "Mẫu ô chữ khung tên (khung XREF)",
            Tooltip = "Khung tên là XREF hoặc block không thuộc tính, chữ gõ đè lên ô: chọn khung và chữ mẫu của từng ô để YT_KHUNGTEN đọc/sửa hàng loạt.",
            Description = "Lập mẫu ô chữ: chọn một khung (XREF/block), chọn lần lượt TEXT/MTEXT của từng ô, đặt tên cột. Mẫu lưu theo tên khung trong "
                + "%LOCALAPPDATA%\\YFaster\\cad.settings.json (TextTemplates), tọa độ theo hệ của khung nên dùng cho mọi khung cùng tên, "
                + "kể cả nhiều khung trên một layout. Không sửa bản vẽ.",
            Access = CommandAccess.ReadOnly)]
        public void KhungTenMau()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var settings = CadSettings.Load(CadSettings.DefaultPath, out var error);
            if (error != null) doc.Editor.WriteMessage("\n[YFaster] " + error);
            if (BuildTemplate(doc, settings))
                doc.Editor.WriteMessage("\n[YFaster] Chạy YT_KHUNGTEN để sửa các ô trên mọi khung cùng tên.");
        }

        /// <summary>Hỏi người dùng chọn khung và chữ mẫu, lưu mẫu vào <paramref name="settings"/> và tệp cài đặt. False nếu hủy.</summary>
        internal static bool BuildTemplate(Document doc, CadSettings settings)
        {
            var ed = doc.Editor;
            var peo = new PromptEntityOptions("\nChọn khung tên (XREF hoặc block) trên layout: ");
            peo.SetRejectMessage("\nPhải chọn XREF hoặc block.");
            peo.AddAllowedClass(typeof(BlockReference), false);
            var per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK) return false;

            TextFrameTemplate template;
            ObjectId frameOwner;
            using (doc.LockDocument())
            using (var tr = doc.TransactionManager.StartTransaction())
            {
                var frame = (BlockReference)tr.GetObject(per.ObjectId, OpenMode.ForRead);
                frameOwner = frame.OwnerId;
                string name = TextFieldReader.FrameName(tr, frame);
                if (string.IsNullOrEmpty(name) || name.StartsWith("*", StringComparison.Ordinal))
                {
                    ed.WriteMessage("\n[YFaster] Không dùng được block ẩn danh làm khung.");
                    return false;
                }
                template = new TextFrameTemplate { FrameName = name };
                var old = settings.FindTextTemplate(name);
                if (old != null && old.Fields.Count > 0)
                {
                    var kw = new PromptKeywordOptions("\nKhung \"" + name + "\" đã có mẫu " + old.Fields.Count + " ô ("
                        + string.Join(", ", old.Fields.Select(f => f.Name)) + "). [Them/Lammoi] <Them>: ", "Them Lammoi") { AllowNone = true };
                    var kr = ed.GetKeywords(kw);
                    if (kr.Status == PromptStatus.Cancel) return false;
                    if (kr.Status == PromptStatus.None || kr.StringResult == "Them") template.Fields.AddRange(old.Fields);
                }
                ed.WriteMessage("\n[YFaster] Khung: " + name + ". Chọn chữ của từng ô (tên bản vẽ, số hiệu, số tờ...), Enter để kết thúc.");

                while (true)
                {
                    var pto = new PromptEntityOptions("\nChọn chữ của ô thứ " + (template.Fields.Count + 1) + " <kết thúc>: ") { AllowNone = true };
                    pto.SetRejectMessage("\nPhải chọn TEXT hoặc MTEXT.");
                    pto.AddAllowedClass(typeof(DBText), false);
                    pto.AddAllowedClass(typeof(MText), false);
                    var ptr = ed.GetEntity(pto);
                    if (ptr.Status == PromptStatus.None) break;
                    if (ptr.Status != PromptStatus.OK) return false;
                    var ent = (Entity)tr.GetObject(ptr.ObjectId, OpenMode.ForRead);
                    if (ent.OwnerId != frameOwner)
                    {
                        ed.WriteMessage("\n[YFaster] Chữ phải nằm cùng layout với khung đã chọn.");
                        continue;
                    }
                    TextFieldReader.TryText(ent, out _, out _, out _, out string sample);
                    string suggest = TextFieldMatcher.NormalizeName(null, template.Fields.Select(f => f.Name), template.Fields.Count + 1);
                    var pso = new PromptStringOptions("\nTên cột cho ô \"" + Short(sample) + "\" <" + suggest + ">: ") { AllowSpaces = true };
                    var psr = ed.GetString(pso);
                    if (psr.Status == PromptStatus.Cancel) return false;
                    string fieldName = string.IsNullOrWhiteSpace(psr.StringResult) ? suggest
                        : TextFieldMatcher.NormalizeName(psr.StringResult, template.Fields.Select(f => f.Name), template.Fields.Count + 1);
                    template.Fields.Add(TextFieldReader.MakeField(frame, ent, fieldName));
                    ed.WriteMessage("\n  + " + fieldName + " = \"" + Short(sample) + "\"");
                }
                tr.Abort();
            }

            if (template.Fields.Count == 0)
            {
                ed.WriteMessage("\n[YFaster] Chưa chọn ô nào, không lưu mẫu.");
                return false;
            }
            settings.SetTextTemplate(template);
            try { settings.Save(CadSettings.DefaultPath); }
            catch (System.Exception ex)
            {
                Log.Error("Không lưu được mẫu ô chữ", ex);
                return false;
            }
            ed.WriteMessage("\n[YFaster] Đã lưu mẫu " + template.Fields.Count + " ô cho khung \"" + template.FrameName + "\": "
                            + string.Join(", ", template.Fields.Select(f => f.Name)) + ".");
            return true;
        }

        private static string Short(string s)
        {
            s = (s ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
            return s.Length > 40 ? s.Substring(0, 40) + "..." : s;
        }
    }

    /// <summary>
    /// Ghi các ô chữ của khung tên theo mẫu (YT_KHUNGTEN). Changes: Handle = handle khung, Tag = tên ô.
    /// Ô chưa có chữ: chép chữ cùng ô từ một khung khác cùng tên (giữ kiểu chữ, cao, layer, căn lề) rồi đặt vào ô.
    /// </summary>
    public sealed class TitleBlockTextWriteService : CommandService<TitleBlockWriteInput, TitleBlockWriteResult>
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
            var templates = CadSettings.Load().TextTemplates;
            var frames = TextFieldReader.Find(tr, db, templates);
            var byHandle = frames.ToDictionary(f => f.Frame.Handle.ToString(), StringComparer.OrdinalIgnoreCase);

            foreach (var c in input.Changes ?? new List<AttributeChange>())
            {
                if (!byHandle.TryGetValue(c.Handle ?? string.Empty, out var frame))
                {
                    Skip(result, c, "không thấy khung có mẫu ô chữ");
                    continue;
                }
                if (!frame.Template.Fields.Any(f => string.Equals(f.Name, c.Tag, StringComparison.OrdinalIgnoreCase)))
                {
                    Skip(result, c, "không có ô này trong mẫu");
                    continue;
                }
                string value = c.Value ?? string.Empty;

                if (frame.Cells.TryGetValue(c.Tag ?? string.Empty, out var cell))
                {
                    if (string.Equals(cell.Text, value, StringComparison.Ordinal)) continue;
                    var ent = (Entity)tr.GetObject(DrawingHelpers.FromHandle(db, cell.Handle, "chữ"), OpenMode.ForRead);
                    if (IsOnLockedLayer(tr, ent))
                    {
                        Skip(result, c, "chữ nằm trên layer khóa");
                        continue;
                    }
                    if (context.DryRun) { result.Updated++; touched.Add(c.Handle!); continue; }
                    ent.UpgradeOpen();
                    SetText(ent, value, db);
                }
                else
                {
                    if (value.Length == 0) continue;
                    var donor = frames.FirstOrDefault(f => f != frame
                        && string.Equals(f.FrameName, frame.FrameName, StringComparison.OrdinalIgnoreCase)
                        && f.Cells.ContainsKey(c.Tag ?? string.Empty));
                    if (donor == null)
                    {
                        Skip(result, c, "ô trống và không có khung nào khác có chữ ở ô này để chép kiểu");
                        continue;
                    }
                    if (context.DryRun) { result.Updated++; touched.Add(c.Handle!); continue; }
                    var src = (Entity)tr.GetObject(DrawingHelpers.FromHandle(db, donor.Cells[c.Tag!].Handle, "chữ"), OpenMode.ForRead);
                    var copy = (Entity)src.Clone();
                    copy.TransformBy(frame.Frame.BlockTransform * donor.Frame.BlockTransform.Inverse());
                    var owner = (BlockTableRecord)tr.GetObject(frame.Frame.OwnerId, OpenMode.ForWrite);
                    owner.AppendEntity(copy);
                    tr.AddNewlyCreatedDBObject(copy, true);
                    SetText(copy, value, db);
                    // Chữ mới cũng là ô của khung này, tránh tạo lại khi cùng ô xuất hiện lần nữa
                    TextFieldReader.TryText(copy, out var a, out _, out _, out _);
                    var p = a.TransformBy(frame.Frame.BlockTransform.Inverse());
                    frame.Cells[c.Tag!] = new TextCandidate(copy.Handle.ToString(), p.X, p.Y, value);
                }
                result.Updated++;
                touched.Add(c.Handle!);
            }
            result.Sheets = touched.Count;
            return result;
        }

        private static void SetText(Entity ent, string value, Database db)
        {
            switch (ent)
            {
                case MText m:
                    m.Contents = TitleBlockWriteService.EscapeMText(value);
                    break;
                case DBText t:
                    t.TextString = value.Replace("\r\n", " ").Replace("\n", " ");
                    if (!(t.HorizontalMode == TextHorizontalMode.TextLeft && t.VerticalMode == TextVerticalMode.TextBase))
                    {
                        var wdb = HostApplicationServices.WorkingDatabase;
                        try
                        {
                            HostApplicationServices.WorkingDatabase = db;
                            t.AdjustAlignment(db);
                        }
                        finally { HostApplicationServices.WorkingDatabase = wdb; }
                    }
                    break;
            }
        }

        private static void Skip(TitleBlockWriteResult result, AttributeChange c, string reason)
        {
            result.Skipped.Add(c.Handle + ":" + c.Tag + " " + reason);
            result.SkippedChanges.Add(c);
        }

        private static bool IsOnLockedLayer(Transaction tr, Entity ent)
        {
            var ltr = (LayerTableRecord)tr.GetObject(ent.LayerId, OpenMode.ForRead);
            return ltr.IsLocked;
        }
    }
}
