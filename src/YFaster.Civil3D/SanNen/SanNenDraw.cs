using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.Infrastructure;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;

namespace YFaster.Civil3D.SanNen
{
    /// <summary>
    /// Vẽ đối tượng san nền v2 và gắn XData "YT_SN" (tên lô, loại) để xóa/vẽ lại đúng đối tượng của tool.
    /// Loại: LUOI (đường lưới), O (block ô), NUT (block nút), GHEP (viền ô ghép), BANG (bảng CAD).
    /// </summary>
    internal static class SanNenDraw
    {
        public const string App = "YT_SN";
        public const string KindGrid = "LUOI", KindCell = "O", KindNode = "NUT", KindMerged = "GHEP", KindTable = "BANG", KindZero = "PHANCACH";
        public const string BlockCell = "YT_SN_O", BlockNode = "YT_SN_NUT";
        public const string LayerGrid = "YT_SN_LUOI", LayerCell = "YT_SN_O", LayerNode = "YT_SN_NUT", LayerMerged = "YT_SN_GHEP",
                            LayerTable = "YT_SN_BANG", LayerTn = "YT_SN_TN", LayerTk = "YT_SN_TK", LayerCc = "YT_SN_CC", LayerZero = "YT_SN_PHANCACH";
        public const short ColorCut = 1, ColorFill = 2;

        public static void EnsureRegApp(Transaction tr, Database db)
        {
            var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (rat.Has(App)) return;
            rat.UpgradeOpen();
            var r = new RegAppTableRecord { Name = App };
            rat.Add(r);
            tr.AddNewlyCreatedDBObject(r, true);
        }

