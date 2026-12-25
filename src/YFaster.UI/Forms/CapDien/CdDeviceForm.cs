using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.CapDien;
using YFaster.UI.Forms.ThoatNuoc;

namespace YFaster.UI.Forms.CapDien
{
    /// <summary>Bảng khai báo thiết bị dùng chung cho ba lệnh Cấp điện: block nào là cột, đèn, tủ, kèm đèn, công suất, móng, tiếp địa.</summary>
    public sealed class CdDeviceForm : CdFormBase
    {
        private const int CName = 0, CCount = 1, CKind = 2, CType = 3, CLamps = 4, CLampType = 5, CPower = 6, CBase = 7, CGround = 8;

        private readonly DataGridView _grid;
        private readonly CheckBox _inDrawing;

        /// <summary>Bấm Lưu với toàn bộ khai báo (cả block không có trong bản vẽ). Trả true nếu ghi được.</summary>
        public event Func<List<CdDevice>, bool>? SaveRequested;

        public CdDeviceForm(IReadOnlyDictionary<string, int> blocks, IReadOnlyList<CdDevice> saved) : base("Khai báo thiết bị điện", 900, 480)
        {
            _grid = NewGrid(false);
            _grid.Columns.Add(TextColumn("Tên block", 26, true));
            _grid.Columns.Add(TextColumn("Số block", 11, true));
            var kind = new DataGridViewComboBoxColumn { HeaderText = "Nhóm", FillWeight = 17, FlatStyle = FlatStyle.Flat, SortMode = DataGridViewColumnSortMode.NotSortable };
            foreach (var k in DeviceCatalog.Kinds) kind.Items.Add(DeviceCatalog.KindText(k));
            _grid.Columns.Add(kind);
            _grid.Columns.Add(TextColumn("Loại", 24));
            _grid.Columns.Add(TextColumn("Số đèn", 9));
            _grid.Columns.Add(TextColumn("Loại đèn", 15));
            _grid.Columns.Add(TextColumn("W / đèn", 10));
            _grid.Columns.Add(TextColumn("Móng", 15));
            _grid.Columns.Add(TextColumn("Tiếp địa", 15));

            _inDrawing = TnFormKit.Check("Chỉ hiện block có trong bản vẽ", blocks.Count > 0);
            _inDrawing.CheckedChanged += (s, e) => ApplyFilter();
            var note = TnFormKit.Label("Cột có đèn vẽ bằng block riêng thì để Số đèn = 0, tránh tính trùng. Mỗi cột, tủ tính một móng và một bộ tiếp địa.", true);

            Fill(blocks, saved);
            Build(new Control[]
            {
                TnFormKit.Group("Block", _grid, 300),
                Row(_inDrawing, note),
            }, Button("Lưu", () => SaveNow(), true), Button("Nhập Excel...", Import), Button("Xuất Excel...", Export));
        }

        private void Fill(IReadOnlyDictionary<string, int> blocks, IEnumerable<CdDevice> saved)
        {
            _grid.Rows.Clear();
            var map = new Dictionary<string, CdDevice>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in saved) map[d.BlockName] = d;
            foreach (string b in blocks.Keys) if (!map.ContainsKey(b)) map[b] = new CdDevice { BlockName = b };
            foreach (var d in map.Values.OrderBy(d => d.Kind == CdKind.BoQua ? 9 : (int)d.Kind).ThenBy(d => d.BlockName, StringComparer.CurrentCultureIgnoreCase))
            {
                blocks.TryGetValue(d.BlockName, out int n);
                Set(_grid.Rows[_grid.Rows.Add()], d, n);
            }
            ApplyFilter();
        }

        private static void Set(DataGridViewRow r, CdDevice d, int count)
        {
            r.Cells[CName].Value = d.BlockName;
            r.Cells[CCount].Value = count;
            r.Cells[CKind].Value = DeviceCatalog.KindText(d.Kind);
            r.Cells[CType].Value = d.TypeName;
            r.Cells[CLamps].Value = d.LampCount > 0 ? d.LampCount.ToString(CultureInfo.CurrentCulture) : string.Empty;
            r.Cells[CLampType].Value = d.LampType;
            r.Cells[CPower].Value = d.LampPowerW > 0 ? d.LampPowerW.ToString("0.######", CultureInfo.CurrentCulture) : string.Empty;
            r.Cells[CBase].Value = d.Foundation;
            r.Cells[CGround].Value = d.Grounding;
        }

