using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.Core.Cad;

namespace YFaster.AutoCAD.CadTools
{
    /// <summary>Một không gian vẽ: Model hoặc một layout giấy.</summary>
    internal sealed class DrawingSpace
    {
        public DrawingSpace(ObjectId layoutId, ObjectId blockTableRecordId, string name, int tabOrder, bool isModel)
        {
            LayoutId = layoutId;
            BlockTableRecordId = blockTableRecordId;
            Name = name;
            TabOrder = tabOrder;
            IsModel = isModel;
        }

        public ObjectId LayoutId { get; }
        public ObjectId BlockTableRecordId { get; }
        /// <summary>"Model" hoặc tên layout.</summary>
        public string Name { get; }
        public int TabOrder { get; }
        public bool IsModel { get; }
    }

    /// <summary>Đọc block reference, thuộc tính và không gian vẽ (dùng chung cho YT_DEMBLOCK, YT_KHUNGTEN, YT_IN_PDF).</summary>
    internal static class CadBlockReader
    {
        public const string ModelName = "Model";

        /// <summary>Mọi không gian theo thứ tự tab (Model trước).</summary>
        public static List<DrawingSpace> Spaces(Transaction tr, Database db, bool includeModel = true, bool includeLayouts = true)
        {
            var list = new List<DrawingSpace>();
            var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
            foreach (DBDictionaryEntry e in dict)
            {
                if (!(tr.GetObject(e.Value, OpenMode.ForRead) is Layout lo)) continue;
                if (lo.ModelType ? !includeModel : !includeLayouts) continue;
                list.Add(new DrawingSpace(lo.ObjectId, lo.BlockTableRecordId, lo.ModelType ? ModelName : lo.LayoutName,
                                          lo.ModelType ? 0 : lo.TabOrder, lo.ModelType));
            }
            list.Sort((a, b) => a.TabOrder.CompareTo(b.TabOrder));
            return list;
        }

        /// <summary>Định nghĩa block hiệu lực: block động → định nghĩa gốc (không phải *U...).</summary>
        public static BlockTableRecord EffectiveDefinition(Transaction tr, BlockReference br)
        {
            var id = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
            return (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
        }

        /// <summary>
        /// Block có được đếm không: bỏ block ẩn danh không phải block động (tên bắt đầu bằng *),
        /// bỏ XREF và block phụ thuộc XREF (tên có "|") trừ khi <paramref name="includeXrefs"/>.
        /// </summary>
        public static bool IsCountable(BlockTableRecord def, bool includeXrefs)
        {
            if (def.Name.StartsWith("*", StringComparison.Ordinal)) return false;
            if (!includeXrefs && (def.IsFromExternalReference || def.IsDependent)) return false;
            return true;
        }

        /// <summary>
        /// Thuộc tính theo thứ tự trong block. <paramref name="locked"/> nhận thẻ không sửa được:
        /// thuộc tính hằng (Constant, chỉ có trong định nghĩa). Thuộc tính trên layer khóa được báo khi ghi.
        /// </summary>
        public static List<AttributeValue> ReadAttributes(Transaction tr, BlockReference br, List<string>? locked = null)
        {
            var list = new List<AttributeValue>();
            foreach (ObjectId id in br.AttributeCollection)
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is AttributeReference ar)) continue;
                list.Add(new AttributeValue(ar.Tag, AttributeText(ar)));
                if (locked != null && ar.IsConstant) locked.Add(ar.Tag);
            }

