using System;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using YFaster.Core.Export;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace YFaster.AutoCAD.Infrastructure
{
    /// <summary>Chèn <see cref="TableData"/> vào bản vẽ thành bảng AutoCAD (ACAD_TABLE).</summary>
    public static class CadTableWriter
    {
        public const string DefaultLayer = "YT_BANG";

        /// <summary>
        /// Tạo bảng: hàng 0 = tiêu đề (gộp hết cột), hàng 1 = tiêu đề cột, sau đó các dòng dữ liệu.
        /// Cột số căn phải, chữ căn giữa; hàng tổng in đậm bằng màu chữ; vùng gộp theo <see cref="TableData.Merges"/>.
        /// </summary>
        public static ObjectId Insert(Transaction tr, Database db, TableData data, Point3d position, double textHeight,
                                      string layer = DefaultLayer, double rotation = 0)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (!(textHeight > 0)) throw new ArgumentOutOfRangeException(nameof(textHeight), "Chiều cao chữ phải > 0.");
            DrawingHelpers.EnsureLayer(tr, db, layer, 7);
            var style = DrawingHelpers.EnsureUnicodeTextStyle(tr, db);
            int nCols = data.ColumnCount, nRows = data.Rows.Count + 2;

            var tb = new Table
            {
                TableStyle = db.Tablestyle,
                Position = position,
                Layer = layer,
            };
            tb.SetSize(nRows, nCols);
            if (Math.Abs(rotation) > 1e-12) tb.Rotation = rotation;

            double rowH = textHeight * 2.2;
            for (int r = 0; r < nRows; r++) tb.Rows[r].Height = r == 0 ? textHeight * 3 : rowH;
            for (int c = 0; c < nCols; c++)
            {
                int len = Math.Max(data.Headers[c].Length, data.Rows.Count == 0 ? 0 : data.Rows.Max(row => (row[c] ?? string.Empty).Length));
                tb.Columns[c].Width = Math.Max(textHeight * 6, (len * textHeight * 0.85) + (textHeight * 2));
            }

            void Put(int r, int c, string text, double h, CellAlignment align)
            {
                var cell = tb.Cells[r, c];
                cell.TextString = text ?? string.Empty;
                cell.TextStyleId = style;
                cell.TextHeight = h;
                cell.Alignment = align;
            }

            TryMerge(tb, 0, 0, 0, nCols - 1);
            Put(0, 0, data.Title, textHeight * 1.4, CellAlignment.MiddleCenter);
            for (int c = 0; c < nCols; c++) Put(1, c, data.Headers[c], textHeight, CellAlignment.MiddleCenter);
            for (int i = 0; i < data.Rows.Count; i++)
            {
                for (int c = 0; c < nCols; c++)
                {
                    var align = data.NumericColumns.Contains(c) ? CellAlignment.MiddleRight : CellAlignment.MiddleCenter;
                    Put(i + 2, c, data.Rows[i][c], textHeight, align);
                    if (i == data.TotalRowIndex) tb.Cells[i + 2, c].ContentColor = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, 2);
                }
            }
            foreach (var m in data.Merges)
                TryMerge(tb, m.Row + 2, m.Col, m.Row + 2 + m.RowSpan - 1, m.Col + m.ColSpan - 1);

            tb.GenerateLayout();
            return DrawingHelpers.AddToModelSpace(tr, db, tb);
        }

        private static void TryMerge(Table tb, int r1, int c1, int r2, int c2)
        {
            if (r2 <= r1 && c2 <= c1) return;
            try
            {
                tb.MergeCells(CellRange.Create(tb, r1, c1, r2, c2));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Vùng đã gộp sẵn theo kiểu bảng (hàng tiêu đề) — bỏ qua
            }
        }

        /// <summary>
        /// Hỏi điểm chèn và chiều cao chữ trên dòng lệnh rồi chèn bảng (khóa tài liệu, một transaction).
        /// Trả false nếu người dùng hủy.
        /// </summary>
        public static bool PromptAndInsert(TableData data, double defaultTextHeight = 2.5, string layer = DefaultLayer)
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc?.Editor;
            if (doc == null || ed == null) return false;
            var pr = ed.GetPoint("\nĐiểm chèn bảng \"" + data.Title + "\" (góc trên trái): ");
            if (pr.Status != PromptStatus.OK) return false;
            var ho = new PromptDoubleOptions("\nChiều cao chữ trong bảng") { AllowNone = true, AllowNegative = false, AllowZero = false, DefaultValue = defaultTextHeight, UseDefaultValue = true };
            var hr = ed.GetDouble(ho);
            if (hr.Status != PromptStatus.OK && hr.Status != PromptStatus.None) return false;
            double h = hr.Status == PromptStatus.OK ? hr.Value : defaultTextHeight;
            var at = pr.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                Insert(tr, doc.Database, data, at, h, layer);
                tr.Commit();
            }
            ed.WriteMessage("\n[YFaster] Đã chèn bảng \"" + data.Title + "\" (" + data.Rows.Count + " dòng) vào layer " + layer + ".");
            return true;
        }
    }

    /// <summary>Hiện form bảng kết quả không modal kèm nút "Chèn bảng vào CAD" (chèn ngay, form vẫn mở).</summary>
    public static class ResultDialogs
    {
        /// <summary>Form bảng kết quả dựng từ <see cref="TableData"/>; nút Chèn bảng vào CAD chèn đúng bảng này.</summary>
        public static TableResultForm FromTable(TableData t, string subtitle, string footer)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            var rows = t.Rows.Select(r => (System.Collections.Generic.IReadOnlyList<string>)r).ToList();
            var form = new TableResultForm(t.Title, subtitle, t.Headers, rows, footer) { CadTableFactory = () => t };
            return form;
        }

        /// <summary>
        /// Hiện bảng kết quả KHÔNG modal (quy tắc 17/12): bấm "Chèn bảng vào CAD" hỏi điểm chèn trên bản vẽ (ngữ cảnh lệnh),
        /// form vẫn mở để chèn tiếp hoặc xuất Excel. <paramref name="afterInsert"/> chạy sau mỗi lần chèn thành công (vẫn trong ngữ cảnh lệnh).
        /// </summary>
        public static void Show(TableResultForm form, double defaultTextHeight = 2.5, string layer = CadTableWriter.DefaultLayer, Action? afterInsert = null)
        {
            if (form == null) throw new ArgumentNullException(nameof(form));
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            form.AllowCadInsert = doc != null;
            if (doc != null)
            {
                form.CadInsertRequested += t => UiHost.RunInCommandContext(doc, form, () =>
                {
                    if (CadTableWriter.PromptAndInsert(t, defaultTextHeight, layer)) afterInsert?.Invoke();
                });
            }
            UiHost.Show(form);
        }

        /// <summary>
        /// Nhấp đúp (hoặc Enter) một dòng của <paramref name="grid"/> thì phóng màn hình tới khung WCS do <paramref name="window"/> trả về
        /// (minX, minY, maxX, maxY; null = dòng không có vị trí). Gọi trước <see cref="Show"/>, khi bản vẽ của bảng đang mở.
        /// </summary>
        public static void ZoomOnRow(YFaster.UI.Controls.ResultGrid grid, Form owner, Func<int, double[]?> window, double minSize = 30)
        {
            if (grid == null || window == null) return;
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            grid.RowActivated += i =>
            {
                double[]? w;
                try { w = window(i); }
                catch (System.Exception ex) { Log.Error("Không lấy được vị trí dòng " + (i + 1), ex); return; }
                if (w == null || w.Length < 4) return;
                UiHost.ZoomWindow(doc, owner, w[0], w[1], w[2], w[3], minSize);
            };
        }

        /// <summary>Như <see cref="ZoomOnRow(YFaster.UI.Controls.ResultGrid, Form, Func{int, double[]}, double)"/> cho một điểm (x, y).</summary>
        public static void ZoomOnRowPoint(YFaster.UI.Controls.ResultGrid grid, Form owner, Func<int, Point2d?> point, double size = 30)
            => ZoomOnRow(grid, owner, i => point(i) is Point2d p ? new[] { p.X, p.Y, p.X, p.Y } : null, size);
    }
}