        private void ApplyFilter()
        {
            _grid.CurrentCell = null; // không ẩn được dòng đang chọn
            foreach (DataGridViewRow r in _grid.Rows) r.Visible = !_inDrawing.Checked || Convert.ToInt32(r.Cells[CCount].Value, CultureInfo.CurrentCulture) > 0;
        }

        /// <summary>Đọc bảng; ô số sai thì tô chọn ô đó, báo ở dòng trạng thái và trả null.</summary>
        private List<CdDevice>? Read()
        {
            _grid.EndEdit();
            var list = new List<CdDevice>();
            foreach (DataGridViewRow r in _grid.Rows)
            {
                DeviceCatalog.TryKind(Cell(r, CKind), out var kind);
                string name = Cell(r, CName);
                if (kind == CdKind.ChuaKhaiBao)
                {
                    if (Enumerable.Range(CType, CGround - CType + 1).Any(c => Cell(r, c).Length > 0)) return Bad(r, CKind, name + ": đã nhập số liệu nhưng chưa chọn Nhóm.");
                    continue;
                }
                if (!int.TryParse(Cell(r, CLamps).Length == 0 ? "0" : Cell(r, CLamps), NumberStyles.None, CultureInfo.InvariantCulture, out int lamps) || lamps > 1000)
                    return Bad(r, CLamps, name + ": số đèn phải là số nguyên từ 0 đến 1000.");
                if (!DeviceCatalog.TryNumber(Cell(r, CPower), out double power) || power < 0) return Bad(r, CPower, name + ": công suất đèn phải là số không âm.");
                list.Add(new CdDevice
                {
                    BlockName = name, Kind = kind, TypeName = Cell(r, CType), LampCount = lamps, LampType = Cell(r, CLampType), LampPowerW = power,
                    Foundation = Cell(r, CBase), Grounding = Cell(r, CGround),
                });
            }
            return list;
        }

        private List<CdDevice>? Bad(DataGridViewRow r, int col, string message)
        {
            r.Visible = true;
            _grid.CurrentCell = r.Cells[col];
            SetStatus(message);
            return null;
        }

        private void SaveNow()
        {
            var list = Read();
            if (list == null) return;
            SetStatus(SaveRequested?.Invoke(list) == true
                ? "Đã lưu " + list.Count + " khai báo trên máy này. Các lệnh Cấp điện dùng ngay từ lần chạy sau."
                : "Không lưu được khai báo, xem thông báo trên dòng lệnh.");
        }

        private void Export()
        {
            var list = Read();
            if (list == null) return;
            if (list.Count == 0) { SetStatus("Chưa có block nào được khai báo để xuất."); return; }
            CdExcelDialog.Save(this, "KhaiBaoThietBiDien.xlsx", () => DeviceCatalog.ToWorkbook(list), list.Count + " block");
        }

        private void Import()
        {
            var current = Read();
            if (current == null) return;
            var rows = CdExcelDialog.Open(this);
            if (rows == null) return;
            var errors = new List<string>();
            List<CdDevice> list;
            try
            {
                list = DeviceCatalog.Parse(rows, errors);
            }
            catch (ArgumentException ex)
            {
                SetStatus(ex.Message);
                return;
            }
            var counts = _grid.Rows.Cast<DataGridViewRow>().Where(r => Convert.ToInt32(r.Cells[CCount].Value, CultureInfo.CurrentCulture) > 0)
                .ToDictionary(r => Cell(r, CName), r => Convert.ToInt32(r.Cells[CCount].Value, CultureInfo.CurrentCulture), StringComparer.OrdinalIgnoreCase);
            Fill(counts, current.Concat(list));
            SetStatus("Đã nhập " + list.Count + " dòng, chưa lưu. Kiểm tra rồi bấm Lưu.");
            if (errors.Count > 0)
                MessageBox.Show(this, string.Join("\n", errors.Take(15)) + (errors.Count > 15 ? "\n... và " + (errors.Count - 15) + " dòng khác." : string.Empty),
                                "Nhập khai báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
