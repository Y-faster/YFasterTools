using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.CapDien;
using YFaster.AutoCAD.Infrastructure;
using YFaster.Civil3D.SanNen;
using YFaster.Core;
using YFaster.Core.Services;

namespace YFaster.Civil3D.CapDien
{
    /// <summary>Block cột: tìm block của người dùng hoặc tạo block mặc định, ghi thuộc tính, dời chỗ kèm thuộc tính.</summary>
    internal static class PoleBlock
    {
        public const string DefaultName = "YT_CD_COT", Layer = "YT_CD_COT";

        public static ObjectId Resolve(Transaction tr, Database db, string name, List<string> notes)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (name.Length == 0 || string.Equals(name, DefaultName, StringComparison.OrdinalIgnoreCase))
                return bt.Has(DefaultName) ? bt[DefaultName] : CreateDefault(tr, db, bt);
            if (!bt.Has(name)) throw new ServiceException("Bản vẽ không có block \"" + name + "\".");
            var def = (BlockTableRecord)tr.GetObject(bt[name], OpenMode.ForRead);
            if (def.IsLayout || def.IsFromExternalReference || def.IsDependent) throw new ServiceException("\"" + name + "\" không phải block dùng để chèn được.");
            bool hasName = def.Cast<ObjectId>().Select(id => tr.GetObject(id, OpenMode.ForRead)).OfType<AttributeDefinition>()
                .Any(a => !a.Constant && CdReader.NameTags.Contains(a.Tag, StringComparer.OrdinalIgnoreCase));
            if (!hasName) notes.Add("Block " + name + " không có thuộc tính tên cột (TENCOT, SOCOT, TEN...): tên cột chỉ có trong bảng, không hiện trên bản vẽ.");
            return bt[name];
        }

        /// <summary>Ký hiệu cột: vòng tròn và cần đèn theo trục Y (hướng vào tim tuyến), tên cột phía sau.</summary>
        private static ObjectId CreateDefault(Transaction tr, Database db, BlockTable bt)
        {
            var style = DrawingHelpers.EnsureUnicodeTextStyle(tr, db);
            var btr = new BlockTableRecord { Name = DefaultName, Origin = Point3d.Origin };
            bt.UpgradeOpen();
            var id = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);
            void Append(Entity e)
            {
                e.Layer = "0";
                btr.AppendEntity(e);
                tr.AddNewlyCreatedDBObject(e, true);
            }
            Append(new Circle(Point3d.Origin, Vector3d.ZAxis, 0.35));
            Append(new Line(new Point3d(0, 0.35, 0), new Point3d(0, 1.5, 0)));
            Append(new Circle(new Point3d(0, 1.75, 0), Vector3d.ZAxis, 0.25));
            Append(Att("TENCOT", "Tên cột", new Point3d(0, -1.1, 0), 0.9, style, false));
            Append(Att(CdReader.RouteTag, "Tuyến", new Point3d(0, -2.4, 0), 0.6, style, true));
            Append(Att(CdReader.StationTag, "Lý trình", new Point3d(0, -3.4, 0), 0.6, style, true));
            return id;
        }

        private static AttributeDefinition Att(string tag, string prompt, Point3d at, double h, ObjectId style, bool invisible)
        {
            var a = new AttributeDefinition
            {
                Tag = tag, Prompt = prompt, TextString = string.Empty, Height = h, Position = at, Justify = AttachmentPoint.MiddleCenter, AlignmentPoint = at,
                Invisible = invisible, LockPositionInBlock = false,
            };
            if (!style.IsNull) a.TextStyleId = style;
            return a;
        }

        /// <summary>Giá trị thuộc tính theo thẻ; tên cột ghi vào mọi thẻ tên thường gặp có trong block.</summary>
        public static Dictionary<string, string> Values(string name, string alignment, double station)
        {
            var d = CdReader.NameTags.ToDictionary(t => t, t => name, StringComparer.OrdinalIgnoreCase);
            d[CdReader.RouteTag] = alignment;
            d[CdReader.StationTag] = StationFormatter.Format(station);
            return d;
        }

        /// <summary>Thêm giá trị mặc định của các thuộc tính khác trong block (chiều cao, công suất...) để cột mới không bị trống các ô đó.</summary>
        public static void AddDefaults(Transaction tr, ObjectId block, IDictionary<string, string> values)
        {
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(block, OpenMode.ForRead))
                if (tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition ad && !values.ContainsKey(ad.Tag)) values[ad.Tag] = ad.TextString;
        }

        /// <summary>Ghi các thuộc tính có trong <paramref name="values"/>; thuộc tính khác của block giữ nguyên.</summary>
        public static void Write(Transaction tr, BlockReference br, IReadOnlyDictionary<string, string> values)
        {
            foreach (var ar in Attributes(tr, br))
            {
                if (ar.IsConstant || !values.TryGetValue(ar.Tag, out string? v) || ar.TextString == v) continue;
                ar.UpgradeOpen();
                ar.TextString = v;
                if (ar.Justify != AttachmentPoint.BaseLeft) ar.AdjustAlignment(br.Database);
            }
        }

        /// <summary>Dời và xoay block; thuộc tính không tự đi theo khi đặt Position nên biến đổi từng thuộc tính.</summary>
        public static void Move(Transaction tr, BlockReference br, Point3d at, double rotation)
        {
            var m = Matrix3d.Displacement(at - br.Position) * Matrix3d.Rotation(rotation - br.Rotation, br.Normal, br.Position);
            br.Position = at;
            br.Rotation = rotation;
            foreach (var ar in Attributes(tr, br))
            {
                ar.UpgradeOpen();
                ar.TransformBy(m);
            }
            AlignText(tr, br);
        }

        /// <summary>Block mặc định: tên cột luôn đọc được (không lộn ngược).</summary>
        public static void AlignText(Transaction tr, BlockReference br)
        {
            if (!string.Equals(br.Name, DefaultName, StringComparison.OrdinalIgnoreCase)) return;
            foreach (var ar in Attributes(tr, br))
            {
                if (!ar.IsWriteEnabled) ar.UpgradeOpen();
                ar.Rotation = SanNenDraw.ReadableRotation(br.Rotation * 180 / Math.PI);
                if (ar.Justify != AttachmentPoint.BaseLeft) ar.AdjustAlignment(br.Database);
            }
        }

        private static List<AttributeReference> Attributes(Transaction tr, BlockReference br)
            => br.AttributeCollection.Cast<ObjectId>().Where(id => !id.IsErased).Select(id => tr.GetObject(id, OpenMode.ForRead)).OfType<AttributeReference>().ToList();
    }
}
