using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.Core.Geometry;
using YFaster.Core.Services;

namespace YFaster.AutoCAD.Infrastructure
{
    /// <summary>Tiện ích đọc/ghi bản vẽ dùng chung cho các dịch vụ (Civil 3D dùng lại).</summary>
    public static class DrawingHelpers
    {
        /// <summary>Handle dạng hex (ví dụ "2A3F") → ObjectId. Không tìm thấy/đã xóa → ServiceException.</summary>
        public static ObjectId FromHandle(Database db, string? handle, string what)
        {
            if (string.IsNullOrWhiteSpace(handle)) throw new ServiceException("Chưa chọn " + what + " (handle rỗng).");
            if (!long.TryParse(handle!.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long v))
                throw new ServiceException("Handle " + what + " không hợp lệ: " + handle);
            if (!db.TryGetObjectId(new Handle(v), out ObjectId id) || id.IsNull || id.IsErased)
                throw new ServiceException("Không tìm thấy " + what + " với handle " + handle + ".");
            return id;
        }

        /// <summary>
        /// Đọc đường bao khép kín thành đa giác phẳng (bỏ Z). Polyline: cung (bulge) được chia đoạn
        /// không quá 2° mỗi đoạn; Circle/Ellipse/Spline/Polyline2d/3d: lấy mẫu 256 điểm theo chiều dài.
        /// </summary>
        public static List<Pt2> ReadClosedBoundary(Transaction tr, ObjectId id)
        {
            if (!(tr.GetObject(id, OpenMode.ForRead) is Curve curve))
                throw new ServiceException("Ranh giới phải là đường cong (Polyline, Circle, Spline...).");

            bool closed = curve.Closed || curve.StartPoint.DistanceTo(curve.EndPoint) < 1e-6;
            if (!closed) throw new ServiceException("Ranh giới phải là đường khép kín (Closed).");

            var pts = new List<Pt2>();
            if (curve is Polyline pl)
            {
                int n = pl.NumberOfVertices;
                for (int i = 0; i < n; i++)
                {
                    var p = pl.GetPoint2dAt(i);
                    pts.Add(new Pt2(p.X, p.Y));
                    double bulge = pl.GetBulgeAt(i);
                    bool hasNext = i < n - 1 || pl.Closed;
                    if (Math.Abs(bulge) > 1e-12 && hasNext)
                    {
                        double sweep = 4 * Math.Atan(Math.Abs(bulge));
                        int steps = Math.Max(2, (int)Math.Ceiling(sweep / (2 * Math.PI / 180)));
                        double d0 = pl.GetDistanceAtParameter(i), d1 = pl.GetDistanceAtParameter(i + 1);
                        for (int k = 1; k < steps; k++)
                        {
                            var q = pl.GetPointAtDist(d0 + ((d1 - d0) * k / steps));
                            pts.Add(new Pt2(q.X, q.Y));
                        }
                    }
                }
            }
            else
            {
                double len = curve.GetDistanceAtParameter(curve.EndParam) - curve.GetDistanceAtParameter(curve.StartParam);
                const int samples = 256;
                for (int k = 0; k < samples; k++)
                {
                    var q = curve.GetPointAtDist(len * k / samples);
                    pts.Add(new Pt2(q.X, q.Y));
                }
            }

            var poly = Polygon2D.Normalize(pts, 1e-9);
            if (poly.Count < 3 || Polygon2D.Area(poly) <= 0) throw new ServiceException("Ranh giới có diện tích bằng 0.");
            return poly;
        }

        /// <summary>Tạo layer nếu chưa có (màu ACI), trả ObjectId. Cần Transaction ghi.</summary>
        public static ObjectId EnsureLayer(Transaction tr, Database db, string name, short colorIndex)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(name)) return lt[name];
            lt.UpgradeOpen();
            var ltr = new LayerTableRecord { Name = name, Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex) };
            var id = lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
            return id;
        }

        /// <summary>Thêm thực thể vào Model Space.</summary>
        public static ObjectId AddToModelSpace(Transaction tr, Database db, Entity ent)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
            var id = ms.AppendEntity(ent);
            tr.AddNewlyCreatedDBObject(ent, true);
            return id;
        }

        /// <summary>
        /// Kiểu chữ dùng font TrueType Arial (hiển thị đúng tiếng Việt Unicode; font .shx mặc định như txt.shx không có dấu).
        /// Tạo nếu chưa có.
        /// </summary>
        public static ObjectId EnsureUnicodeTextStyle(Transaction tr, Database db, string name = "YT_Arial")
        {
            var tt = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            if (tt.Has(name)) return tt[name];
            tt.UpgradeOpen();
            var rec = new TextStyleTableRecord
            {
                Name = name,
                Font = new Autodesk.AutoCAD.GraphicsInterface.FontDescriptor("Arial", false, false, 0, 0),
            };
            var id = tt.Add(rec);
            tr.AddNewlyCreatedDBObject(rec, true);
            return id;
        }

        /// <summary>Thêm DBText vào Model Space, căn theo điểm chèn (justify) cho trước.</summary>
        public static ObjectId AddText(Transaction tr, Database db, string text, Point3d at, double height, string layer,
                                       AttachmentPoint justify, ObjectId textStyle = default)
        {
            var t = new DBText { TextString = text, Height = height, Layer = layer, Position = at };
            if (!textStyle.IsNull) t.TextStyleId = textStyle;
            if (justify != AttachmentPoint.BaseLeft)
            {
                t.Justify = justify;
                t.AlignmentPoint = at;
            }
            var id = AddToModelSpace(tr, db, t);
            if (justify != AttachmentPoint.BaseLeft) t.AdjustAlignment(db);
            return id;
        }
    }
}
