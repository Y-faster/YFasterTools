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
                if (CadBlockReader.TryFrameGeometry(tr, frame, out _, out double fw, out double fh, out _))
                {
                    template.FrameWidth = fw;
                    template.FrameHeight = fh;
                }
                var old = settings.FindTextTemplate(name);
                if (old != null && !TextFieldMatcher.SameFrameSize(old, fw, fh))
                {
                    ed.WriteMessage("\n[YFaster] Mẫu đã lưu của khung \"" + name + "\" có kích thước khác, sẽ lập mẫu mới thay thế.");
                    old = null;
                }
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
                    if (ptr.Status == PromptStatus.Error) continue; // bấm trượt: chọn lại, không mất các ô đã chọn
                    if (ptr.Status != PromptStatus.OK) return false;
                    var ent = (Entity)tr.GetObject(ptr.ObjectId, OpenMode.ForRead);
                    if (ent.OwnerId != frameOwner)
                    {
                        ed.WriteMessage("\n[YFaster] Chữ phải nằm cùng layout với khung đã chọn.");
                        continue;
                    }
                    var field = TextFieldReader.MakeField(frame, ent, string.Empty);
                    var same = TextFieldMatcher.FindSameCell(template, field);
                    if (same != null)
                    {
                        ed.WriteMessage("\n[YFaster] Chữ này đã thuộc cột " + same.Name + ", chọn chữ khác.");
                        continue;
                    }
                    TextFieldReader.TryText(ent, out _, out _, out _, out string sample);
                    string suggest = TextFieldMatcher.NormalizeName(null, template.Fields.Select(f => f.Name), template.Fields.Count + 1);
                    var pso = new PromptStringOptions("\nTên cột cho ô \"" + Short(sample) + "\" <" + suggest + ">: ") { AllowSpaces = true };
                    var psr = ed.GetString(pso);
                    if (psr.Status == PromptStatus.Cancel) return false;
                    string fieldName = string.IsNullOrWhiteSpace(psr.StringResult) ? suggest
                        : TextFieldMatcher.NormalizeName(psr.StringResult, template.Fields.Select(f => f.Name), template.Fields.Count + 1);
                    field.Name = fieldName;
                    template.Fields.Add(field);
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
            try
            {
                // Nạp lại tệp trước khi lưu để không ghi đè cài đặt/mẫu vừa lưu ở cửa sổ AutoCAD khác
                var disk = CadSettings.Load(CadSettings.DefaultPath, out _);
                disk.SetTextTemplate(template);
                disk.Save(CadSettings.DefaultPath);
            }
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
    /// Ghi ô chữ của khung tên theo mẫu, dùng trong <see cref="TitleBlockWriteService"/> (cùng một giao dịch với thuộc tính).
    /// Ô chưa có chữ: chép chữ cùng ô từ một khung khác cùng tên (giữ kiểu chữ, cao, layer, căn lề) rồi đặt vào ô,
    /// trừ khi chỗ đó đã có chữ khác.
    /// </summary>
    internal sealed class TextCellWriter
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly IList<TextFrameTemplate> _templates;
        private readonly ServiceContext _context;
        private readonly TitleBlockWriteResult _result;
        private readonly HashSet<string> _touched;
        private List<TextFrame>? _frames;
        private readonly Dictionary<ObjectId, List<Extents3d>> _textBoxes = new Dictionary<ObjectId, List<Extents3d>>();

        public TextCellWriter(Transaction tr, Database db, IList<TextFrameTemplate> templates, ServiceContext context,
                              TitleBlockWriteResult result, HashSet<string> touched)
        {
            _tr = tr;
            _db = db;
            _templates = templates;
            _context = context;
            _result = result;
            _touched = touched;
        }

        /// <summary>False nếu thay đổi không thuộc ô chữ nào; true nếu đã ghi, đã bỏ qua kèm lý do, hoặc không cần ghi.</summary>
        public bool TryWrite(AttributeChange c)
        {
            if (_frames == null) _frames = TextFieldReader.Find(_tr, _db, _templates);
            string tag = c.Tag ?? string.Empty;
            var frame = _frames.FirstOrDefault(f => string.Equals(f.Frame.Handle.ToString(), c.Handle, StringComparison.OrdinalIgnoreCase));
            var field = frame?.Template.Fields.FirstOrDefault(f => string.Equals(f.Name, tag, StringComparison.OrdinalIgnoreCase));
            if (frame == null || field == null) return false;

            string value = MTextContents.NormalizeNewLines(c.Value);
            string? error;
            try
            {
                if (frame.Cells.TryGetValue(tag, out var cell))
                {
                    if (MTextContents.SameText(cell.Text, value)) return true;
                    error = Update(cell, value);
                }
                else
                {
                    if (value.Length == 0) return true;
                    error = Create(frame, field, value);
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                error = "AutoCAD báo lỗi " + ex.ErrorStatus;
            }

            if (error != null) TitleBlockWriteService.Skip(_result, c, error);
            else
            {
                _result.Updated++;
                _touched.Add(c.Handle!);
            }
            return true;
        }

        private string? Update(TextCandidate cell, string value)
        {
            var ent = (Entity)_tr.GetObject(DrawingHelpers.FromHandle(_db, cell.Handle, "chữ"), OpenMode.ForRead);
            string? error = Check(ent, value);
            if (error != null || _context.DryRun) return error;
            ent.UpgradeOpen();
            SetText(ent, value);
            return null;
        }

        private string? Create(TextFrame frame, TextFieldDef field, string value)
        {
            // Khung đầu tiên có chữ chép được ở ô này (bỏ qua chữ là field, nhiều định dạng, trên layer khóa)
            TextFrame? donor = null;
            Entity? src = null;
            foreach (var f in _frames!)
            {
                if (f == frame || !string.Equals(f.FrameName, frame.FrameName, StringComparison.OrdinalIgnoreCase)
                    || !f.Cells.TryGetValue(field.Name, out var cell)) continue;
                var ent = (Entity)_tr.GetObject(DrawingHelpers.FromHandle(_db, cell.Handle, "chữ"), OpenMode.ForRead);
                if (Check(ent, value) != null) continue;
                donor = f;
                src = ent;
                break;
            }
            if (donor == null || src == null) return "ô trống và không có khung nào khác có chữ chép kiểu được ở ô này";

            // Vùng của ô đang có chữ khác (lệch vị trí nên không ghép được): không tạo chữ chồng lên
            var owner = frame.Frame.OwnerId;
            double pad = 0.1 * field.Height;
            var corners = new[]
            {
                new Point3d(field.MinX + pad, field.MinY + pad, 0), new Point3d(field.MaxX - pad, field.MaxY - pad, 0),
                new Point3d(field.MinX + pad, field.MaxY - pad, 0), new Point3d(field.MaxX - pad, field.MinY + pad, 0),
            }.Select(p => p.TransformBy(frame.Frame.BlockTransform)).ToList();
            var cellBox = new Extents3d(
                new Point3d(corners.Min(p => p.X), corners.Min(p => p.Y), 0), new Point3d(corners.Max(p => p.X), corners.Max(p => p.Y), 0));
            const string occupied = "ô đang có chữ khác nằm lệch vị trí mẫu, cần chỉnh tay";
            if (Overlaps(owner, cellBox)) return occupied;
            if (_context.DryRun) return null;

            var copy = (Entity)src.Clone();
            bool added = false;
            try
            {
                copy.TransformBy(frame.Frame.BlockTransform * donor.Frame.BlockTransform.Inverse());
                var btr = (BlockTableRecord)_tr.GetObject(owner, OpenMode.ForWrite);
                btr.AppendEntity(copy);
                _tr.AddNewlyCreatedDBObject(copy, true);
                added = true;
                SetText(copy, value);
                var box = copy.GeometricExtents;
                if (Overlaps(owner, box))
                {
                    copy.Erase();
                    return occupied;
                }
                _textBoxes[owner].Add(box);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                if (added) copy.Erase();
                else copy.Dispose();
                throw;
            }

            // Chữ mới cũng là ô của khung này, tránh tạo lại khi cùng ô xuất hiện lần nữa
            TextFieldReader.TryText(copy, out var a, out _, out _, out _, false);
            var q = a.TransformBy(frame.Frame.BlockTransform.Inverse());
            frame.Cells[field.Name] = new TextCandidate(copy.Handle.ToString(), q.X, q.Y, value);
            return null;
        }

        /// <summary>Lý do không ghi được chữ này, null nếu ghi được.</summary>
        private string? Check(Entity ent, string value)
        {
            if (TitleBlockWriteService.IsOnLockedLayer(_tr, ent)) return "chữ nằm trên layer khóa";
            bool hasField = ent is MText mf ? mf.HasFields : ent is DBText tf && tf.HasFields;
            if (hasField) return "chữ là field, sửa ở nguồn của field";
            if (ent is MText m && MTextContents.ReplaceText(m.Contents, value) == null) return "chữ có nhiều định dạng, cần sửa tay";
            return null;
        }

        private bool Overlaps(ObjectId owner, Extents3d box)
        {
            if (!_textBoxes.TryGetValue(owner, out var boxes))
            {
                boxes = new List<Extents3d>();
                foreach (ObjectId id in (BlockTableRecord)_tr.GetObject(owner, OpenMode.ForRead))
                {
                    string dxf = id.ObjectClass.DxfName;
                    if (dxf != "TEXT" && dxf != "MTEXT") continue;
                    var ent = (Entity)_tr.GetObject(id, OpenMode.ForRead);
                    if (TextFieldReader.TryText(ent, out _, out var ext, out _, out string text) && ext != null && text.Trim().Length > 0)
                        boxes.Add(ext.Value);
                }
                _textBoxes[owner] = boxes;
            }
            return boxes.Any(b => b.MinPoint.X < box.MaxPoint.X && b.MaxPoint.X > box.MinPoint.X
                                  && b.MinPoint.Y < box.MaxPoint.Y && b.MaxPoint.Y > box.MinPoint.Y);
        }

        private void SetText(Entity ent, string value)
        {
            switch (ent)
            {
                case MText m:
                    m.Contents = MTextContents.ReplaceText(m.Contents, value)!; // đã kiểm tra khác null trong Check
                    break;
                case DBText t:
                    t.TextString = value.Replace("\n", " ");
                    if (!(t.HorizontalMode == TextHorizontalMode.TextLeft && t.VerticalMode == TextVerticalMode.TextBase))
                    {
                        var wdb = HostApplicationServices.WorkingDatabase;
                        try
                        {
                            HostApplicationServices.WorkingDatabase = _db;
                            t.AdjustAlignment(_db);
                        }
                        finally { HostApplicationServices.WorkingDatabase = wdb; }
                    }
                    break;
            }
        }
    }
}
