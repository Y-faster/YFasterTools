using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.Core.Cad;

namespace YFaster.AutoCAD.CadTools
{
    /// <summary>Một khung tên (XREF hoặc block) có mẫu ô chữ, cùng chữ đã ghép vào từng ô.</summary>
    internal sealed class TextFrame
    {
        public BlockReference Frame = null!;
        public string FrameName = string.Empty;
        public DrawingSpace Space = null!;
        public TextFrameTemplate Template = null!;
        public Dictionary<string, TextCandidate> Cells = new Dictionary<string, TextCandidate>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Khung tên dạng "khung XREF/block + chữ TEXT/MTEXT gõ đè lên ô" (YT_KHUNGTEN_MAU lập mẫu, YT_KHUNGTEN đọc/ghi).
    /// Tọa độ chữ được đổi về hệ tọa độ của khung nên một mẫu dùng cho mọi khung cùng tên, kể cả khác tỉ lệ/xoay,
    /// nhiều khung trên cùng một layout.
    /// </summary>
    internal static class TextFieldReader
    {
        /// <summary>Điểm neo (điểm chèn hoặc điểm căn lề), khung bao, chiều cao, chữ thô. False nếu không phải TEXT/MTEXT.</summary>
        public static bool TryText(Entity ent, out Point3d anchor, out Extents3d? extents, out double height, out string text,
                                   bool needExtents = true)
        {
            anchor = Point3d.Origin;
            extents = null;
            height = 0;
            text = string.Empty;
            switch (ent)
            {
                case AttributeDefinition _:
                case AttributeReference _:
                    return false;
                case DBText t:
                    bool leftBase = t.HorizontalMode == TextHorizontalMode.TextLeft && t.VerticalMode == TextVerticalMode.TextBase;
                    anchor = leftBase ? t.Position : t.AlignmentPoint;
                    height = t.Height;
                    text = t.TextString ?? string.Empty;
                    break;
                case MText m:
                    anchor = m.Location;
                    height = m.TextHeight;
                    try { text = m.Text ?? string.Empty; } catch (Exception) { text = m.Contents ?? string.Empty; }
                    break;
                default:
                    return false;
            }
            if (!needExtents) return true;
            try { extents = ent.GeometricExtents; }
            catch (Autodesk.AutoCAD.Runtime.Exception) { extents = null; }
            return true;
        }

        /// <summary>Tên khung để tra mẫu: tên định nghĩa hiệu lực (XREF = tên XREF).</summary>
        public static string FrameName(Transaction tr, BlockReference br)
        {
            try { return CadBlockReader.EffectiveDefinition(tr, br).Name; }
            catch (Autodesk.AutoCAD.Runtime.Exception) { return string.Empty; }
        }

        /// <summary>Tỉ lệ trung bình của khung (đổi chiều cao chữ sang hệ khung).</summary>
        public static double FrameScale(BlockReference br)
        {
            var s = br.ScaleFactors;
            double k = (Math.Abs(s.X) + Math.Abs(s.Y)) / 2;
            return k > 1e-12 ? k : 1;
        }

        private static bool IsInvertible(BlockReference br)
        {
            var s = br.ScaleFactors;
            return Math.Abs(s.X) > 1e-12 && Math.Abs(s.Y) > 1e-12 && Math.Abs(s.Z) > 1e-12;
        }

        /// <summary>Lập một ô mẫu từ chữ mẫu (đổi về hệ khung).</summary>
        public static TextFieldDef MakeField(BlockReference frame, Entity textEnt, string name)
        {
            if (!TryText(textEnt, out var anchor, out var ext, out double height, out _))
                throw new ArgumentException("Không phải TEXT/MTEXT.");
            var inv = frame.BlockTransform.Inverse();
            var a = anchor.TransformBy(inv);
            double k = FrameScale(frame);
            var f = new TextFieldDef { Name = name, AnchorX = a.X, AnchorY = a.Y, Height = height / k, MinX = a.X, MaxX = a.X, MinY = a.Y, MaxY = a.Y };
            if (ext != null)
            {
                var e = ext.Value;
                foreach (var p in new[]
                         {
                             e.MinPoint, e.MaxPoint, new Point3d(e.MinPoint.X, e.MaxPoint.Y, 0), new Point3d(e.MaxPoint.X, e.MinPoint.Y, 0),
                         })
                {
                    var q = new Point3d(p.X, p.Y, anchor.Z).TransformBy(inv);
                    f.MinX = Math.Min(f.MinX, q.X);
                    f.MaxX = Math.Max(f.MaxX, q.X);
                    f.MinY = Math.Min(f.MinY, q.Y);
                    f.MaxY = Math.Max(f.MaxY, q.Y);
                }
            }
            return f;
        }

