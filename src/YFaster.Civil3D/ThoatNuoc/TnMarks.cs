using System;
using System.Linq;
using AcDb = Autodesk.AutoCAD.DatabaseServices;

namespace YFaster.Civil3D.ThoatNuoc
{
    /// <summary>
    /// Đánh dấu XData "YT_TN" / "GIENG_DASO" trên giếng đã được YT_TN_GIENG đánh số. Ghi cùng giao dịch đổi tên nên Ctrl+Z hoàn tác cả hai.
    /// Dùng để đánh số theo dòng chảy dừng ở giếng đã đánh số (nhánh sau không đổi tên lại tuyến chính).
    /// </summary>
    internal static class TnMarks
    {
        public const string App = "YT_TN";
        private const string Tag = "GIENG_DASO";

        public static bool IsNumbered(AcDb.DBObject o)
        {
            try
            {
                using (var rb = o.GetXDataForApplication(App))
                    return rb != null && rb.AsArray().Any(v => v.TypeCode == (short)AcDb.DxfCode.ExtendedDataAsciiString && Tag.Equals(v.Value as string, StringComparison.Ordinal));
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Gắn dấu (đối tượng mở ForWrite).</summary>
        public static void Mark(AcDb.Transaction tr, AcDb.Database db, AcDb.DBObject o)
        {
            EnsureRegApp(tr, db);
            o.XData = new AcDb.ResultBuffer(
                new AcDb.TypedValue((int)AcDb.DxfCode.ExtendedDataRegAppName, App),
                new AcDb.TypedValue((int)AcDb.DxfCode.ExtendedDataAsciiString, Tag));
        }

        /// <summary>Xóa dấu (đối tượng mở ForWrite); trả true nếu có dấu.</summary>
        public static bool Clear(AcDb.DBObject o)
        {
            if (!IsNumbered(o)) return false;
            o.XData = new AcDb.ResultBuffer(new AcDb.TypedValue((int)AcDb.DxfCode.ExtendedDataRegAppName, App));
            return true;
        }

        private static void EnsureRegApp(AcDb.Transaction tr, AcDb.Database db)
        {
            var rat = (AcDb.RegAppTable)tr.GetObject(db.RegAppTableId, AcDb.OpenMode.ForRead);
            if (rat.Has(App)) return;
            rat.UpgradeOpen();
            var r = new AcDb.RegAppTableRecord { Name = App };
            rat.Add(r);
            tr.AddNewlyCreatedDBObject(r, true);
        }
    }
}
