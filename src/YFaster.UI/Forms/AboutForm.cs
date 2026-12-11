using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using YFaster.UI.Icons;

namespace YFaster.UI.Forms
{
    /// <summary>Hộp thoại giới thiệu: tên sản phẩm, phiên bản, môi trường, giấy phép MIT, link GitHub.</summary>
    public partial class AboutForm : YTFormBase
    {
        /// <summary>Trang mã nguồn của dự án.</summary>
        public const string GitHubUrl = "https://github.com/Y-faster/YFasterTools";

        private Bitmap? _logo;

        /// <summary>Chỉ dùng cho Visual Studio Designer.</summary>
        public AboutForm()
        {
            InitializeComponent();
            linkGitHub.Text = GitHubUrl;
        }

        /// <param name="version">Phiên bản plugin, ví dụ "0.1.0".</param>
        /// <param name="hostInfo">Mô tả môi trường đang chạy, ví dụ "AutoCAD R25.0 · Civil 3D: có".</param>
        public AboutForm(string version, string hostInfo)
            : this()
        {
            lblVersion.Text = "Phiên bản " + (version ?? string.Empty);
            lblHost.Text = "Môi trường: " + (hostInfo ?? string.Empty);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (DesignMode) return;

            // Sinh logo theo DPI thật của màn hình để không bị mờ khi co giãn.
            int px = Math.Max(16, picLogo.Height);
            _logo = IconFactory.Create("YT", "#1E88E5", px);
            picLogo.Image = _logo;
            picLogo.BackColor = Color.Transparent;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            picLogo.Image = null;
            _logo?.Dispose();
            _logo = null;
        }

        private void linkGitHub_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
        {
            try
            {
                // UseShellExecute = true bắt buộc trên .NET 8+ để mở trình duyệt mặc định.
                Process.Start(new ProcessStartInfo(GitHubUrl) { UseShellExecute = true });
                linkGitHub.LinkVisited = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Không mở được trình duyệt: " + ex.Message, Text,
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void btnClose_Click(object? sender, EventArgs e)
        {
            Close();
        }
    }
}