        /// <summary>Mọi khung có mẫu ô chữ trong bản vẽ, đã ghép chữ vào ô.</summary>
        public static List<TextFrame> Find(Transaction tr, Database db, IList<TextFrameTemplate> templates, bool includeModel = true,
                                           bool includeLayouts = true, ICollection<string>? warnings = null)
        {
            var frames = new List<TextFrame>();
            if (templates == null || templates.Count == 0) return frames;
            var warned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void WarnOnce(string name, string text)
            {
                if (warned.Add(name + text)) warnings?.Add("Khung \"" + name + "\": " + text);
            }
            foreach (var sp in CadBlockReader.Spaces(tr, db, includeModel, includeLayouts))
            {
                var btr = (BlockTableRecord)tr.GetObject(sp.BlockTableRecordId, OpenMode.ForRead);
                var inSpace = new List<TextFrame>();
                var texts = new List<KeyValuePair<string, KeyValuePair<Point3d, string>>>();
                foreach (ObjectId id in btr)
                {
                    string dxf = id.ObjectClass.DxfName;
                    if (dxf == "INSERT")
                    {
                        var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                        string name = FrameName(tr, br);
                        var tpl = templates.FirstOrDefault(t => string.Equals(t.FrameName, name, StringComparison.OrdinalIgnoreCase));
                        if (tpl == null || tpl.Fields.Count == 0) continue;
                        if (!IsInvertible(br))
                        {
                            WarnOnce(name, "tỉ lệ chèn bằng 0, bỏ qua.");
                            continue;
                        }
                        if (tpl.FrameWidth > 0 && CadBlockReader.TryFrameGeometry(tr, br, out _, out double fw, out double fh, out _)
                            && !TextFieldMatcher.SameFrameSize(tpl, fw, fh))
                        {
                            WarnOnce(name, "kích thước khác khung lúc lập mẫu ô chữ nên không áp mẫu. Chạy YT_KHUNGTEN_MAU để lập lại cho bản vẽ này.");
                            continue;
                        }
                        inSpace.Add(new TextFrame { Frame = br, FrameName = name, Space = sp, Template = tpl });
                    }
                    else if (dxf == "TEXT" || dxf == "MTEXT")
                    {
                        var ent = (Entity)tr.GetObject(id, OpenMode.ForRead);
                        if (TryText(ent, out var anchor, out _, out _, out string text, false))
                            texts.Add(new KeyValuePair<string, KeyValuePair<Point3d, string>>(ent.Handle.ToString(), new KeyValuePair<Point3d, string>(anchor, text)));
                    }
                }
                var perFrame = inSpace.Select(f =>
                {
                    var inv = f.Frame.BlockTransform.Inverse();
                    return new KeyValuePair<TextFrameTemplate, IEnumerable<TextCandidate>>(f.Template, texts.Select(t =>
                    {
                        var p = t.Value.Key.TransformBy(inv);
                        return new TextCandidate(t.Key, p.X, p.Y, t.Value.Value);
                    }));
                }).ToList();
                var cells = TextFieldMatcher.MatchAll(perFrame);
                for (int i = 0; i < inSpace.Count; i++) inSpace[i].Cells = cells[i];
                frames.AddRange(inSpace);
            }
            return frames;
        }

        /// <summary>Đổi khung thành dòng của bảng khung tên.</summary>
        public static TitleBlockSheet ToSheet(Transaction tr, TextFrame f)
        {
            var sheet = new TitleBlockSheet
            {
                Handle = f.Frame.Handle.ToString(),
                BlockName = f.FrameName,
                Space = f.Space.Name,
                TabOrder = f.Space.TabOrder,
            };
            foreach (var fd in f.Template.Fields)
            {
                sheet.Attributes.Add(new AttributeValue(fd.Name, f.Cells.TryGetValue(fd.Name, out var c) ? c.Text : string.Empty));
                sheet.TextFields.Add(fd.Name);
            }
            if (CadBlockReader.TryFrameGeometry(tr, f.Frame, out var box, out _, out _, out _))
            {
                sheet.MinX = box.MinX;
                sheet.MinY = box.MinY;
                sheet.MaxX = box.MaxX;
                sheet.MaxY = box.MaxY;
            }
            return sheet;
        }
    }
}
