#nullable disable

namespace YFaster.UI.Cad
{
    partial class BlockCountForm
    {
        /// <summary>Biến bắt buộc của Designer.</summary>
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            this.layoutRoot = new System.Windows.Forms.TableLayoutPanel();
            this.lblTitle = new System.Windows.Forms.Label();
            this.lblSubtitle = new System.Windows.Forms.Label();
            this.flowOptions = new System.Windows.Forms.FlowLayoutPanel();
            this.lblFilter = new System.Windows.Forms.Label();
            this.txtFilter = new System.Windows.Forms.TextBox();
            this.chkByLayer = new System.Windows.Forms.CheckBox();
            this.lblAttribute = new System.Windows.Forms.Label();
            this.cboAttribute = new System.Windows.Forms.ComboBox();
            this.resultGrid = new YFaster.UI.Controls.ResultGrid();
            this.lblFooter = new System.Windows.Forms.Label();
            this.layoutButtons = new System.Windows.Forms.TableLayoutPanel();
            this.btnCopy = new System.Windows.Forms.Button();
            this.btnExport = new System.Windows.Forms.Button();
            this.lblStatus = new System.Windows.Forms.Label();
            this.btnClose = new System.Windows.Forms.Button();
            this.layoutRoot.SuspendLayout();
            this.flowOptions.SuspendLayout();
            this.layoutButtons.SuspendLayout();
            this.SuspendLayout();
            //
            // layoutRoot
            //
            this.layoutRoot.ColumnCount = 1;
            this.layoutRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.Controls.Add(this.lblTitle, 0, 0);
            this.layoutRoot.Controls.Add(this.lblSubtitle, 0, 1);
            this.layoutRoot.Controls.Add(this.flowOptions, 0, 2);
            this.layoutRoot.Controls.Add(this.resultGrid, 0, 3);
            this.layoutRoot.Controls.Add(this.lblFooter, 0, 4);
            this.layoutRoot.Controls.Add(this.layoutButtons, 0, 5);
            this.layoutRoot.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutRoot.Location = new System.Drawing.Point(0, 0);
            this.layoutRoot.Name = "layoutRoot";
            this.layoutRoot.Padding = new System.Windows.Forms.Padding(12);
            this.layoutRoot.RowCount = 6;
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.Size = new System.Drawing.Size(704, 481);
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
            this.lblTitle.Size = new System.Drawing.Size(674, 21);
            this.lblTitle.TabIndex = 0;
            this.lblTitle.Text = "Thống kê block";
            //
            // lblSubtitle
            //
            this.lblSubtitle.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblSubtitle.AutoEllipsis = true;
            this.lblSubtitle.Location = new System.Drawing.Point(15, 35);
            this.lblSubtitle.Margin = new System.Windows.Forms.Padding(3, 0, 3, 6);
            this.lblSubtitle.Name = "lblSubtitle";
            this.lblSubtitle.Size = new System.Drawing.Size(674, 15);
            this.lblSubtitle.TabIndex = 1;
            this.lblSubtitle.Tag = "muted";
            this.lblSubtitle.Text = "Phạm vi";
            //
            // flowOptions
            //
            this.flowOptions.AutoSize = true;
            this.flowOptions.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.flowOptions.Controls.Add(this.lblFilter);
            this.flowOptions.Controls.Add(this.txtFilter);
            this.flowOptions.Controls.Add(this.chkByLayer);
            this.flowOptions.Controls.Add(this.lblAttribute);
            this.flowOptions.Controls.Add(this.cboAttribute);
            this.flowOptions.Dock = System.Windows.Forms.DockStyle.Fill;
            this.flowOptions.Location = new System.Drawing.Point(12, 56);
            this.flowOptions.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            this.flowOptions.Name = "flowOptions";
            this.flowOptions.Size = new System.Drawing.Size(680, 29);
            this.flowOptions.TabIndex = 2;
            //
            // lblFilter
            //
            this.lblFilter.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblFilter.AutoSize = true;
            this.lblFilter.Location = new System.Drawing.Point(3, 7);
            this.lblFilter.Name = "lblFilter";
            this.lblFilter.Size = new System.Drawing.Size(73, 15);
            this.lblFilter.TabIndex = 0;
            this.lblFilter.Text = "Lọc tên block:";
            //
            // txtFilter
            //
            this.txtFilter.Location = new System.Drawing.Point(82, 3);
            this.txtFilter.Margin = new System.Windows.Forms.Padding(3, 3, 16, 3);
            this.txtFilter.Name = "txtFilter";
            this.txtFilter.Size = new System.Drawing.Size(150, 23);
            this.txtFilter.TabIndex = 1;
            this.txtFilter.TextChanged += new System.EventHandler(this.Options_Changed);
            //
            // chkByLayer
            //
            this.chkByLayer.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.chkByLayer.AutoSize = true;
            this.chkByLayer.Location = new System.Drawing.Point(251, 5);
            this.chkByLayer.Margin = new System.Windows.Forms.Padding(3, 3, 16, 3);
            this.chkByLayer.Name = "chkByLayer";
            this.chkByLayer.Size = new System.Drawing.Size(124, 19);
            this.chkByLayer.TabIndex = 2;
            this.chkByLayer.Text = "Nhóm theo layer";
            this.chkByLayer.UseVisualStyleBackColor = true;
            this.chkByLayer.CheckedChanged += new System.EventHandler(this.Options_Changed);
            //
            // lblAttribute
            //
            this.lblAttribute.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblAttribute.AutoSize = true;
            this.lblAttribute.Location = new System.Drawing.Point(394, 7);
            this.lblAttribute.Name = "lblAttribute";
            this.lblAttribute.Size = new System.Drawing.Size(117, 15);
            this.lblAttribute.TabIndex = 3;
            this.lblAttribute.Text = "Nhóm theo thuộc tính:";
            //
            // cboAttribute
            //
            this.cboAttribute.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cboAttribute.FormattingEnabled = true;
            this.cboAttribute.Location = new System.Drawing.Point(517, 3);
            this.cboAttribute.Name = "cboAttribute";
            this.cboAttribute.Size = new System.Drawing.Size(150, 23);
            this.cboAttribute.TabIndex = 4;
            this.cboAttribute.SelectedIndexChanged += new System.EventHandler(this.Options_Changed);
            //
            // resultGrid
            //
            this.resultGrid.Dock = System.Windows.Forms.DockStyle.Fill;
            this.resultGrid.Location = new System.Drawing.Point(15, 94);
            this.resultGrid.Name = "resultGrid";
            this.resultGrid.Size = new System.Drawing.Size(674, 297);
            this.resultGrid.TabIndex = 3;
            //
            // lblFooter
            //
            this.lblFooter.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblFooter.AutoSize = true;
            this.lblFooter.Location = new System.Drawing.Point(15, 400);
            this.lblFooter.Margin = new System.Windows.Forms.Padding(3, 6, 3, 0);
            this.lblFooter.Name = "lblFooter";
            this.lblFooter.Size = new System.Drawing.Size(674, 15);
            this.lblFooter.TabIndex = 4;
            this.lblFooter.Tag = "muted";
            this.lblFooter.Text = "Tổng";
            //
            // layoutButtons
            //
            this.layoutButtons.AutoSize = true;
            this.layoutButtons.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.layoutButtons.ColumnCount = 4;
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.Controls.Add(this.btnCopy, 0, 0);
            this.layoutButtons.Controls.Add(this.btnExport, 1, 0);
            this.layoutButtons.Controls.Add(this.lblStatus, 2, 0);
            this.layoutButtons.Controls.Add(this.btnClose, 3, 0);
            this.layoutButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutButtons.Location = new System.Drawing.Point(12, 423);
            this.layoutButtons.Margin = new System.Windows.Forms.Padding(0, 8, 0, 0);
            this.layoutButtons.Name = "layoutButtons";
            this.layoutButtons.RowCount = 1;
            this.layoutButtons.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutButtons.Size = new System.Drawing.Size(680, 36);
            this.layoutButtons.TabIndex = 5;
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
            this.btnExport.Size = new System.Drawing.Size(110, 30);
            this.btnExport.TabIndex = 1;
            this.btnExport.Text = "Xuất Excel...";
            this.btnExport.UseVisualStyleBackColor = true;
            this.btnExport.Click += new System.EventHandler(this.btnExport_Click);
            //
            // lblStatus
            //
            this.lblStatus.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblStatus.AutoEllipsis = true;
            this.lblStatus.Location = new System.Drawing.Point(248, 10);
            this.lblStatus.Margin = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.lblStatus.Name = "lblStatus";
            this.lblStatus.Size = new System.Drawing.Size(330, 15);
            this.lblStatus.TabIndex = 2;
            this.lblStatus.Tag = "muted";
            //
            // btnClose
            //
            this.btnClose.AutoSize = true;
            this.btnClose.Location = new System.Drawing.Point(587, 3);
            this.btnClose.MinimumSize = new System.Drawing.Size(90, 30);
            this.btnClose.Name = "btnClose";
            this.btnClose.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnClose.Size = new System.Drawing.Size(90, 30);
            this.btnClose.TabIndex = 3;
            this.btnClose.Text = "Đóng";
            this.btnClose.UseVisualStyleBackColor = true;
            this.btnClose.Click += new System.EventHandler(this.btnClose_Click);
            //
            // BlockCountForm
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.CancelButton = this.btnClose;
            this.ClientSize = new System.Drawing.Size(704, 481);
            this.Controls.Add(this.layoutRoot);
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(560, 360);
            this.Name = "BlockCountForm";
            this.Text = "Thống kê block";
            this.layoutRoot.ResumeLayout(false);
            this.layoutRoot.PerformLayout();
            this.flowOptions.ResumeLayout(false);
            this.flowOptions.PerformLayout();
            this.layoutButtons.ResumeLayout(false);
            this.layoutButtons.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel layoutRoot;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblSubtitle;
        private System.Windows.Forms.FlowLayoutPanel flowOptions;
        private System.Windows.Forms.Label lblFilter;
        private System.Windows.Forms.TextBox txtFilter;
        private System.Windows.Forms.CheckBox chkByLayer;
        private System.Windows.Forms.Label lblAttribute;
        private System.Windows.Forms.ComboBox cboAttribute;
        private YFaster.UI.Controls.ResultGrid resultGrid;
        private System.Windows.Forms.Label lblFooter;
        private System.Windows.Forms.TableLayoutPanel layoutButtons;
        private System.Windows.Forms.Button btnCopy;
        private System.Windows.Forms.Button btnExport;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.Button btnClose;
    }
}
