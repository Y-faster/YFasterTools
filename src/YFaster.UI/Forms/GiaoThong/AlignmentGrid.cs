using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace YFaster.UI.Forms
{
    /// <summary>
    /// Bảng chọn nhiều tuyến dùng chung cho hộp thoại Giao thông: ô chọn, tên tuyến, trắc dọc thiết kế, nhóm Sample Line, tình trạng cọc.
    /// Không tham chiếu AutoCAD: dữ liệu lấy từ <see cref="StakeoutFormChoices"/>.
    /// </summary>
    public sealed class AlignmentGrid : DataGridView
    {
        /// <summary>Mục "không lấy trắc dọc".</summary>
        public const string NoProfile = "(không lấy)";

        private const int ColCheck = 0, ColName = 1, ColProfile = 2, ColGroup = 3, ColStatus = 4;
        private StakeoutFormChoices _choices = new StakeoutFormChoices();
        private bool _onlyNotStaked;

        public AlignmentGrid()
        {
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToResizeRows = false;
            RowHeadersVisible = false;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            MultiSelect = true;
            EditMode = DataGridViewEditMode.EditOnEnter;
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", FillWeight = 12, MinimumWidth = 26 });
            Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tuyến", ReadOnly = true, FillWeight = 60 });
            Columns.Add(new DataGridViewComboBoxColumn { HeaderText = "Trắc dọc TK", FillWeight = 52, FlatStyle = FlatStyle.Flat });
            Columns.Add(new DataGridViewComboBoxColumn { HeaderText = "Nhóm Sample Line", FillWeight = 62, FlatStyle = FlatStyle.Flat });
            Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tình trạng", ReadOnly = true, FillWeight = 52 });
            // Ô chọn đổi ngay khi bấm (không chờ rời ô)
            CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (IsCurrentCellDirty && CurrentCell?.ColumnIndex == ColCheck) CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            CellValueChanged += (s, e) =>
            {
                if (e.ColumnIndex == ColCheck) CheckedChanged?.Invoke(this, EventArgs.Empty);
            };
            DataError += (s, e) => e.ThrowException = false; // giá trị combo cũ không còn trong danh sách
            // Nhấp đúp tên tuyến/tình trạng: phóng tới tuyến trên bản vẽ (ô chọn và combo giữ thao tác cũ)
            CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0 || (e.ColumnIndex != ColName && e.ColumnIndex != ColStatus)) return;
                string? n = Rows[e.RowIndex].Cells[ColName].Value as string;
                if (!string.IsNullOrWhiteSpace(n)) AlignmentActivated?.Invoke(n!);
            };
        }

        /// <summary>Nhấp đúp tên tuyến: tên tuyến cần phóng tới.</summary>
        public event Action<string>? AlignmentActivated;

        /// <summary>Số tuyến được chọn thay đổi.</summary>
        public event EventHandler? CheckedChanged;

        /// <summary>Hiện nhóm Sample Line mặc định "&lt;tuyến&gt; - Cọc" (rải cọc) hay chỉ nhóm có sẵn (xuất bảng).</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool OfferNewGroup { get; set; } = true;

        /// <summary>Nạp lại danh sách tuyến, giữ lựa chọn cũ (theo tên tuyến) nếu có.</summary>
        public void Load(StakeoutFormChoices choices, IEnumerable<AlignmentRowState>? keep = null)
        {
            _choices = choices ?? throw new ArgumentNullException(nameof(choices));
            var old = (keep ?? States()).ToDictionary(k => k.AlignmentName, StringComparer.OrdinalIgnoreCase);
            Rows.Clear();
            foreach (var a in _choices.Alignments)
            {
                int i = Rows.Add();
                var row = Rows[i];
                row.Cells[ColName].Value = a;
                row.Cells[ColStatus].Value = _choices.StatusOf(a);

                var pc = (DataGridViewComboBoxCell)row.Cells[ColProfile];
                pc.Items.Add(NoProfile);
                foreach (var p in _choices.ProfilesOf(a)) pc.Items.Add(p);
                var gc = (DataGridViewComboBoxCell)row.Cells[ColGroup];
                var groups = _choices.GroupsOf(a).ToList();
                string def = _choices.DefaultGroupOf(a, OfferNewGroup);
                if (def.Length > 0 && !groups.Contains(def, StringComparer.OrdinalIgnoreCase)) groups.Insert(0, def);
                foreach (var g in groups) gc.Items.Add(g);

                old.TryGetValue(a, out var st);
                row.Cells[ColCheck].Value = st?.Checked ?? false;
                pc.Value = (st?.ProfileName == string.Empty ? NoProfile : null) ?? Pick(pc, st?.ProfileName) ?? Pick(pc, _choices.DefaultProfileOf(a)) ?? Pick(pc, GuessDesignProfile(_choices.ProfilesOf(a))) ?? pc.Items[0];
                gc.Value = Pick(gc, st?.SampleLineGroupName) ?? Pick(gc, def) ?? (gc.Items.Count > 0 ? gc.Items[0] : null);
                if (gc.Items.Count == 0) gc.ReadOnly = true;
            }
            ApplyFilter();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Chỉ hiện tuyến chưa có cọc (tình trạng "Chưa rải"); tuyến đang chọn luôn hiện.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool OnlyNotStaked
        {
            get => _onlyNotStaked;
            set
            {
                _onlyNotStaked = value;
                ApplyFilter();
            }
        }

        private void ApplyFilter()
        {
            CurrentCell = null;
            foreach (DataGridViewRow r in Rows)
            {
                bool notStaked = string.Equals(r.Cells[ColStatus].Value as string, StakeoutFormChoices.NotStaked, StringComparison.Ordinal);
                r.Visible = !_onlyNotStaked || notStaked || IsChecked(r);
            }
        }

        /// <summary>Đánh dấu chọn các tuyến theo tên (chọn trên màn hình), cuộn tới tuyến đầu tiên.</summary>
        public int CheckByName(IEnumerable<string> names)
        {
            var set = new HashSet<string>(names ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            int n = 0;
            DataGridViewRow? first = null;
            foreach (DataGridViewRow r in Rows)
            {
                if (!set.Contains(r.Cells[ColName].Value as string ?? string.Empty)) continue;
                r.Cells[ColCheck].Value = true;
                r.Visible = true;
                first ??= r;
                n++;
            }
            if (first != null)
            {
                ClearSelection();
                first.Selected = true;
                FirstDisplayedScrollingRowIndex = first.Index;
            }
            CheckedChanged?.Invoke(this, EventArgs.Empty);
            return n;
        }

        /// <summary>Chọn/bỏ chọn mọi tuyến đang hiện.</summary>
        public void CheckAll(bool value)
        {
            EndEdit();
            foreach (DataGridViewRow r in Rows)
                if (r.Visible) r.Cells[ColCheck].Value = value;
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }

        public int CheckedCount => Rows.Cast<DataGridViewRow>().Count(IsChecked);

        /// <summary>Trạng thái từng dòng (để nạp lại sau khi rải cọc).</summary>
        public List<AlignmentRowState> States()
        {
            EndEdit();
            return Rows.Cast<DataGridViewRow>().Select(r => new AlignmentRowState
            {
                AlignmentName = r.Cells[ColName].Value as string ?? string.Empty,
                Checked = IsChecked(r),
                ProfileName = r.Cells[ColProfile].Value is string p ? (p == NoProfile ? string.Empty : p) : null,
                SampleLineGroupName = r.Cells[ColGroup].Value as string,
            }).Where(s => s.AlignmentName.Length > 0).ToList();
        }

        public List<AlignmentRowState> CheckedStates() => States().Where(s => s.Checked).ToList();

        /// <summary>
        /// Đoán trắc dọc thiết kế khi tuyến chưa rải lần nào: tên có TK/FG/DESIGN/THIET KE, không có thì trắc dọc tạo sau cùng
        /// (trắc dọc tự nhiên thường tạo trước). Tuyến không có trắc dọc: null.
        /// </summary>
        public static string? GuessDesignProfile(IReadOnlyList<string> profiles)
        {
            if (profiles == null || profiles.Count == 0) return null;
            string[] keys = { "TK", "FG", "DESIGN", "THIET KE", "THIẾT KẾ", "LAYOUT" };
            foreach (var p in profiles)
            {
                string u = p.ToUpperInvariant();
                if (keys.Any(k => System.Text.RegularExpressions.Regex.IsMatch(u, @"(^|[^A-Z])" + System.Text.RegularExpressions.Regex.Escape(k) + @"($|[^A-Z])"))) return p;
            }
            return profiles[profiles.Count - 1];
        }

        private static bool IsChecked(DataGridViewRow r) => r.Cells[ColCheck].Value is bool b && b;

        private static object? Pick(DataGridViewComboBoxCell c, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            foreach (var it in c.Items)
                if (string.Equals(it as string, value, StringComparison.OrdinalIgnoreCase)) return it;
            return null;
        }

        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            base.OnCellPainting(e);
            // Tuyến chưa rải: chữ tình trạng nổi bật để dễ thấy tuyến còn thiếu cọc
            if (e.RowIndex >= 0 && e.ColumnIndex == ColStatus
                && string.Equals(e.Value as string, StakeoutFormChoices.NotStaked, StringComparison.Ordinal) && e.CellStyle != null)
                e.CellStyle.ForeColor = ThemeHelper.Warn;
        }
    }

    /// <summary>Lựa chọn của một dòng trong <see cref="AlignmentGrid"/>.</summary>
    public sealed class AlignmentRowState
    {
        public string AlignmentName { get; set; } = string.Empty;
        public bool Checked { get; set; }
        /// <summary>Trắc dọc; chuỗi rỗng = người dùng chọn "(không lấy)"; null = chưa chọn (lấy mặc định).</summary>
        public string? ProfileName { get; set; }
        public string? SampleLineGroupName { get; set; }
    }
}
