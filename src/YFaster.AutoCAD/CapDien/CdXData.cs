using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using YFaster.Core.CapDien;
using YFaster.Core.Services;

namespace YFaster.AutoCAD.CapDien
{
    /// <summary>Dữ liệu YT_CD_COT ghi trên mỗi block cột, đủ để đưa cột về đúng chỗ khi tuyến thay đổi.</summary>
    public sealed class PoleTag
    {
        public string AlignmentHandle { get; set; } = string.Empty;
        public string AlignmentName { get; set; } = string.Empty;
        public PoleSide Side { get; set; }
        public string PoleName { get; set; } = string.Empty;
        public double Station { get; set; }
        /// <summary>Dương = bên phải.</summary>
        public double Offset { get; set; }
        /// <summary>Tọa độ lúc lệnh đặt cột. Khác vị trí hiện tại = người dùng đã dời tay.</summary>
        public double X { get; set; }
        public double Y { get; set; }
        /// <summary>Góc theo tuyến lúc lệnh đặt cột (rad). Người dùng xoay thêm thì phần xoay thêm được giữ khi cập nhật.</summary>
        public double Rotation { get; set; }
        /// <summary>Góc cộng thêm người dùng nhập khi rải (rad).</summary>
        public double ExtraRotation { get; set; }
        /// <summary>Block xoay theo tuyến.</summary>
        public bool RotateToRoad { get; set; }
        /// <summary>Cột thêm bằng nút Thêm cột: rải lại không xóa.</summary>
        public bool Manual { get; set; }
        /// <summary>Cột đã dời tay và được nhận vị trí mới: thay cho vị trí chuẩn gần nhất khi rải lại.</summary>
        public bool Placed { get; set; }
        /// <summary>Handle của chính block lúc ghi. Khác handle hiện tại = block được chép từ cột khác.</summary>
        public string Self { get; set; } = string.Empty;
    }

    /// <summary>XData "YT_CD" trên block cột ("COT") và trên đường cáp ("CAP").</summary>
    public static class CdXData
    {
        public const string App = "YT_CD";
        private const string PoleKey = "COT", CableKey = "CAP";

        /// <summary>Giới hạn chuỗi XData của AutoCAD.</summary>
        private const int MaxText = 255;

        public static PoleTag? ReadPole(DBObject o)
        {
            var v = Read(o, PoleKey);
            if (v == null) return null;
            try
            {
                var s = v.Where(x => x.TypeCode == (short)DxfCode.ExtendedDataAsciiString || x.TypeCode == (short)DxfCode.ExtendedDataHandle)
                         .Select(x => Convert.ToString(x.Value) ?? string.Empty).ToList();
                var d = v.Where(x => x.TypeCode == (short)DxfCode.ExtendedDataReal).Select(x => Convert.ToDouble(x.Value)).ToList();
                var n = v.Where(x => x.TypeCode == (short)DxfCode.ExtendedDataInteger16).Select(x => Convert.ToInt32(x.Value)).ToList();
                if (s.Count < 5 || d.Count < 6 || n.Count < 4) return null;
                return new PoleTag
                {
                    AlignmentHandle = s[1], AlignmentName = s[2], PoleName = s[3], Self = s[4],
                    Station = d[0], Offset = d[1], X = d[2], Y = d[3], Rotation = d[4], ExtraRotation = d[5],
                    Side = (PoleSide)n[0], RotateToRoad = n[1] != 0, Manual = n[2] != 0, Placed = n[3] != 0,
                };
            }
            catch (Exception ex) when (ex is InvalidCastException || ex is FormatException || ex is OverflowException)
            {
                return null;
            }
        }

        /// <summary>Ghi dữ liệu cột (đối tượng mở ForWrite).</summary>
        public static void WritePole(Transaction tr, Database db, DBObject o, PoleTag t)
        {
            EnsureRegApp(tr, db);
            using (var rb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, App),
                Text(PoleKey),
                // Mã 1005: AutoCAD tự đổi handle khi chép cả cột và tuyến sang bản vẽ khác
                new TypedValue((int)DxfCode.ExtendedDataHandle, t.AlignmentHandle.Length > 0 ? t.AlignmentHandle : "0"),
                Text(t.AlignmentName), Text(t.PoleName),
                Text(o.Handle.ToString()), // ghi dạng chuỗi để AutoCAD không tự đổi khi chép
                Real(t.Station), Real(t.Offset), Real(t.X), Real(t.Y), Real(t.Rotation), Real(t.ExtraRotation),
                Int((int)t.Side), Int(t.RotateToRoad ? 1 : 0), Int(t.Manual ? 1 : 0), Int(t.Placed ? 1 : 0)))
                o.XData = rb;
        }

        public static CableSpec? ReadCable(DBObject o)
        {
            var v = Read(o, CableKey);
            if (v == null) return null;
            var s = v.Where(x => x.TypeCode == (short)DxfCode.ExtendedDataAsciiString).Select(x => x.Value as string ?? string.Empty).ToList();
            var n = v.Where(x => x.TypeCode == (short)DxfCode.ExtendedDataInteger16).Select(x => Convert.ToInt32(x.Value)).ToList();
            return s.Count < 4 || n.Count < 1 ? null : new CableSpec { CableType = s[1], Section = s[2], Conduit = s[3], Strands = n[0] };
        }

        public static void WriteCable(Transaction tr, Database db, DBObject o, CableSpec c)
        {
            EnsureRegApp(tr, db);
            using (var rb = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, App), Text(CableKey),
                                             Text(c.CableType.Trim()), Text(c.Section.Trim()), Text(c.Conduit.Trim()), Int(c.Strands)))
                o.XData = rb;
        }

        /// <summary>Xóa dữ liệu YT_CD (đối tượng mở ForWrite).</summary>
        public static void Clear(DBObject o)
        {
            using (var rb = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, App))) o.XData = rb;
        }

        /// <summary>Báo lỗi trước khi ghi nếu chuỗi dài quá giới hạn XData.</summary>
        public static void CheckText(string? text, string what)
        {
            if ((text ?? string.Empty).Length > MaxText) throw new ServiceException(what + " dài quá " + MaxText + " ký tự.");
        }

        private static List<TypedValue>? Read(DBObject o, string key)
        {
            using (var rb = o.GetXDataForApplication(App))
            {
                if (rb == null) return null;
                var v = rb.AsArray().ToList();
                var first = v.FirstOrDefault(x => x.TypeCode == (short)DxfCode.ExtendedDataAsciiString);
                return key.Equals(first.Value as string, StringComparison.Ordinal) ? v : null;
            }
        }

        private static TypedValue Text(string s) => new TypedValue((int)DxfCode.ExtendedDataAsciiString, s.Length > MaxText ? s.Substring(0, MaxText) : s);

        private static TypedValue Real(double v) => new TypedValue((int)DxfCode.ExtendedDataReal, v);

        private static TypedValue Int(int v) => new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)v);

        private static void EnsureRegApp(Transaction tr, Database db)
        {
            var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (rat.Has(App)) return;
            rat.UpgradeOpen();
            var r = new RegAppTableRecord { Name = App };
            rat.Add(r);
            tr.AddNewlyCreatedDBObject(r, true);
        }
    }
}