            if (locked != null)
            {
                // Thuộc tính hằng không có trong AttributeCollection: lấy từ định nghĩa để hiện (chỉ đọc).
                var def = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                if (def.HasAttributeDefinitions)
                {
                    foreach (ObjectId id in def)
                    {
                        if (id.ObjectClass.DxfName != "ATTDEF") continue;
                        var ad = (AttributeDefinition)tr.GetObject(id, OpenMode.ForRead);
                        if (!ad.Constant) continue;
                        list.Add(new AttributeValue(ad.Tag, ad.TextString));
                        locked.Add(ad.Tag);
                    }
                }
            }
            return list;
        }

        /// <summary>Chữ của thuộc tính; thuộc tính nhiều dòng lấy chữ thô (bỏ mã định dạng MText).</summary>
        public static string AttributeText(AttributeReference ar)
        {
            if (ar.IsMTextAttribute)
            {
                try { return ar.MTextAttribute.Text; }
                catch (Exception) { /* rơi xuống TextString */ }
            }
            return ar.TextString ?? string.Empty;
        }

        /// <summary>Có ít nhất một thuộc tính sửa được (không hằng).</summary>
        public static bool HasEditableAttributes(BlockReference br) => br.AttributeCollection.Count > 0;

        /// <summary>
        /// Khung bao của nội dung định nghĩa block (hệ tọa độ block, bỏ ATTDEF), đơn vị bản vẽ chưa nhân tỉ lệ.
        /// Null nếu block rỗng.
        /// </summary>
        public static Extents3d? DefinitionExtents(Transaction tr, BlockTableRecord def)
        {
            Extents3d? ext = null;
            foreach (ObjectId id in def)
            {
                if (id.ObjectClass.DxfName == "ATTDEF") continue;
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent) || !ent.Visible || IsHiddenLayer(tr, ent)) continue;
                try
                {
                    var e = ent.GeometricExtents;
                    if (ext == null) ext = e;
                    else
                    {
                        var x = ext.Value;
                        x.AddExtents(e);
                        ext = x;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Thực thể không có khung bao (ví dụ Ray, chữ rỗng): bỏ qua
                }
            }
            return ext;
        }

        private static bool IsHiddenLayer(Transaction tr, Entity ent)
        {
            try
            {
                var ltr = (LayerTableRecord)tr.GetObject(ent.LayerId, OpenMode.ForRead);
                return ltr.IsOff || ltr.IsFrozen;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// Viền khung giấy: hình chữ nhật (polyline kín 4 đỉnh, cạnh song song trục) lớn nhất trong định nghĩa block/XREF
        /// (xét cả block lồng 2 cấp), hệ tọa độ định nghĩa. Null nếu không có hình nào chiếm
        /// 95 % khung bao, hoặc 25 % và đúng tỉ lệ khổ giấy ISO.
        /// Dùng để bỏ phần thò ra ngoài khung (ghi chú, logo, đường cắt giấy) khi in theo khung.
        /// </summary>
        public static Extents3d? FrameRectangle(Transaction tr, BlockTableRecord def, Extents3d? all)
        {
            Extents3d? best = null;
            double bestArea = 0;
            FindRectangles(tr, def, Matrix3d.Identity, 0, ref best, ref bestArea);
            if (best == null || all == null) return best;
            var a = all.Value;
            double allArea = (a.MaxPoint.X - a.MinPoint.X) * (a.MaxPoint.Y - a.MinPoint.Y);
            if (bestArea >= 0.95 * allArea) return best;
            // Hình chiếm ít hơn chỉ nhận khi có tỉ lệ khổ giấy ISO (1:√2): tránh lấy nhầm vùng bản vẽ rồi cắt mất cột khung tên
            var r = best.Value;
            double w = r.MaxPoint.X - r.MinPoint.X, h = r.MaxPoint.Y - r.MinPoint.Y;
            double ratio = Math.Max(w, h) / Math.Min(w, h) / Math.Sqrt(2);
            return bestArea >= 0.25 * allArea && Math.Abs(ratio - 1) < 0.02 ? best : null;
        }

        private static void FindRectangles(Transaction tr, BlockTableRecord def, Matrix3d m, int depth, ref Extents3d? best, ref double bestArea)
        {
            foreach (ObjectId id in def)
            {
                string dxf = id.ObjectClass.DxfName;
                if (dxf == "LWPOLYLINE")
                {
                    var pl = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                    if (!pl.Visible || IsHiddenLayer(tr, pl)) continue;
                    var pts = new List<Point3d>();
                    for (int i = 0; i < pl.NumberOfVertices; i++)
                    {
                        if (Math.Abs(pl.GetBulgeAt(i)) > 1e-9) { pts = null!; break; }
                        pts.Add(pl.GetPoint3dAt(i).TransformBy(m));
                    }
                    if (pts == null) continue;
                    if (pts.Count == 5 && pts[0].DistanceTo(pts[4]) < 1e-6) pts.RemoveAt(4);
                    if (pts.Count != 4) continue;
                    if (!IsAxisRectangle(pts, out var ext)) continue;
                    double area = (ext.MaxPoint.X - ext.MinPoint.X) * (ext.MaxPoint.Y - ext.MinPoint.Y);
                    if (area > bestArea) { bestArea = area; best = ext; }
                }
                else if (dxf == "INSERT" && depth < 2)
                {
                    var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    if (!br.Visible || IsHiddenLayer(tr, br)) continue;
                    var inner = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                    FindRectangles(tr, inner, m * br.BlockTransform, depth + 1, ref best, ref bestArea);
                }
            }
        }

        private static bool IsAxisRectangle(List<Point3d> p, out Extents3d ext)
        {
            double minX = p.Min(q => q.X), maxX = p.Max(q => q.X), minY = p.Min(q => q.Y), maxY = p.Max(q => q.Y);
            ext = new Extents3d(new Point3d(minX, minY, 0), new Point3d(maxX, maxY, 0));
            double w = maxX - minX, h = maxY - minY;
            if (w <= 0 || h <= 0) return false;
            double tol = 1e-3 * Math.Max(w, h);
            foreach (var q in p)
            {
                bool onX = Math.Abs(q.X - minX) < tol || Math.Abs(q.X - maxX) < tol;
                bool onY = Math.Abs(q.Y - minY) < tol || Math.Abs(q.Y - maxY) < tol;
                if (!onX || !onY) return false;
            }
            // 4 góc khác nhau
            return p.Select(q => (Math.Round((q.X - minX) / w), Math.Round((q.Y - minY) / h))).Distinct().Count() == 4;
        }

        /// <summary>
        /// Khung tên trên bản vẽ: khung bao (trong không gian chứa) và kích thước theo đơn vị định nghĩa block.
        /// Dùng nội dung định nghĩa biến đổi bằng BlockTransform (không lấy thuộc tính thò ra ngoài khung).
        /// </summary>
        public static bool TryFrameGeometry(Transaction tr, BlockReference br, out Box2 bounds, out double defWidth,
                                            out double defHeight, out bool skewed)
        {
            bounds = default;
            defWidth = defHeight = 0;
            skewed = false;

            var def = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
            var ext = DefinitionExtents(tr, def);
            var rect = ext == null ? null : FrameRectangle(tr, def, ext);
            if (rect != null) ext = rect;
            if (ext == null)
            {
                try
                {
                    var g = br.GeometricExtents;
                    bounds = new Box2(g.MinPoint.X, g.MinPoint.Y, g.MaxPoint.X, g.MaxPoint.Y);
                    defWidth = bounds.Width;
                    defHeight = bounds.Height;
                    return defWidth > 0 && defHeight > 0;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception) { return false; }
            }

            var e = ext.Value;
            defWidth = e.MaxPoint.X - e.MinPoint.X;
            defHeight = e.MaxPoint.Y - e.MinPoint.Y;
            var m = br.BlockTransform;
            var corners = new[]
            {
                new Point3d(e.MinPoint.X, e.MinPoint.Y, 0).TransformBy(m),
                new Point3d(e.MaxPoint.X, e.MinPoint.Y, 0).TransformBy(m),
                new Point3d(e.MaxPoint.X, e.MaxPoint.Y, 0).TransformBy(m),
                new Point3d(e.MinPoint.X, e.MaxPoint.Y, 0).TransformBy(m),
            };
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var c in corners)
            {
                minX = Math.Min(minX, c.X);
                minY = Math.Min(minY, c.Y);
                maxX = Math.Max(maxX, c.X);
                maxY = Math.Max(maxY, c.Y);
            }
            bounds = new Box2(minX, minY, maxX, maxY);

            // Góc xoay không phải bội số 90° → vùng in bao ngoài lớn hơn khung
            double deg = br.Rotation * 180.0 / Math.PI;
            double r = Math.Abs(deg % 90.0);
            skewed = r > 0.01 && r < 89.99;
            // Xoay 90°/270°: khung trên bản vẽ đổi chiều so với định nghĩa
            if (!skewed && Math.Abs(Math.Round(deg / 90.0)) % 2 == 1)
            {
                double t = defWidth;
                defWidth = defHeight;
                defHeight = t;
            }
            return defWidth > 0 && defHeight > 0;
        }
    }
}
