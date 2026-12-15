#nullable disable

namespace YFaster.UI.Forms
{
    partial class TableResultForm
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
            this.lblTitle = new System.Windows.Forms.Label();
            this.lblSubtitle = new System.Windows.Forms.Label();
            this.resultGrid = new YFaster.UI.Controls.ResultGrid();
            this.lblFooter = new System.Windows.Forms.Label();
            this.layoutButtons = new System.Windows.Forms.TableLayoutPanel();
            this.btnCopy = new System.Windows.Forms.Button();
            this.btnExport = new System.Windows.Forms.Button();
            this.btnCad = new System.Windows.Forms.Button();
            this.lblStatus = new System.Windows.Forms.Label();
            this.btnClose = new System.Windows.Forms.Button();
            this.layoutRoot.SuspendLayout();
            this.layoutButtons.SuspendLayout();
            this.SuspendLayout();
            //
            // layoutRoot
            //
            this.layoutRoot.ColumnCount = 1;
            this.layoutRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.Controls.Add(this.lblTitle, 0, 0);
            this.layoutRoot.Controls.Add(this.lblSubtitle, 0, 1);
            this.layoutRoot.Controls.Add(this.resultGrid, 0, 2);
            this.layoutRoot.Controls.Add(this.lblFooter, 0, 3);
            this.layoutRoot.Controls.Add(this.layoutButtons, 0, 4);
            this.layoutRoot.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutRoot.Location = new System.Drawing.Point(0, 0);
            this.layoutRoot.Name = "layoutRoot";
            this.layoutRoot.Padding = new System.Windows.Forms.Padding(12);
            this.layoutRoot.RowCount = 5;
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.Size = new System.Drawing.Size(744, 441);
            this.layoutRoot.TabIndex = 0;
            //
            // lblTitle
            //
            this.lblTitle.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblTitle.AutoSize = true;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblTitle.Location = new System.Drawing.Point(15, 12);
            this.lblTitle.Margin = new System.Windows.Forms.Padding(3, 0, 3, 2);
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.Size = new System.Drawing.Size(714, 21);
            this.lblTitle.TabIndex = 0;
            this.lblTitle.Text = "Tiêu đề";
            //
            // lblSubtitle
            //
            this.lblSubtitle.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblSubtitle.AutoSize = true;
            this.lblSubtitle.Location = new System.Drawing.Point(15, 35);
            this.lblSubtitle.Margin = new System.Windows.Forms.Padding(3, 0, 3, 8);
            this.lblSubtitle.Name = "lblSubtitle";
            this.lblSubtitle.Size = new System.Drawing.Size(714, 15);
            this.lblSubtitle.TabIndex = 1;
            this.lblSubtitle.Tag = "muted";
            this.lblSubtitle.Text = "Phụ đề";
            //
            // resultGrid
            //
            this.resultGrid.Dock = System.Windows.Forms.DockStyle.Fill;
            this.resultGrid.Location = new System.Drawing.Point(15, 61);
            this.resultGrid.Name = "resultGrid";
            this.resultGrid.Size = new System.Drawing.Size(714, 287);
            this.resultGrid.TabIndex = 2;
            //
            // lblFooter
            //
            this.lblFooter.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblFooter.AutoSize = true;
            this.lblFooter.Location = new System.Drawing.Point(15, 357);
            this.lblFooter.Margin = new System.Windows.Forms.Padding(3, 6, 3, 0);
            this.lblFooter.Name = "lblFooter";
            this.lblFooter.Size = new System.Drawing.Size(714, 15);
            this.lblFooter.TabIndex = 3;
            this.lblFooter.Tag = "muted";
            this.lblFooter.Text = "Chân trang";
            //
            // layoutButtons
            //
            this.layoutButtons.AutoSize = true;
            this.layoutButtons.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.layoutButtons.ColumnCount = 5;
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.Controls.Add(this.btnCopy, 0, 0);
            this.layoutButtons.Controls.Add(this.btnExport, 1, 0);
            this.layoutButtons.Controls.Add(this.btnCad, 2, 0);
            this.layoutButtons.Controls.Add(this.lblStatus, 3, 0);
            this.layoutButtons.Controls.Add(this.btnClose, 4, 0);
            this.layoutButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutButtons.Location = new System.Drawing.Point(12, 384);
            this.layoutButtons.Margin = new System.Windows.Forms.Padding(0, 8, 0, 0);
            this.layoutButtons.Name = "layoutButtons";
            this.layoutButtons.RowCount = 1;
            this.layoutButtons.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutButtons.Size = new System.Drawing.Size(720, 45);
            this.layoutButtons.TabIndex = 4;
            //
            // btnCopy
            //
            this.btnCopy.AutoSize = true;
            this.btnCopy.Location = new System.Drawing.Point(3, 3);
            this.btnCopy.MinimumSize = new System.Drawing.Size(110, 30);
            this.btnCopy.Name = "btnCopy";
            this.btnCopy.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnCopy.Size = new System.Drawing.Size(120, 30);
            this.btnCopy.TabIndex = 0;
            this.btnCopy.Tag = "primary";
            this.btnCopy.Text = "Sao chép (Excel)";
            this.btnCopy.UseVisualStyleBackColor = true;
            this.btnCopy.Click += new System.EventHandler(this.btnCopy_Click);
            //
            // btnExport
            //
            this.btnExport.AutoSize = true;
            this.btnExport.Location = new System.Drawing.Point(129, 3);
            this.btnExport.MinimumSize = new System.Drawing.Size(110, 30);
            this.btnExport.Name = "btnExport";
            this.btnExport.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnExport.Size = new System.Drawing.Size(96, 30);
            this.btnExport.TabIndex = 1;
            this.btnExport.Text = "Xuất Excel...";
            this.btnExport.UseVisualStyleBackColor = true;
            this.btnExport.Click += new System.EventHandler(this.btnExport_Click);
            //
            // btnCad
            //
            this.btnCad.AutoSize = true;
            this.btnCad.Location = new System.Drawing.Point(231, 3);
            this.btnCad.MinimumSize = new System.Drawing.Size(110, 30);
            this.btnCad.Name = "btnCad";
            this.btnCad.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnCad.Size = new System.Drawing.Size(130, 30);
            this.btnCad.TabIndex = 2;
            this.btnCad.Text = "Chèn bảng vào CAD";
            this.btnCad.UseVisualStyleBackColor = true;
            this.btnCad.Visible = false;
            this.btnCad.Click += new System.EventHandler(this.btnCad_Click);
            //
            // lblStatus
            //
            this.lblStatus.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblStatus.AutoEllipsis = true;
            this.lblStatus.Location = new System.Drawing.Point(234, 10);
            this.lblStatus.Margin = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.lblStatus.Name = "lblStatus";
            this.lblStatus.Size = new System.Drawing.Size(384, 15);
            this.lblStatus.TabIndex = 2;
            this.lblStatus.Tag = "muted";
            //
            // btnClose
            //
            this.btnClose.AutoSize = true;
            this.btnClose.Location = new System.Drawing.Point(627, 3);
            this.btnClose.MinimumSize = new System.Drawing.Size(90, 30);
            this.btnClose.Name = "btnClose";
            this.btnClose.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnClose.Size = new System.Drawing.Size(90, 30);
            this.btnClose.TabIndex = 3;
            this.btnClose.Text = "Đóng";
            this.btnClose.UseVisualStyleBackColor = true;
            this.btnClose.Click += new System.EventHandler(this.btnClose_Click);
            //
            // TableResultForm
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.CancelButton = this.btnClose;
            this.ClientSize = new System.Drawing.Size(744, 441);
            this.Controls.Add(this.layoutRoot);
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(520, 320);
            this.Name = "TableResultForm";
            this.Text = "Kết quả";
            this.layoutRoot.ResumeLayout(false);
            this.layoutRoot.PerformLayout();
            this.layoutButtons.ResumeLayout(false);
            this.layoutButtons.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel layoutRoot;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblSubtitle;
        private YFaster.UI.Controls.ResultGrid resultGrid;
        private System.Windows.Forms.Label lblFooter;
        private System.Windows.Forms.TableLayoutPanel layoutButtons;
        private System.Windows.Forms.Button btnCopy;
        private System.Windows.Forms.Button btnExport;
        private System.Windows.Forms.Button btnCad;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.Button btnClose;
    }
}
