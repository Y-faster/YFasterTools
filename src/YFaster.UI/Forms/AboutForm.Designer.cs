#nullable disable

namespace YFaster.UI.Forms
{
    partial class AboutForm
    {
        /// <summary>Biến bắt buộc của Designer.</summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>Giải phóng tài nguyên.</summary>
        /// <param name="disposing">true nếu cần giải phóng tài nguyên managed.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Phương thức bắt buộc cho Designer — không sửa tay nội dung bằng trình soạn mã.
        /// </summary>
        private void InitializeComponent()
        {
            this.layoutRoot = new System.Windows.Forms.TableLayoutPanel();
            this.picLogo = new System.Windows.Forms.PictureBox();
            this.lblProduct = new System.Windows.Forms.Label();
            this.lblVersion = new System.Windows.Forms.Label();
            this.lblDescription = new System.Windows.Forms.Label();
            this.lblHost = new System.Windows.Forms.Label();
            this.lblLicense = new System.Windows.Forms.Label();
            this.linkGitHub = new System.Windows.Forms.LinkLabel();
            this.btnClose = new System.Windows.Forms.Button();
            this.layoutRoot.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.picLogo)).BeginInit();
            this.SuspendLayout();
            //
            // layoutRoot
            //
            this.layoutRoot.ColumnCount = 2;
            this.layoutRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.Controls.Add(this.picLogo, 0, 0);
            this.layoutRoot.Controls.Add(this.lblProduct, 1, 0);
            this.layoutRoot.Controls.Add(this.lblVersion, 1, 1);
            this.layoutRoot.Controls.Add(this.lblDescription, 0, 2);
            this.layoutRoot.Controls.Add(this.lblHost, 0, 3);
            this.layoutRoot.Controls.Add(this.lblLicense, 0, 4);
            this.layoutRoot.Controls.Add(this.linkGitHub, 0, 5);
            this.layoutRoot.Controls.Add(this.btnClose, 1, 7);
            this.layoutRoot.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutRoot.Location = new System.Drawing.Point(0, 0);
            this.layoutRoot.Name = "layoutRoot";
            this.layoutRoot.Padding = new System.Windows.Forms.Padding(16);
            this.layoutRoot.RowCount = 8;
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.Size = new System.Drawing.Size(460, 300);
            this.layoutRoot.TabIndex = 0;
            //
            // picLogo
            //
            this.picLogo.Location = new System.Drawing.Point(19, 19);
            this.picLogo.Margin = new System.Windows.Forms.Padding(3, 3, 12, 3);
            this.picLogo.Name = "picLogo";
            this.layoutRoot.SetRowSpan(this.picLogo, 2);
            this.picLogo.Size = new System.Drawing.Size(48, 48);
            this.picLogo.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
            this.picLogo.TabIndex = 0;
            this.picLogo.TabStop = false;
            //
            // lblProduct
            //
            this.lblProduct.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
            this.lblProduct.AutoSize = true;
            this.lblProduct.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblProduct.Location = new System.Drawing.Point(82, 18);
            this.lblProduct.Name = "lblProduct";
            this.lblProduct.Size = new System.Drawing.Size(134, 25);
            this.lblProduct.TabIndex = 1;
            this.lblProduct.Text = "YFaster Tools";
            //
            // lblVersion
            //
            this.lblVersion.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.lblVersion.AutoSize = true;
            this.lblVersion.Location = new System.Drawing.Point(82, 43);
            this.lblVersion.Name = "lblVersion";
            this.lblVersion.Size = new System.Drawing.Size(66, 15);
            this.lblVersion.TabIndex = 2;
            this.lblVersion.Tag = "muted";
            this.lblVersion.Text = "Phiên bản";
            //
            // lblDescription
            //
            this.lblDescription.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblDescription.AutoSize = true;
            this.layoutRoot.SetColumnSpan(this.lblDescription, 2);
            this.lblDescription.Location = new System.Drawing.Point(19, 82);
            this.lblDescription.Margin = new System.Windows.Forms.Padding(3, 12, 3, 0);
            this.lblDescription.Name = "lblDescription";
            this.lblDescription.Size = new System.Drawing.Size(422, 30);
            this.lblDescription.TabIndex = 3;
            this.lblDescription.Text = "Bộ công cụ mã nguồn mở cho AutoCAD và Civil 3D, dành cho kỹ sư hạ tầng kỹ thuật, giao thông, cấp thoát nước, điện, PCCC và kiến trúc.";
            //
            // lblHost
            //
            this.lblHost.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblHost.AutoSize = true;
            this.layoutRoot.SetColumnSpan(this.lblHost, 2);
            this.lblHost.Location = new System.Drawing.Point(19, 122);
            this.lblHost.Margin = new System.Windows.Forms.Padding(3, 10, 3, 0);
            this.lblHost.Name = "lblHost";
            this.lblHost.Size = new System.Drawing.Size(422, 15);
            this.lblHost.TabIndex = 4;
            this.lblHost.Text = "Môi trường";
            //
            // lblLicense
            //
            this.lblLicense.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblLicense.AutoSize = true;
            this.layoutRoot.SetColumnSpan(this.lblLicense, 2);
            this.lblLicense.Location = new System.Drawing.Point(19, 147);
            this.lblLicense.Margin = new System.Windows.Forms.Padding(3, 10, 3, 0);
            this.lblLicense.Name = "lblLicense";
            this.lblLicense.Size = new System.Drawing.Size(422, 15);
            this.lblLicense.TabIndex = 5;
            this.lblLicense.Tag = "muted";
            this.lblLicense.Text = "Giấy phép MIT — tự do sử dụng, sửa đổi và phân phối.";
            //
            // linkGitHub
            //
            this.linkGitHub.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.linkGitHub.AutoSize = true;
            this.layoutRoot.SetColumnSpan(this.linkGitHub, 2);
            this.linkGitHub.Location = new System.Drawing.Point(19, 168);
            this.linkGitHub.Margin = new System.Windows.Forms.Padding(3, 6, 3, 0);
            this.linkGitHub.Name = "linkGitHub";
            this.linkGitHub.Size = new System.Drawing.Size(422, 15);
            this.linkGitHub.TabIndex = 6;
            this.linkGitHub.TabStop = true;
            this.linkGitHub.Text = "https://github.com/Y-faster/YFasterTools";
            this.linkGitHub.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.linkGitHub_LinkClicked);
            //
            // btnClose
            //
            this.btnClose.Anchor = System.Windows.Forms.AnchorStyles.Right;
            this.btnClose.AutoSize = true;
            this.btnClose.Location = new System.Drawing.Point(351, 251);
            this.btnClose.MinimumSize = new System.Drawing.Size(90, 30);
            this.btnClose.Name = "btnClose";
            this.btnClose.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnClose.Size = new System.Drawing.Size(90, 30);
            this.btnClose.TabIndex = 7;
            this.btnClose.Tag = "primary";
            this.btnClose.Text = "Đóng";
            this.btnClose.UseVisualStyleBackColor = true;
            this.btnClose.Click += new System.EventHandler(this.btnClose_Click);
            //
            // AboutForm
            //
            this.AcceptButton = this.btnClose;
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.CancelButton = this.btnClose;
            this.ClientSize = new System.Drawing.Size(460, 300);
            this.Controls.Add(this.layoutRoot);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "AboutForm";
            this.Text = "Giới thiệu YFaster Tools";
            this.layoutRoot.ResumeLayout(false);
            this.layoutRoot.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.picLogo)).EndInit();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel layoutRoot;
        private System.Windows.Forms.PictureBox picLogo;
        private System.Windows.Forms.Label lblProduct;
        private System.Windows.Forms.Label lblVersion;
        private System.Windows.Forms.Label lblDescription;
        private System.Windows.Forms.Label lblHost;
        private System.Windows.Forms.Label lblLicense;
        private System.Windows.Forms.LinkLabel linkGitHub;
        private System.Windows.Forms.Button btnClose;
    }
}
