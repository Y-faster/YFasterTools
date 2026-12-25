using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using YFaster.Core.KhaoSat;
using CivilDb = Autodesk.Civil.DatabaseServices;

namespace YFaster.Civil3D.Common
{
    /// <summary>Hỏi tham số trên dòng lệnh/hộp thoại tệp. Hủy (Esc) → null.</summary>
    internal static class Prompts
    {
        public const string PointFileFilter = "Tệp điểm (*.txt;*.csv;*.pnt;*.dat)|*.txt;*.csv;*.pnt;*.dat|Tất cả tệp (*.*)|*.*";

        public static string? OpenFile(string title, string filter)
        {
            using (var dlg = new OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
        }

        public static string? SaveFile(string title, string filter, string defaultName)
        {
            using (var dlg = new SaveFileDialog { Title = title, Filter = filter, FileName = defaultName, OverwritePrompt = true, AddExtension = true })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
        }

        /// <summary>Hỏi từ khóa. keywords: cặp (tên toàn cục ASCII, tên hiển thị tiếng Việt).</summary>
        public static string? Keyword(Editor ed, string message, string defaultKey, params (string Key, string Display)[] keywords)
        {
            var o = new PromptKeywordOptions("\n" + message);
            foreach (var k in keywords) o.Keywords.Add(k.Key, k.Key, k.Display);
            o.Keywords.Default = defaultKey;
            o.AllowNone = true;
            var r = ed.GetKeywords(o);
            if (r.Status == PromptStatus.None) return defaultKey;
            return r.Status == PromptStatus.OK ? r.StringResult : null;
        }

        public static bool? YesNo(Editor ed, string message, bool defaultYes)
        {
            string? k = Keyword(ed, message, defaultYes ? "Co" : "Khong", ("Co", "Có"), ("Khong", "Không"));
            return k == null ? (bool?)null : k == "Co";
        }

        /// <summary>Số thực; Enter = giá trị mặc định (nếu có) hoặc null khi allowEmpty; Esc → hủy (cancelled = true).</summary>
        public static double? Double(Editor ed, string message, double? defaultValue, bool allowEmpty, out bool cancelled)
        {
            var o = new PromptDoubleOptions("\n" + message) { AllowNone = allowEmpty || defaultValue.HasValue };
            if (defaultValue.HasValue)
            {
                o.DefaultValue = defaultValue.Value;
                o.UseDefaultValue = true;
            }
            var r = ed.GetDouble(o);
            cancelled = r.Status != PromptStatus.OK && r.Status != PromptStatus.None;
            if (r.Status == PromptStatus.OK) return r.Value;
            if (r.Status == PromptStatus.None) return defaultValue;
            return null;
        }

        public static string? Text(Editor ed, string message, string defaultValue)
        {
            var o = new PromptStringOptions("\n" + message + (defaultValue.Length > 0 ? " <" + defaultValue + ">" : "") + ": ") { AllowSpaces = true };
            var r = ed.GetString(o);
            if (r.Status != PromptStatus.OK) return null;
            return string.IsNullOrWhiteSpace(r.StringResult) ? defaultValue : r.StringResult.Trim();
        }

        public static ObjectId PickSurface(Editor ed, string message)
        {
            var o = new PromptEntityOptions("\n" + message);
            o.SetRejectMessage("\nĐối tượng không phải mặt Civil 3D.");
            o.AddAllowedClass(typeof(CivilDb.Surface), false);
            var r = ed.GetEntity(o);
            return r.Status == PromptStatus.OK ? r.ObjectId : ObjectId.Null;
        }

        public static ObjectId PickBoundary(Editor ed, string message)
        {
            var o = new PromptEntityOptions("\n" + message);
            o.SetRejectMessage("\nCần polyline/đường cong khép kín.");
            o.AddAllowedClass(typeof(Curve), false);
            var r = ed.GetEntity(o);
            return r.Status == PromptStatus.OK ? r.ObjectId : ObjectId.Null;
        }

        /// <summary>Danh sách layer, cách nhau bằng dấu phẩy; Enter = mọi layer; Esc → null.</summary>
        public static System.Collections.Generic.List<string>? Layers(Editor ed)
        {
            string? s = Text(ed, "Layer chứa chữ cao độ, cách nhau dấu phẩy (Enter = mọi layer)", string.Empty);
            if (s == null) return null;
            return new System.Collections.Generic.List<string>(
                System.Linq.Enumerable.Where(System.Linq.Enumerable.Select(s.Split(','), x => x.Trim()), x => x.Length > 0));
        }

        /// <summary>Hỏi nguồn điểm: tệp (hộp thoại mở tệp) hoặc COGO point trong bản vẽ (tên Point Group, Enter = tất cả).</summary>
        public static PointSourceInput? PointSource(Editor ed)
        {
            // Từ khóa phải khác nhau ở chữ đầu và tên hiển thị không có dấu cách: "COGO point" và "Chữ cao độ" cùng chữ C
            // làm AutoCAD trả nhầm "Chu" khi người dùng chọn COGO point (lỗi Yan báo 25/12).
            string? k = Keyword(ed, "Nguồn điểm (Tep = tệp TXT/CSV, Diem = COGO point trong bản vẽ, Chu = chữ cao độ)", "Tep",
                                ("Tep", "Tep"), ("Diem", "Diem"), ("Chu", "Chu"));
            if (k == null) return null;
            if (k == "Tep")
            {
                string? f = OpenFile("Chọn tệp điểm đo", PointFileFilter);
                return f == null ? null : new PointSourceInput { Source = YFaster.Core.KhaoSat.PointSource.Tep, FilePath = f };
            }
            if (k == "Chu")
            {
                var layers = Layers(ed);
                return layers == null ? null : new PointSourceInput { Source = YFaster.Core.KhaoSat.PointSource.ChuCaoDo, TextLayers = layers };
            }
            string? g = Text(ed, "Tên Point Group (Enter = mọi COGO point)", string.Empty);
            if (g == null) return null;
            return new PointSourceInput { Source = YFaster.Core.KhaoSat.PointSource.BanVe, PointGroupName = g.Length == 0 ? null : g };
        }
    }
}
