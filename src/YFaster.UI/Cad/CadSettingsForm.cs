using System;
using System.Windows.Forms;
using YFaster.Core.Cad;

namespace YFaster.UI.Cad
{
    /// <summary>YT_CAIDAT: sửa <see cref="CadSettings"/> bằng PropertyGrid (nhóm, tên, mô tả tiếng Việt lấy từ attribute).</summary>
    public partial class CadSettingsForm : YFaster.UI.Forms.YTFormBase
    {
        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public CadSettingsForm()
        {
            InitializeComponent();
        }

        /// <param name="settings">Cài đặt hiện tại (form sửa trên bản sao).</param>
        /// <param name="path">Đường dẫn tệp cài đặt (hiển thị).</param>
        public CadSettingsForm(CadSettings settings, string path) : this()
        {
            Settings = (settings ?? new CadSettings()).Clone();
            lblPath.Text = "Tệp: " + path;
            propertyGrid.SelectedObject = Settings;
        }

        /// <summary>Cài đặt đã sửa (hợp lệ khi DialogResult.OK).</summary>
        public CadSettings Settings { get; private set; } = new CadSettings();

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // Kiểu Glass/Graphite: GlassTheme đã tô PropertyGrid theo token (nền form là trong suốt, không dùng làm màu được).
            if (ThemeHelper.Style == UiStyle.Glass) return;
            // Kiểu AutoCAD cũ: PropertyGrid không theo ThemeHelper, tô màu riêng
            var back = layoutRoot.BackColor;
            var fore = layoutRoot.ForeColor;
            propertyGrid.BackColor = back;
            propertyGrid.ViewBackColor = ThemeHelper.IsDark ? System.Drawing.Color.FromArgb(0x2B, 0x31, 0x3B) : System.Drawing.Color.White;
            propertyGrid.ViewForeColor = fore;
            propertyGrid.HelpBackColor = back;
            propertyGrid.HelpForeColor = fore;
            propertyGrid.LineColor = ThemeHelper.IsDark ? System.Drawing.Color.FromArgb(0x33, 0x3A, 0x46) : System.Drawing.Color.FromArgb(0xE6, 0xE8, 0xEB);
            propertyGrid.CategoryForeColor = fore;
        }

        private void btnDefault_Click(object? sender, EventArgs e)
        {
            Settings = new CadSettings();
            propertyGrid.SelectedObject = Settings;
        }

        private void btnSave_Click(object? sender, EventArgs e)
        {
            Settings.Normalize();
            DialogResult = DialogResult.OK;
            Close();
        }

        private void btnCancel_Click(object? sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}