        public static void Tag(Entity e, string lot, string kind)
        {
            e.XData = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, App),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, lot),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, kind));
        }

        /// <summary>Đọc (lô, loại) từ XData; không phải đối tượng tool → null.</summary>
        public static (string Lot, string Kind)? ReadTag(Entity e)
        {
            using (var rb = e.GetXDataForApplication(App))
            {
                if (rb == null) return null;
                var vals = rb.AsArray();
                if (vals.Length < 3) return null;
                return ((string)vals[1].Value, (string)vals[2].Value);
            }
        }

        /// <summary>Xóa đối tượng tool trong Model Space thuộc các lô (null = mọi lô) và các loại (null = mọi loại).</summary>
        public static int DeleteTagged(Transaction tr, Database db, ICollection<string>? lots, ICollection<string>? kinds)
        {
            var lotSet = lots == null ? null : new HashSet<string>(lots.Select(l => l.Trim()), StringComparer.OrdinalIgnoreCase);
            var kindSet = kinds == null ? null : new HashSet<string>(kinds, StringComparer.OrdinalIgnoreCase);
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            int n = 0;
            foreach (ObjectId id in ms)
            {
                if (id.IsErased) continue;
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                var tag = ReadTag(e);
                if (tag == null) continue;
                if (lotSet != null && !lotSet.Contains(tag.Value.Lot)) continue;
                if (kindSet != null && !kindSet.Contains(tag.Value.Kind)) continue;
                e.UpgradeOpen();
                e.Erase();
                n++;
            }
            return n;
        }

        public static void EnsureLayers(Transaction tr, Database db)
        {
            DrawingHelpers.EnsureLayer(tr, db, LayerGrid, 8);
            DrawingHelpers.EnsureLayer(tr, db, LayerCell, 7);
            DrawingHelpers.EnsureLayer(tr, db, LayerNode, 7);
            DrawingHelpers.EnsureLayer(tr, db, LayerMerged, 2);
            DrawingHelpers.EnsureLayer(tr, db, LayerTable, 7);
            DrawingHelpers.EnsureLayer(tr, db, LayerTn, 3);
            DrawingHelpers.EnsureLayer(tr, db, LayerTk, 1);
            DrawingHelpers.EnsureLayer(tr, db, LayerCc, 4);
            DrawingHelpers.EnsureLayer(tr, db, LayerZero, 6);
        }

        /// <summary>
        /// Block ô (kích thước ở tỉ lệ 1, như mẫu của đơn vị): vòng tròn R4, 2 vạch ngang, 4 thuộc tính
        /// TenO (trên), DienTich và Caodotrungbinh (giữa), KhoiLuong (dưới). Đã có trong bản vẽ thì dùng block đó.
        /// </summary>
        public static ObjectId EnsureCellBlock(Transaction tr, Database db, ObjectId textStyle)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (bt.Has(BlockCell)) return bt[BlockCell];
            var btr = new BlockTableRecord { Name = BlockCell, Origin = Point3d.Origin };
            bt.UpgradeOpen();
            var id = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);

            void Add(Entity e)
            {
                e.Layer = "0";
                btr.AppendEntity(e);
                tr.AddNewlyCreatedDBObject(e, true);
            }
            Add(new Circle(Point3d.Origin, Vector3d.ZAxis, 4.0));
            double yl = 1.3, xl = Math.Sqrt((4.0 * 4.0) - (yl * yl));
            Add(new Line(new Point3d(-xl, yl, 0), new Point3d(xl, yl, 0)));
            Add(new Line(new Point3d(-xl, -yl, 0), new Point3d(xl, -yl, 0)));
            Add(Att("TenO", "Tên ô", "H1:C1", new Point3d(0, 2.3, 0), 1.1, 3, textStyle));
            Add(Att("DienTich", "Diện tích (m2)", "0.00", new Point3d(0, 0.6, 0), 0.9, 4, textStyle));
            Add(Att("Caodotrungbinh", "Chiều cao TB (m)", "0.00", new Point3d(0, -0.6, 0), 0.9, 2, textStyle));
            Add(Att("KhoiLuong", "Khối lượng ròng (m3)", "0.00", new Point3d(0, -2.3, 0), 1.1, 2, textStyle));
            return id;
        }

        /// <summary>
        /// Block nút: dấu chữ thập nhỏ, 3 thuộc tính cao 0,8: CDTN (trái, layer YT_SN_TN), CDTK (phải, YT_SN_TK),
        /// ChenhCao (dưới phải, YT_SN_CC). Mỗi thuộc tính một layer để bật/tắt, đổi màu.
        /// </summary>
        public static ObjectId EnsureNodeBlock(Transaction tr, Database db, ObjectId textStyle)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (bt.Has(BlockNode)) return bt[BlockNode];
            var btr = new BlockTableRecord { Name = BlockNode, Origin = Point3d.Origin };
            bt.UpgradeOpen();
            var id = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);

            void Add(Entity e, string layer)
            {
                e.Layer = layer;
                btr.AppendEntity(e);
                tr.AddNewlyCreatedDBObject(e, true);
            }
            Add(new Line(new Point3d(-0.3, 0, 0), new Point3d(0.3, 0, 0)), "0");
            Add(new Line(new Point3d(0, -0.3, 0), new Point3d(0, 0.3, 0)), "0");
            var tn = Att("CDTN", "Cao độ tự nhiên", "0.00", new Point3d(-0.3, 0.3, 0), 0.8, 256, textStyle, AttachmentPoint.BottomRight);
            var tk = Att("CDTK", "Cao độ thiết kế", "0.00", new Point3d(0.3, 0.3, 0), 0.8, 256, textStyle, AttachmentPoint.BottomLeft);
            var cc = Att("ChenhCao", "Chênh cao (TK − TN)", "0.00", new Point3d(0.3, -0.3, 0), 0.8, 256, textStyle, AttachmentPoint.TopLeft);
            Add(tn, LayerTn);
            Add(tk, LayerTk);
            Add(cc, LayerCc);
            return id;
        }

        private static AttributeDefinition Att(string tag, string prompt, string def, Point3d at, double h, short color, ObjectId style,
                                               AttachmentPoint just = AttachmentPoint.MiddleCenter)
        {
            var a = new AttributeDefinition
            {
                Tag = tag,
                Prompt = prompt,
                TextString = def,
                Height = h,
                Position = at,
                Justify = just,
                AlignmentPoint = at,
                ColorIndex = color,
                LockPositionInBlock = true,
            };
            if (!style.IsNull) a.TextStyleId = style;
            return a;
        }

        /// <summary>Chèn block có thuộc tính; values theo Tag (không phân biệt hoa thường); colors ghi đè màu theo Tag.</summary>
        public static BlockReference InsertBlock(Transaction tr, Database db, ObjectId blockId, Point3d at, double scale, double rotation,
                                                 string layer, IDictionary<string, string> values, IDictionary<string, short>? colors = null)
        {
            var br = new BlockReference(at, blockId)
            {
                ScaleFactors = new Scale3d(scale),
                Rotation = rotation,
                Layer = layer,
            };
            DrawingHelpers.AddToModelSpace(tr, db, br);
            var btr = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            if (!btr.HasAttributeDefinitions) return br;
            foreach (ObjectId eid in btr)
            {
                if (!(tr.GetObject(eid, OpenMode.ForRead) is AttributeDefinition ad) || ad.Constant) continue;
                var ar = new AttributeReference();
                ar.SetAttributeFromBlock(ad, br.BlockTransform);
                string? v = values.FirstOrDefault(kv => string.Equals(kv.Key, ad.Tag, StringComparison.OrdinalIgnoreCase)).Value;
                ar.TextString = v ?? string.Empty;
                if (colors != null)
                {
                    var c = colors.FirstOrDefault(kv => string.Equals(kv.Key, ad.Tag, StringComparison.OrdinalIgnoreCase));
                    if (c.Key != null) ar.ColorIndex = c.Value;
                }
                br.AttributeCollection.AppendAttribute(ar);
                tr.AddNewlyCreatedDBObject(ar, true);
                if (ar.Justify != AttachmentPoint.BaseLeft) ar.AdjustAlignment(db);
            }
            return br;
        }

        /// <summary>Góc đặt chữ dễ đọc: góc lưới đưa về (−90°, 90°].</summary>
        public static double ReadableRotation(double gridAngleDeg)
        {
            double a = GridFrame.NormalizeAngle(gridAngleDeg);
            if (a > 90 && a <= 270) a -= 180;
            else if (a > 270) a -= 360;
            return a * Math.PI / 180.0;
        }

        public static short CutColor(SanNenSite s) => (short)(s.ColorCut >= 1 && s.ColorCut <= 255 ? s.ColorCut : ColorCut);

        public static short FillColor(SanNenSite s) => (short)(s.ColorFill >= 1 && s.ColorFill <= 255 ? s.ColorFill : ColorFill);

        /// <summary>Mã loại XData của từng loại đối tượng.</summary>
        public static string KindCode(SanNenObjectKind k)
            => k switch
            {
                SanNenObjectKind.Luoi => KindGrid,
                SanNenObjectKind.O => KindCell,
                SanNenObjectKind.Nut => KindNode,
                SanNenObjectKind.Ghep => KindMerged,
                _ => KindZero,
            };

        public static string Fmt(double v, int d)
        {
            double r = Math.Round(v, d, MidpointRounding.AwayFromZero);
            if (r == 0) r = 0; // bỏ "-0.00" (.NET Core in dấu âm cho −0)
            return r.ToString("F" + d.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        /// <summary>Vẽ kết quả một lô: lưới cắt theo ranh, viền ô ghép, block ô, block nút.</summary>
        public static int DrawLot(Transaction tr, Database db, MultiLotResult all, GridVolumeResult lot, IReadOnlyList<Pt2> boundary,
                                  SanNenSite site, MultiLotInput opt)
        {
            int n = 0;
            string name = lot.AreaName;
            int d = opt.Decimals ?? site.Decimals, de = site.ElevationDecimals;
            double scale = site.EffectiveBlockScale();
            double rot = ReadableRotation(all.GridAngleDeg);
            var style = DrawingHelpers.EnsureUnicodeTextStyle(tr, db);

            if (opt.DrawGrid)
            {
                foreach (var (a, b) in MultiLotCalculator.GridSegments(all, boundary))
                {
                    var ln = new Line(new Point3d(a.X, a.Y, 0), new Point3d(b.X, b.Y, 0)) { Layer = LayerGrid };
                    DrawingHelpers.AddToModelSpace(tr, db, ln);
                    Tag(ln, name, KindGrid);
                    n++;
                }
            }

            if (opt.DrawMerged)
            {
                foreach (var c in lot.Cells.Where(c => c.Merged && c.Vertices.Count >= 3))
                {
                    var pl = new Polyline();
                    for (int k = 0; k < c.Vertices.Count; k++) pl.AddVertexAt(k, new Point2d(c.Vertices[k].X, c.Vertices[k].Y), 0, 0, 0);
                    pl.Closed = true;
                    pl.Layer = LayerMerged;
                    DrawingHelpers.AddToModelSpace(tr, db, pl);
                    Tag(pl, name, KindMerged);
                    n++;
                }
            }

            if (opt.DrawCellBlocks)
            {
                var blk = EnsureCellBlock(tr, db, style);
                foreach (var c in lot.Cells)
                {
                    bool missing = c.Status == CellStatus.ThieuCaoDo;
                    double h = c.Area > 0 ? c.Net / c.Area : 0;
                    var values = new Dictionary<string, string>
                    {
                        ["TenO"] = c.Name,
                        ["DienTich"] = Fmt(c.Area, d),
                        ["KhoiLuong"] = missing ? "?" : Fmt(c.Net, d),
                        ["Caodotrungbinh"] = missing ? "?" : Fmt(h, de),
                    };
                    var colors = new Dictionary<string, short>
                    {
                        ["KhoiLuong"] = Fmt(c.Net, d).StartsWith("-", StringComparison.Ordinal) ? CutColor(site) : FillColor(site),
                        ["Caodotrungbinh"] = Fmt(c.Net, d).StartsWith("-", StringComparison.Ordinal) ? CutColor(site) : FillColor(site),
                    };
                    var br = InsertBlock(tr, db, blk, new Point3d(c.LabelX, c.LabelY, 0), scale, rot, LayerCell, values, colors);
                    Tag(br, name, KindCell);
                    n++;
                }
            }

            if (opt.DrawNodeBlocks)
            {
                var blk = EnsureNodeBlock(tr, db, style);
                foreach (var nd in MultiLotCalculator.NodesInside(lot, boundary))
                {
                    var values = new Dictionary<string, string>
                    {
                        ["CDTN"] = nd.ExistingZ.HasValue ? Fmt(nd.ExistingZ.Value, de) : "?",
                        ["CDTK"] = nd.DesignZ.HasValue ? Fmt(nd.DesignZ.Value, de) : "?",
                        ["ChenhCao"] = nd.Height.HasValue ? (nd.Height.Value >= 0 ? "+" : string.Empty) + Fmt(nd.Height.Value, de) : "?",
                    };
                    var br = InsertBlock(tr, db, blk, new Point3d(nd.X, nd.Y, 0), scale, rot, LayerNode, values);
                    Tag(br, name, KindNode);
                    n++;
                }
                // Điểm trên ranh lô (giao lưới – ranh, đỉnh ranh): cao độ thật dùng để tính ô lẻ
                foreach (var v in MultiLotCalculator.BoundaryPoints(lot))
                {
                    double? hz = v.ExistingZ.HasValue && v.DesignZ.HasValue ? v.DesignZ - v.ExistingZ : null;
                    var values = new Dictionary<string, string>
                    {
                        ["CDTN"] = v.ExistingZ.HasValue ? Fmt(v.ExistingZ.Value, de) : "?",
                        ["CDTK"] = v.DesignZ.HasValue ? Fmt(v.DesignZ.Value, de) : "?",
                        ["ChenhCao"] = hz.HasValue ? (hz.Value >= 0 ? "+" : string.Empty) + Fmt(hz.Value, de) : "?",
                    };
                    var br = InsertBlock(tr, db, blk, new Point3d(v.X, v.Y, 0), scale, rot, LayerNode, values);
                    Tag(br, name, KindNode);
                    n++;
                }
            }
            return n;
        }
    }
}
