using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using YFaster.Core.Json;
using YFaster.Core.SanNen;
using YFaster.Core.Services;

namespace YFaster.Civil3D.SanNen
{
    /// <summary>
    /// Lưu <see cref="SanNenSite"/> trong từ điển đối tượng của bản vẽ (NOD → "YT_SANNEN" → Xrecord "SITE"),
    /// dạng JSON cắt thành đoạn 250 ký tự. Mở lại bản vẽ vẫn còn lô, lưới và kết quả gần nhất.
    /// </summary>
    internal static class SiteStore
    {
        public const string DictName = "YT_SANNEN";
        private const string Key = "SITE";
        private const int Chunk = 250;

        public static SanNenSite Load(Transaction tr, Database db)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (!nod.Contains(DictName)) return new SanNenSite();
            var dict = (DBDictionary)tr.GetObject(nod.GetAt(DictName), OpenMode.ForRead);
            if (!dict.Contains(Key)) return new SanNenSite();
            var xr = (Xrecord)tr.GetObject(dict.GetAt(Key), OpenMode.ForRead);
            var sb = new StringBuilder();
            if (xr.Data != null)
                foreach (TypedValue tv in xr.Data)
                    if (tv.TypeCode == (short)DxfCode.Text) sb.Append((string)tv.Value);
            if (sb.Length == 0) return new SanNenSite();
            try
            {
                return JsonDto.Deserialize<SanNenSite>(sb.ToString()) ?? new SanNenSite();
            }
            catch (Exception ex)
            {
                throw new ServiceException("Dữ liệu san nền lưu trong bản vẽ bị hỏng: " + ex.Message, ex);
            }
        }

        public static void Save(Transaction tr, Database db, SanNenSite site)
        {
            if (site == null) throw new ArgumentNullException(nameof(site));
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            DBDictionary dict;
            if (nod.Contains(DictName))
            {
                dict = (DBDictionary)tr.GetObject(nod.GetAt(DictName), OpenMode.ForWrite);
            }
            else
            {
                nod.UpgradeOpen();
                dict = new DBDictionary();
                nod.SetAt(DictName, dict);
                tr.AddNewlyCreatedDBObject(dict, true);
            }

            string json = JsonDto.Serialize(site, false);
            var values = new List<TypedValue>();
            for (int i = 0; i < json.Length; i += Chunk)
                values.Add(new TypedValue((int)DxfCode.Text, json.Substring(i, Math.Min(Chunk, json.Length - i))));

            if (dict.Contains(Key))
            {
                var xr = (Xrecord)tr.GetObject(dict.GetAt(Key), OpenMode.ForWrite);
                xr.Data = new ResultBuffer(values.ToArray());
            }
            else
            {
                var xr = new Xrecord { Data = new ResultBuffer(values.ToArray()) };
                dict.SetAt(Key, xr);
                tr.AddNewlyCreatedDBObject(xr, true);
            }
        }

        /// <summary>Lô theo tên; không có → lỗi kèm danh sách lô.</summary>
        public static SanNenLot RequireLot(SanNenSite site, string name)
            => site.FindLot(name) ?? throw new ServiceException("Không có lô \"" + name + "\". Lô đã lưu: "
                                                                 + (site.Lots.Count == 0 ? "(chưa có, chạy YT_SN_LO)" : string.Join(", ", site.Lots.Select(l => l.Name))) + ".");
    }
}
