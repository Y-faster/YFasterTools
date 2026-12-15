#nullable disable

namespace YFaster.UI.Cad
{
    partial class TitleBlockForm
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
            this.flowTools = new System.Windows.Forms.FlowLayoutPanel();
            this.lblBlock = new System.Windows.Forms.Label();
            this.cboBlock = new System.Windows.Forms.ComboBox();
            this.lblTag = new System.Windows.Forms.Label();
            this.cboTag = new System.Windows.Forms.ComboBox();
            this.lblFormat = new System.Windows.Forms.Label();
            this.txtFormat = new System.Windows.Forms.TextBox();
            this.lblStart = new System.Windows.Forms.Label();
            this.numStart = new System.Windows.Forms.NumericUpDown();
            this.btnNumber = new System.Windows.Forms.Button();
            this.btnFillDown = new System.Windows.Forms.Button();
            this.grid = new System.Windows.Forms.DataGridView();
            this.lblFooter = new System.Windows.Forms.Label();
            this.lblChanged = new System.Windows.Forms.Label();
            this.layoutButtons = new System.Windows.Forms.TableLayoutPanel();
            this.btnExport = new System.Windows.Forms.Button();
            this.btnImport = new System.Windows.Forms.Button();
            this.lblStatus = new System.Windows.Forms.Label();
            this.btnUndo = new System.Windows.Forms.Button();
            this.btnApply = new System.Windows.Forms.Button();
            this.btnClose = new System.Windows.Forms.Button();
            this.layoutRoot.SuspendLayout();
            this.flowTools.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numStart)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.grid)).BeginInit();
            this.layoutButtons.SuspendLayout();
            this.SuspendLayout();
            //
            // layoutRoot
            //
            this.layoutRoot.ColumnCount = 1;
            this.layoutRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.Controls.Add(this.lblTitle, 0, 0);
            this.layoutRoot.Controls.Add(this.flowTools, 0, 1);
            this.layoutRoot.Controls.Add(this.grid, 0, 2);
            this.layoutRoot.Controls.Add(this.lblFooter, 0, 3);
            this.layoutRoot.Controls.Add(this.lblChanged, 0, 4);
            this.layoutRoot.Controls.Add(this.layoutButtons, 0, 5);
            this.layoutRoot.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutRoot.Location = new System.Drawing.Point(0, 0);
            this.layoutRoot.Name = "layoutRoot";
            this.layoutRoot.Padding = new System.Windows.Forms.Padding(12);
            this.layoutRoot.RowCount = 6;
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.Size = new System.Drawing.Size(964, 561);
            this.layoutRoot.TabIndex = 0;
            //
            // lblTitle
            //
            this.lblTitle.AutoSize = true;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblTitle.Margin = new System.Windows.Forms.Padding(3, 0, 3, 6);
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.TabIndex = 0;
            this.lblTitle.Text = "Khung tên hàng loạt";
            //
            // flowTools
            //
            this.flowTools.AutoSize = true;
            this.flowTools.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.flowTools.Controls.Add(this.lblBlock);
            this.flowTools.Controls.Add(this.cboBlock);
            this.flowTools.Controls.Add(this.lblTag);
            this.flowTools.Controls.Add(this.cboTag);
            this.flowTools.Controls.Add(this.lblFormat);
            this.flowTools.Controls.Add(this.txtFormat);
            this.flowTools.Controls.Add(this.lblStart);
            this.flowTools.Controls.Add(this.numStart);
            this.flowTools.Controls.Add(this.btnNumber);
            this.flowTools.Controls.Add(this.btnFillDown);
            this.flowTools.Dock = System.Windows.Forms.DockStyle.Fill;
            this.flowTools.Margin = new System.Windows.Forms.Padding(0, 0, 0, 6);
            this.flowTools.Name = "flowTools";
            this.flowTools.TabIndex = 1;
            //
            // lblBlock
            //
            this.lblBlock.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblBlock.AutoSize = true;
            this.lblBlock.Margin = new System.Windows.Forms.Padding(3, 0, 3, 0);
            this.lblBlock.Name = "lblBlock";
            this.lblBlock.TabIndex = 0;
            this.lblBlock.Text = "Block:";
            //
            // cboBlock
            //
            this.cboBlock.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cboBlock.Margin = new System.Windows.Forms.Padding(3, 6, 20, 3);
            this.cboBlock.Name = "cboBlock";
            this.cboBlock.Size = new System.Drawing.Size(140, 23);
            this.cboBlock.TabIndex = 1;
            this.cboBlock.SelectedIndexChanged += new System.EventHandler(this.cboBlock_SelectedIndexChanged);
            //
            // lblTag
            //
            this.lblTag.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblTag.AutoSize = true;
            this.lblTag.Margin = new System.Windows.Forms.Padding(3, 0, 3, 0);
            this.lblTag.Name = "lblTag";
            this.lblTag.TabIndex = 2;
            this.lblTag.Text = "Đánh số tờ vào thẻ:";
            //
            // cboTag
            //
            this.cboTag.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cboTag.Margin = new System.Windows.Forms.Padding(3, 6, 3, 3);
            this.cboTag.Name = "cboTag";
            this.cboTag.Size = new System.Drawing.Size(120, 23);
            this.cboTag.TabIndex = 3;
            //
            // lblFormat
            //
            this.lblFormat.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblFormat.AutoSize = true;
            this.lblFormat.Margin = new System.Windows.Forms.Padding(3, 0, 3, 0);
            this.lblFormat.Name = "lblFormat";
            this.lblFormat.TabIndex = 4;
            this.lblFormat.Text = "Mẫu:";
            //
            // txtFormat
            //
            this.txtFormat.Margin = new System.Windows.Forms.Padding(3, 6, 3, 3);
            this.txtFormat.Name = "txtFormat";
            this.txtFormat.Size = new System.Drawing.Size(100, 23);
            this.txtFormat.TabIndex = 5;
            this.txtFormat.Text = "{0:00}/{1:00}";
            //
            // lblStart
            //
            this.lblStart.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblStart.AutoSize = true;
            this.lblStart.Margin = new System.Windows.Forms.Padding(3, 0, 3, 0);
            this.lblStart.Name = "lblStart";
            this.lblStart.TabIndex = 6;
            this.lblStart.Text = "Bắt đầu:";
            //
            // numStart
            //
            this.numStart.Margin = new System.Windows.Forms.Padding(3, 6, 3, 3);
            this.numStart.Maximum = new decimal(new int[] { 9999, 0, 0, 0 });
            this.numStart.Minimum = new decimal(new int[] { 0, 0, 0, 0 });
            this.numStart.Name = "numStart";
            this.numStart.Size = new System.Drawing.Size(56, 23);
            this.numStart.TabIndex = 7;
            this.numStart.Value = new decimal(new int[] { 1, 0, 0, 0 });
            //
            // btnNumber
            //
            this.btnNumber.AutoSize = true;
            this.btnNumber.Location = new System.Drawing.Point(0, 3);
            this.btnNumber.MinimumSize = new System.Drawing.Size(84, 30);
            this.btnNumber.Name = "btnNumber";
            this.btnNumber.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnNumber.Size = new System.Drawing.Size(84, 30);
            this.btnNumber.TabIndex = 8;
            this.btnNumber.Text = "Đánh số";
            this.btnNumber.UseVisualStyleBackColor = true;
            this.btnNumber.Click += new System.EventHandler(this.btnNumber_Click);
            //
            // btnFillDown
            //
            this.btnFillDown.AutoSize = true;
            this.btnFillDown.Location = new System.Drawing.Point(0, 3);
            this.btnFillDown.MinimumSize = new System.Drawing.Size(90, 30);
            this.btnFillDown.Name = "btnFillDown";
            this.btnFillDown.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnFillDown.Size = new System.Drawing.Size(90, 30);
            this.btnFillDown.TabIndex = 9;
            this.btnFillDown.Text = "Điền xuống";
            this.btnFillDown.UseVisualStyleBackColor = true;
            this.btnFillDown.Click += new System.EventHandler(this.btnFillDown_Click);
            //
            // grid
            //
            this.grid.AllowUserToAddRows = false;
            this.grid.AllowUserToDeleteRows = false;
            this.grid.AllowUserToResizeRows = false;
            this.grid.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this.grid.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grid.EditMode = System.Windows.Forms.DataGridViewEditMode.EditOnKeystrokeOrF2;
            this.grid.Name = "grid";
            this.grid.RowHeadersVisible = false;
            this.grid.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.CellSelect;
            this.grid.ShowCellToolTips = true;
            this.grid.TabIndex = 2;
            this.grid.CellValueChanged += new System.Windows.Forms.DataGridViewCellEventHandler(this.grid_CellValueChanged);
            //
            // lblFooter
            //
            this.lblFooter.AutoSize = true;
            this.lblFooter.Margin = new System.Windows.Forms.Padding(3, 6, 3, 0);
            this.lblFooter.Name = "lblFooter";
            this.lblFooter.TabIndex = 3;
            this.lblFooter.Tag = "muted";
            this.lblFooter.Text = "Số khung tên";
            //
            // lblChanged
            //
            this.lblChanged.AutoSize = true;
            this.lblChanged.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblChanged.Margin = new System.Windows.Forms.Padding(3, 4, 3, 0);
            this.lblChanged.Name = "lblChanged";
            this.lblChanged.TabIndex = 4;
            this.lblChanged.Text = "Chưa có thay đổi.";
            //
            // layoutButtons
            //
            this.layoutButtons.AutoSize = true;
            this.layoutButtons.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.layoutButtons.ColumnCount = 6;
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.Controls.Add(this.btnExport, 0, 0);
            this.layoutButtons.Controls.Add(this.btnImport, 1, 0);
            this.layoutButtons.Controls.Add(this.lblStatus, 2, 0);
            this.layoutButtons.Controls.Add(this.btnUndo, 3, 0);
            this.layoutButtons.Controls.Add(this.btnApply, 4, 0);
            this.layoutButtons.Controls.Add(this.btnClose, 5, 0);
            this.layoutButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutButtons.Margin = new System.Windows.Forms.Padding(0, 8, 0, 0);
            this.layoutButtons.Name = "layoutButtons";
            this.layoutButtons.RowCount = 1;
            this.layoutButtons.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutButtons.TabIndex = 5;
            //
            // btnExport
            //
            this.btnExport.AutoSize = true;
            this.btnExport.Location = new System.Drawing.Point(3, 3);
            this.btnExport.MinimumSize = new System.Drawing.Size(100, 30);
            this.btnExport.Name = "btnExport";
            this.btnExport.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnExport.Size = new System.Drawing.Size(100, 30);
            this.btnExport.TabIndex = 0;
            this.btnExport.Text = "Xuất Excel...";
            this.btnExport.UseVisualStyleBackColor = true;
            this.btnExport.Click += new System.EventHandler(this.btnExport_Click);
            //
            // btnImport
            //
            this.btnImport.AutoSize = true;
            this.btnImport.Location = new System.Drawing.Point(109, 3);
            this.btnImport.MinimumSize = new System.Drawing.Size(100, 30);
            this.btnImport.Name = "btnImport";
            this.btnImport.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnImport.Size = new System.Drawing.Size(100, 30);
            this.btnImport.TabIndex = 1;
            this.btnImport.Text = "Nhập Excel...";
            this.btnImport.UseVisualStyleBackColor = true;
            this.btnImport.Click += new System.EventHandler(this.btnImport_Click);
            //
            // lblStatus
            //
            this.lblStatus.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblStatus.AutoEllipsis = true;
            this.lblStatus.Margin = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.lblStatus.Name = "lblStatus";
            this.lblStatus.Size = new System.Drawing.Size(300, 15);
            this.lblStatus.TabIndex = 2;
            this.lblStatus.Tag = "muted";
            //
            // btnUndo
            //
            this.btnUndo.AutoSize = true;
            this.btnUndo.Location = new System.Drawing.Point(0, 3);
            this.btnUndo.MinimumSize = new System.Drawing.Size(80, 30);
            this.btnUndo.Name = "btnUndo";
            this.btnUndo.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnUndo.Size = new System.Drawing.Size(80, 30);
            this.btnUndo.TabIndex = 3;
            this.btnUndo.Text = "Bỏ sửa";
            this.btnUndo.UseVisualStyleBackColor = true;
            this.btnUndo.Click += new System.EventHandler(this.btnUndo_Click);
            //
            // btnApply
            //
            this.btnApply.AutoSize = true;
            this.btnApply.Location = new System.Drawing.Point(0, 3);
            this.btnApply.MinimumSize = new System.Drawing.Size(120, 30);
            this.btnApply.Name = "btnApply";
            this.btnApply.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnApply.Size = new System.Drawing.Size(120, 30);
            this.btnApply.TabIndex = 4;
            this.btnApply.Tag = "primary";
            this.btnApply.Text = "Ghi vào bản vẽ";
            this.btnApply.UseVisualStyleBackColor = true;
            this.btnApply.Click += new System.EventHandler(this.btnApply_Click);
            //
            // btnClose
            //
            this.btnClose.AutoSize = true;
            this.btnClose.Location = new System.Drawing.Point(0, 3);
            this.btnClose.MinimumSize = new System.Drawing.Size(80, 30);
            this.btnClose.Name = "btnClose";
            this.btnClose.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnClose.Size = new System.Drawing.Size(80, 30);
            this.btnClose.TabIndex = 5;
            this.btnClose.Text = "Đóng";
            this.btnClose.UseVisualStyleBackColor = true;
            this.btnClose.Click += new System.EventHandler(this.btnClose_Click);
            //
            // TitleBlockForm
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.ClientSize = new System.Drawing.Size(964, 561);
            this.Controls.Add(this.layoutRoot);
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(720, 400);
            this.Name = "TitleBlockForm";
            this.Text = "Khung tên hàng loạt";
            this.layoutRoot.ResumeLayout(false);
            this.layoutRoot.PerformLayout();
            this.flowTools.ResumeLayout(false);
            this.flowTools.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numStart)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.grid)).EndInit();
            this.layoutButtons.ResumeLayout(false);
            this.layoutButtons.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel layoutRoot;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.FlowLayoutPanel flowTools;
        private System.Windows.Forms.Label lblBlock;
        private System.Windows.Forms.ComboBox cboBlock;
        private System.Windows.Forms.Label lblTag;
        private System.Windows.Forms.ComboBox cboTag;
        private System.Windows.Forms.Label lblFormat;
        private System.Windows.Forms.TextBox txtFormat;
        private System.Windows.Forms.Label lblStart;
        private System.Windows.Forms.NumericUpDown numStart;
        private System.Windows.Forms.Button btnNumber;
        private System.Windows.Forms.Button btnFillDown;
        private System.Windows.Forms.DataGridView grid;
        private System.Windows.Forms.Label lblFooter;
        private System.Windows.Forms.Label lblChanged;
        private System.Windows.Forms.TableLayoutPanel layoutButtons;
        private System.Windows.Forms.Button btnExport;
        private System.Windows.Forms.Button btnImport;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.Button btnUndo;
        private System.Windows.Forms.Button btnApply;
        private System.Windows.Forms.Button btnClose;
    }
}
