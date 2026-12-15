using System;
using System.Collections.Generic;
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
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent) || !ent.Visible) continue;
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
