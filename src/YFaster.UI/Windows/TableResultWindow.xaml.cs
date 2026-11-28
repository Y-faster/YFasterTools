using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using YFaster.Core;

namespace YFaster.UI.Windows
{
    /// <summary>Cửa sổ bảng kết quả dùng chung cho mọi lệnh thống kê (chiều dài, khối lượng, danh sách tuyến...).</summary>
    public partial class TableResultWindow : YFWindowBase
    {
        private readonly IReadOnlyList<string> _headers;
        private readonly IReadOnlyList<IReadOnlyList<string>> _rows;

        public TableResultWindow(string title, string subtitle, IReadOnlyList<string> headers,
                                 IReadOnlyList<IReadOnlyList<string>> rows, string footer)
        {
            InitializeComponent();
            Title = title;
            HeaderText.Text = title;
            SubtitleText.Text = subtitle;
            FooterText.Text = footer;
            _headers = headers;
            _rows = rows;

            var table = new DataTable();
            foreach (var h in headers) table.Columns.Add(UniqueColumn(table, h), typeof(string));
            foreach (var r in rows) table.Rows.Add(r.Cast<object>().ToArray());
            Grid.ItemsSource = table.DefaultView;
        }

        private static string UniqueColumn(DataTable t, string name)
        {
            string n = string.IsNullOrWhiteSpace(name) ? "Cột" : name;
            string c = n; int i = 2;
            while (t.Columns.Contains(c)) c = n + " " + i++;
            return c;
        }

        private void OnCopy(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(TabularText.ToTsv(_headers, _rows));
                FooterText.Text = "Đã sao chép " + _rows.Count + " dòng. Dán (Ctrl+V) vào Excel.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Không sao chép được: " + ex.Message, Title);
            }
        }

        private void OnExportCsv(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = Title + ".csv" };
            if (dlg.ShowDialog(this) != true) return;
            // UTF-8 có BOM để Excel đọc đúng tiếng Việt
            File.WriteAllText(dlg.FileName, TabularText.ToCsv(_headers, _rows), new UTF8Encoding(true));
            FooterText.Text = "Đã lưu: " + dlg.FileName;
        }

        private void OnClose(object sender, RoutedEventArgs e) => Close();
    }
}
