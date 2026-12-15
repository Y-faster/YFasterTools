#nullable disable

namespace YFaster.UI.Cad
{
    partial class PlotPdfForm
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
            this.grpSource = new System.Windows.Forms.GroupBox();
            this.layoutSource = new System.Windows.Forms.TableLayoutPanel();
            this.rbLayouts = new System.Windows.Forms.RadioButton();
            this.rbModel = new System.Windows.Forms.RadioButton();
            this.lblFrame = new System.Windows.Forms.Label();
            this.txtFrameFilter = new System.Windows.Forms.TextBox();
            this.btnPick = new System.Windows.Forms.Button();
            this.lblOrder = new System.Windows.Forms.Label();
            this.cboOrder = new System.Windows.Forms.ComboBox();
            this.btnReload = new System.Windows.Forms.Button();
            this.layoutSheets = new System.Windows.Forms.TableLayoutPanel();
            this.lvSheets = new System.Windows.Forms.ListView();
            this.colNo = new System.Windows.Forms.ColumnHeader();
            this.colName = new System.Windows.Forms.ColumnHeader();
            this.colPaper = new System.Windows.Forms.ColumnHeader();
            this.colNote = new System.Windows.Forms.ColumnHeader();
            this.flowSide = new System.Windows.Forms.FlowLayoutPanel();
            this.btnUp = new System.Windows.Forms.Button();
            this.btnDown = new System.Windows.Forms.Button();
            this.btnAll = new System.Windows.Forms.Button();
            this.btnNone = new System.Windows.Forms.Button();
            this.lblCount = new System.Windows.Forms.Label();
            this.grpOutput = new System.Windows.Forms.GroupBox();
            this.layoutOutput = new System.Windows.Forms.TableLayoutPanel();
            this.lblDevice = new System.Windows.Forms.Label();
            this.cboDevice = new System.Windows.Forms.ComboBox();
            this.lblStyle = new System.Windows.Forms.Label();
            this.cboStyle = new System.Windows.Forms.ComboBox();
            this.lblPaper = new System.Windows.Forms.Label();
            this.cboPaper = new System.Windows.Forms.ComboBox();
            this.chkCombine = new System.Windows.Forms.CheckBox();
            this.lblFolder = new System.Windows.Forms.Label();
            this.txtFolder = new System.Windows.Forms.TextBox();
            this.btnBrowse = new System.Windows.Forms.Button();
            this.lblPattern = new System.Windows.Forms.Label();
            this.txtPattern = new System.Windows.Forms.TextBox();
            this.chkOpenFolder = new System.Windows.Forms.CheckBox();
            this.lblPreview = new System.Windows.Forms.Label();
            this.layoutButtons = new System.Windows.Forms.TableLayoutPanel();
            this.lblStatus = new System.Windows.Forms.Label();
            this.btnPlot = new System.Windows.Forms.Button();
            this.btnClose = new System.Windows.Forms.Button();
            this.layoutRoot.SuspendLayout();
            this.grpSource.SuspendLayout();
            this.layoutSource.SuspendLayout();
            this.layoutSheets.SuspendLayout();
            this.flowSide.SuspendLayout();
            this.grpOutput.SuspendLayout();
            this.layoutOutput.SuspendLayout();
            this.layoutButtons.SuspendLayout();
            this.SuspendLayout();
            //
            // layoutRoot
            //
            this.layoutRoot.ColumnCount = 1;
            this.layoutRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.Controls.Add(this.lblTitle, 0, 0);
            this.layoutRoot.Controls.Add(this.grpSource, 0, 1);
            this.layoutRoot.Controls.Add(this.layoutSheets, 0, 2);
            this.layoutRoot.Controls.Add(this.lblCount, 0, 3);
            this.layoutRoot.Controls.Add(this.grpOutput, 0, 4);
            this.layoutRoot.Controls.Add(this.layoutButtons, 0, 5);
            this.layoutRoot.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutRoot.Name = "layoutRoot";
            this.layoutRoot.Padding = new System.Windows.Forms.Padding(12);
            this.layoutRoot.RowCount = 6;
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.TabIndex = 0;
            this.layoutRoot.Location = new System.Drawing.Point(0, 0);
            this.layoutRoot.Size = new System.Drawing.Size(824, 661);
            //
            // lblTitle
            //
            this.lblTitle.AutoSize = true;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblTitle.Margin = new System.Windows.Forms.Padding(3, 0, 3, 6);
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.TabIndex = 0;
            this.lblTitle.Text = "In PDF hàng loạt";
            //
            // grpSource
            //
            this.grpSource.AutoSize = true;
            this.grpSource.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.grpSource.Controls.Add(this.layoutSource);
            this.grpSource.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grpSource.Name = "grpSource";
            this.grpSource.Padding = new System.Windows.Forms.Padding(8, 4, 8, 6);
            this.grpSource.TabIndex = 1;
            this.grpSource.TabStop = false;
            this.grpSource.Text = "Nguồn tờ in";
            //
            // layoutSource
            //
            this.layoutSource.AutoSize = true;
            this.layoutSource.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.layoutSource.ColumnCount = 6;
            this.layoutSource.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutSource.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutSource.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutSource.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutSource.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutSource.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutSource.Controls.Add(this.rbLayouts, 0, 0);
            this.layoutSource.SetColumnSpan(this.rbLayouts, 2);
            this.layoutSource.Controls.Add(this.rbModel, 2, 0);
            this.layoutSource.SetColumnSpan(this.rbModel, 4);
            this.layoutSource.Controls.Add(this.lblFrame, 0, 1);
            this.layoutSource.Controls.Add(this.txtFrameFilter, 1, 1);
            this.layoutSource.Controls.Add(this.btnPick, 2, 1);
            this.layoutSource.Controls.Add(this.lblOrder, 3, 1);
            this.layoutSource.Controls.Add(this.cboOrder, 4, 1);
            this.layoutSource.Controls.Add(this.btnReload, 5, 1);
            this.layoutSource.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutSource.Name = "layoutSource";
            this.layoutSource.RowCount = 2;
            this.layoutSource.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutSource.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutSource.TabIndex = 0;
            //
            // rbLayouts
            //
            this.rbLayouts.AutoSize = true;
            this.rbLayouts.Margin = new System.Windows.Forms.Padding(3, 3, 24, 3);
            this.rbLayouts.Name = "rbLayouts";
            this.rbLayouts.TabIndex = 0;
            this.rbLayouts.TabStop = true;
            this.rbLayouts.Text = "Các layout giấy (theo thứ tự tab, giữ thiết lập trang)";
            this.rbLayouts.UseVisualStyleBackColor = true;
            this.rbLayouts.CheckedChanged += new System.EventHandler(this.Source_CheckedChanged);
            //
            // rbModel
            //
            this.rbModel.AutoSize = true;
            this.rbModel.Margin = new System.Windows.Forms.Padding(3, 3, 24, 3);
            this.rbModel.Name = "rbModel";
            this.rbModel.TabIndex = 1;
            this.rbModel.TabStop = true;
            this.rbModel.Text = "Khung tên trong Model (mỗi khung một tờ)";
            this.rbModel.UseVisualStyleBackColor = true;
            this.rbModel.CheckedChanged += new System.EventHandler(this.Source_CheckedChanged);
            //
            // lblFrame
            //
            this.lblFrame.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblFrame.AutoSize = true;
            this.lblFrame.Name = "lblFrame";
            this.lblFrame.TabIndex = 2;
            this.lblFrame.Text = "Tên block khung:";
            //
            // txtFrameFilter
            //
            this.txtFrameFilter.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtFrameFilter.Name = "txtFrameFilter";
            this.txtFrameFilter.Size = new System.Drawing.Size(160, 23);
            this.txtFrameFilter.TabIndex = 3;
            //
            // btnPick
            //
            this.btnPick.AutoSize = true;
            this.btnPick.MinimumSize = new System.Drawing.Size(120, 28);
            this.btnPick.Name = "btnPick";
            this.btnPick.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.btnPick.Size = new System.Drawing.Size(120, 28);
            this.btnPick.TabIndex = 4;
            this.btnPick.Text = "Chọn khung mẫu...";
            this.btnPick.UseVisualStyleBackColor = true;
            this.btnPick.Click += new System.EventHandler(this.btnPick_Click);
            //
            // lblOrder
            //
            this.lblOrder.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblOrder.AutoSize = true;
            this.lblOrder.Name = "lblOrder";
            this.lblOrder.TabIndex = 5;
            this.lblOrder.Text = "Thứ tự:";
            //
            // cboOrder
            //
            this.cboOrder.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.cboOrder.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cboOrder.FormattingEnabled = true;
            this.cboOrder.Name = "cboOrder";
            this.cboOrder.Size = new System.Drawing.Size(220, 23);
            this.cboOrder.TabIndex = 6;
            this.cboOrder.SelectedIndexChanged += new System.EventHandler(this.cboOrder_SelectedIndexChanged);
            //
            // btnReload
            //
            this.btnReload.AutoSize = true;
            this.btnReload.MinimumSize = new System.Drawing.Size(70, 28);
            this.btnReload.Name = "btnReload";
            this.btnReload.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.btnReload.Size = new System.Drawing.Size(70, 28);
            this.btnReload.TabIndex = 7;
            this.btnReload.Text = "Tải lại";
            this.btnReload.UseVisualStyleBackColor = true;
            this.btnReload.Click += new System.EventHandler(this.btnReload_Click);
            //
            // layoutSheets
            //
            this.layoutSheets.ColumnCount = 2;
            this.layoutSheets.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutSheets.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutSheets.Controls.Add(this.lvSheets, 0, 0);
            this.layoutSheets.Controls.Add(this.flowSide, 1, 0);
            this.layoutSheets.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutSheets.Margin = new System.Windows.Forms.Padding(0, 6, 0, 0);
            this.layoutSheets.Name = "layoutSheets";
            this.layoutSheets.RowCount = 1;
            this.layoutSheets.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutSheets.TabIndex = 2;
            //
            // lvSheets
            //
            this.lvSheets.CheckBoxes = true;
            this.lvSheets.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] { this.colNo, this.colName, this.colPaper, this.colNote });
            this.lvSheets.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lvSheets.FullRowSelect = true;
            this.lvSheets.HideSelection = false;
            this.lvSheets.MultiSelect = false;
            this.lvSheets.Name = "lvSheets";
            this.lvSheets.TabIndex = 0;
            this.lvSheets.UseCompatibleStateImageBehavior = false;
            this.lvSheets.View = System.Windows.Forms.View.Details;
            this.lvSheets.ItemChecked += new System.Windows.Forms.ItemCheckedEventHandler(this.lvSheets_ItemChecked);
            //
            // colNo
            //
            this.colNo.Text = "#";
            this.colNo.Width = 40;
            //
            // colName
            //
            this.colName.Text = "Tờ";
            this.colName.Width = 200;
            //
            // colPaper
            //
            this.colPaper.Text = "Khổ giấy";
            this.colPaper.Width = 230;
            //
            // colNote
            //
            this.colNote.Text = "Ghi chú";
            this.colNote.Width = 230;
            //
            // flowSide
            //
            this.flowSide.AutoSize = true;
            this.flowSide.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.flowSide.Controls.Add(this.btnUp);
            this.flowSide.Controls.Add(this.btnDown);
            this.flowSide.Controls.Add(this.btnAll);
            this.flowSide.Controls.Add(this.btnNone);
            this.flowSide.FlowDirection = System.Windows.Forms.FlowDirection.TopDown;
            this.flowSide.Name = "flowSide";
            this.flowSide.TabIndex = 1;
            //
            // btnUp
            //
            this.btnUp.AutoSize = true;
            this.btnUp.MinimumSize = new System.Drawing.Size(90, 28);
            this.btnUp.Name = "btnUp";
            this.btnUp.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.btnUp.Size = new System.Drawing.Size(90, 28);
            this.btnUp.TabIndex = 0;
            this.btnUp.Text = "Lên";
            this.btnUp.UseVisualStyleBackColor = true;
            this.btnUp.Click += new System.EventHandler(this.btnUp_Click);
            //
            // btnDown
            //
            this.btnDown.AutoSize = true;
            this.btnDown.MinimumSize = new System.Drawing.Size(90, 28);
            this.btnDown.Name = "btnDown";
            this.btnDown.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.btnDown.Size = new System.Drawing.Size(90, 28);
            this.btnDown.TabIndex = 1;
            this.btnDown.Text = "Xuống";
            this.btnDown.UseVisualStyleBackColor = true;
            this.btnDown.Click += new System.EventHandler(this.btnDown_Click);
            //
            // btnAll
            //
            this.btnAll.AutoSize = true;
            this.btnAll.MinimumSize = new System.Drawing.Size(90, 28);
            this.btnAll.Name = "btnAll";
            this.btnAll.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.btnAll.Size = new System.Drawing.Size(90, 28);
            this.btnAll.TabIndex = 2;
            this.btnAll.Text = "Chọn hết";
            this.btnAll.UseVisualStyleBackColor = true;
            this.btnAll.Click += new System.EventHandler(this.btnAll_Click);
            //
            // btnNone
            //
            this.btnNone.AutoSize = true;
            this.btnNone.MinimumSize = new System.Drawing.Size(90, 28);
            this.btnNone.Name = "btnNone";
            this.btnNone.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.btnNone.Size = new System.Drawing.Size(90, 28);
            this.btnNone.TabIndex = 3;
            this.btnNone.Text = "Bỏ hết";
            this.btnNone.UseVisualStyleBackColor = true;
            this.btnNone.Click += new System.EventHandler(this.btnNone_Click);
            //
            // lblCount
            //
            this.lblCount.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblCount.AutoSize = true;
            this.lblCount.Name = "lblCount";
            this.lblCount.TabIndex = 3;
            this.lblCount.Tag = "muted";
            this.lblCount.Text = "0 tờ";
            //
            // grpOutput
            //
            this.grpOutput.AutoSize = true;
            this.grpOutput.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.grpOutput.Controls.Add(this.layoutOutput);
            this.grpOutput.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grpOutput.Margin = new System.Windows.Forms.Padding(3, 8, 3, 3);
            this.grpOutput.Name = "grpOutput";
            this.grpOutput.Padding = new System.Windows.Forms.Padding(8, 4, 8, 6);
            this.grpOutput.TabIndex = 4;
            this.grpOutput.TabStop = false;
            this.grpOutput.Text = "Đầu ra";
            //
            // layoutOutput
            //
            this.layoutOutput.AutoSize = true;
            this.layoutOutput.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.layoutOutput.ColumnCount = 5;
            this.layoutOutput.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutOutput.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.layoutOutput.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutOutput.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.layoutOutput.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutOutput.Controls.Add(this.lblDevice, 0, 0);
            this.layoutOutput.Controls.Add(this.cboDevice, 1, 0);
            this.layoutOutput.Controls.Add(this.lblStyle, 2, 0);
            this.layoutOutput.Controls.Add(this.cboStyle, 3, 0);
            this.layoutOutput.SetColumnSpan(this.cboStyle, 2);
            this.layoutOutput.Controls.Add(this.lblPaper, 0, 1);
            this.layoutOutput.Controls.Add(this.cboPaper, 1, 1);
            this.layoutOutput.Controls.Add(this.chkCombine, 2, 1);
            this.layoutOutput.SetColumnSpan(this.chkCombine, 3);
            this.layoutOutput.Controls.Add(this.lblFolder, 0, 2);
            this.layoutOutput.Controls.Add(this.txtFolder, 1, 2);
            this.layoutOutput.SetColumnSpan(this.txtFolder, 3);
            this.layoutOutput.Controls.Add(this.btnBrowse, 4, 2);
            this.layoutOutput.Controls.Add(this.lblPattern, 0, 3);
            this.layoutOutput.Controls.Add(this.txtPattern, 1, 3);
            this.layoutOutput.Controls.Add(this.chkOpenFolder, 2, 3);
            this.layoutOutput.SetColumnSpan(this.chkOpenFolder, 3);
            this.layoutOutput.Controls.Add(this.lblPreview, 0, 4);
            this.layoutOutput.SetColumnSpan(this.lblPreview, 5);
            this.layoutOutput.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutOutput.Name = "layoutOutput";
            this.layoutOutput.RowCount = 5;
            this.layoutOutput.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutOutput.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutOutput.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutOutput.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutOutput.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutOutput.TabIndex = 0;
            //
            // lblDevice
            //
            this.lblDevice.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblDevice.AutoSize = true;
            this.lblDevice.Name = "lblDevice";
            this.lblDevice.TabIndex = 0;
            this.lblDevice.Text = "Máy in PDF:";
            //
            // cboDevice
            //
            this.cboDevice.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.cboDevice.FormattingEnabled = true;
            this.cboDevice.Name = "cboDevice";
            this.cboDevice.Size = new System.Drawing.Size(200, 23);
            this.cboDevice.TabIndex = 1;
            this.cboDevice.SelectionChangeCommitted += new System.EventHandler(this.cboDevice_SelectionChangeCommitted);
            //
            // lblStyle
            //
            this.lblStyle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblStyle.AutoSize = true;
            this.lblStyle.Name = "lblStyle";
            this.lblStyle.TabIndex = 2;
            this.lblStyle.Text = "Nét in:";
            //
            // cboStyle
            //
            this.cboStyle.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.cboStyle.FormattingEnabled = true;
            this.cboStyle.Name = "cboStyle";
            this.cboStyle.Size = new System.Drawing.Size(200, 23);
            this.cboStyle.TabIndex = 3;
            //
            // lblPaper
            //
            this.lblPaper.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblPaper.AutoSize = true;
            this.lblPaper.Name = "lblPaper";
            this.lblPaper.TabIndex = 4;
            this.lblPaper.Text = "Khổ mặc định:";
            //
            // cboPaper
            //
            this.cboPaper.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.cboPaper.FormattingEnabled = true;
            this.cboPaper.Name = "cboPaper";
            this.cboPaper.Size = new System.Drawing.Size(200, 23);
            this.cboPaper.TabIndex = 5;
            this.cboPaper.TextChanged += new System.EventHandler(this.Output_Changed);
            //
            // chkCombine
            //
            this.chkCombine.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.chkCombine.AutoSize = true;
            this.chkCombine.Name = "chkCombine";
            this.chkCombine.TabIndex = 6;
            this.chkCombine.Text = "Gộp thành 1 tệp PDF nhiều trang";
            this.chkCombine.UseVisualStyleBackColor = true;
            this.chkCombine.CheckedChanged += new System.EventHandler(this.Output_Changed);
            //
            // lblFolder
            //
            this.lblFolder.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblFolder.AutoSize = true;
            this.lblFolder.Name = "lblFolder";
            this.lblFolder.TabIndex = 7;
            this.lblFolder.Text = "Thư mục:";
            //
            // txtFolder
            //
            this.txtFolder.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtFolder.Name = "txtFolder";
            this.txtFolder.Size = new System.Drawing.Size(300, 23);
            this.txtFolder.TabIndex = 8;
            this.txtFolder.TextChanged += new System.EventHandler(this.Output_Changed);
            //
            // btnBrowse
            //
            this.btnBrowse.AutoSize = true;
            this.btnBrowse.MinimumSize = new System.Drawing.Size(36, 28);
            this.btnBrowse.Name = "btnBrowse";
            this.btnBrowse.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.btnBrowse.Size = new System.Drawing.Size(36, 28);
            this.btnBrowse.TabIndex = 9;
            this.btnBrowse.Text = "...";
            this.btnBrowse.UseVisualStyleBackColor = true;
            this.btnBrowse.Click += new System.EventHandler(this.btnBrowse_Click);
            //
            // lblPattern
            //
            this.lblPattern.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblPattern.AutoSize = true;
            this.lblPattern.Name = "lblPattern";
            this.lblPattern.TabIndex = 10;
            this.lblPattern.Text = "Mẫu tên tệp:";
            //
            // txtPattern
            //
            this.txtPattern.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtPattern.Name = "txtPattern";
            this.txtPattern.Size = new System.Drawing.Size(200, 23);
            this.txtPattern.TabIndex = 11;
            this.txtPattern.TextChanged += new System.EventHandler(this.Output_Changed);
            //
            // chkOpenFolder
            //
            this.chkOpenFolder.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.chkOpenFolder.AutoSize = true;
            this.chkOpenFolder.Name = "chkOpenFolder";
            this.chkOpenFolder.TabIndex = 12;
            this.chkOpenFolder.Text = "Mở thư mục sau khi in";
            this.chkOpenFolder.UseVisualStyleBackColor = true;
            this.chkOpenFolder.CheckedChanged += new System.EventHandler(this.Output_Changed);
            //
            // lblPreview
            //
            this.lblPreview.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblPreview.AutoSize = true;
            this.lblPreview.Name = "lblPreview";
            this.lblPreview.TabIndex = 13;
            this.lblPreview.Tag = "muted";
            this.lblPreview.Text = "Tệp:";
            //
            // layoutButtons
            //
            this.layoutButtons.AutoSize = true;
            this.layoutButtons.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.layoutButtons.ColumnCount = 3;
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.layoutButtons.Controls.Add(this.lblStatus, 0, 0);
            this.layoutButtons.Controls.Add(this.btnPlot, 1, 0);
            this.layoutButtons.Controls.Add(this.btnClose, 2, 0);
            this.layoutButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutButtons.Margin = new System.Windows.Forms.Padding(0, 8, 0, 0);
            this.layoutButtons.Name = "layoutButtons";
            this.layoutButtons.RowCount = 1;
            this.layoutButtons.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutButtons.TabIndex = 5;
            //
            // lblStatus
            //
            this.lblStatus.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblStatus.AutoEllipsis = true;
            this.lblStatus.Name = "lblStatus";
            this.lblStatus.Size = new System.Drawing.Size(500, 15);
            this.lblStatus.TabIndex = 0;
            this.lblStatus.Tag = "muted";
            //
            // btnPlot
            //
            this.btnPlot.AutoSize = true;
            this.btnPlot.MinimumSize = new System.Drawing.Size(110, 28);
            this.btnPlot.Name = "btnPlot";
            this.btnPlot.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.btnPlot.Size = new System.Drawing.Size(110, 28);
            this.btnPlot.TabIndex = 1;
            this.btnPlot.Tag = "primary";
            this.btnPlot.Text = "In PDF";
            this.btnPlot.UseVisualStyleBackColor = true;
            this.btnPlot.Click += new System.EventHandler(this.btnPlot_Click);
            //
            // btnClose
            //
            this.btnClose.AutoSize = true;
            this.btnClose.MinimumSize = new System.Drawing.Size(90, 28);
            this.btnClose.Name = "btnClose";
            this.btnClose.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.btnClose.Size = new System.Drawing.Size(90, 28);
            this.btnClose.TabIndex = 2;
            this.btnClose.Text = "Đóng";
            this.btnClose.UseVisualStyleBackColor = true;
            this.btnClose.Click += new System.EventHandler(this.btnClose_Click);
            //
            // PlotPdfForm
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.CancelButton = this.btnClose;
            this.ClientSize = new System.Drawing.Size(824, 661);
            this.Controls.Add(this.layoutRoot);
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(720, 560);
            this.Name = "PlotPdfForm";
            this.Text = "In PDF hàng loạt";
            this.layoutButtons.ResumeLayout(false);
            this.layoutButtons.PerformLayout();
            this.layoutOutput.ResumeLayout(false);
            this.layoutOutput.PerformLayout();
            this.grpOutput.ResumeLayout(false);
            this.grpOutput.PerformLayout();
            this.flowSide.ResumeLayout(false);
            this.flowSide.PerformLayout();
            this.layoutSheets.ResumeLayout(false);
            this.layoutSheets.PerformLayout();
            this.layoutSource.ResumeLayout(false);
            this.layoutSource.PerformLayout();
            this.grpSource.ResumeLayout(false);
            this.grpSource.PerformLayout();
            this.layoutRoot.ResumeLayout(false);
            this.layoutRoot.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel layoutRoot;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.GroupBox grpSource;
        private System.Windows.Forms.TableLayoutPanel layoutSource;
        private System.Windows.Forms.RadioButton rbLayouts;
        private System.Windows.Forms.RadioButton rbModel;
        private System.Windows.Forms.Label lblFrame;
        private System.Windows.Forms.TextBox txtFrameFilter;
        private System.Windows.Forms.Button btnPick;
        private System.Windows.Forms.Label lblOrder;
        private System.Windows.Forms.ComboBox cboOrder;
        private System.Windows.Forms.Button btnReload;
        private System.Windows.Forms.TableLayoutPanel layoutSheets;
        private System.Windows.Forms.ListView lvSheets;
        private System.Windows.Forms.ColumnHeader colNo;
        private System.Windows.Forms.ColumnHeader colName;
        private System.Windows.Forms.ColumnHeader colPaper;
        private System.Windows.Forms.ColumnHeader colNote;
        private System.Windows.Forms.FlowLayoutPanel flowSide;
        private System.Windows.Forms.Button btnUp;
        private System.Windows.Forms.Button btnDown;
        private System.Windows.Forms.Button btnAll;
        private System.Windows.Forms.Button btnNone;
        private System.Windows.Forms.Label lblCount;
        private System.Windows.Forms.GroupBox grpOutput;
        private System.Windows.Forms.TableLayoutPanel layoutOutput;
        private System.Windows.Forms.Label lblDevice;
        private System.Windows.Forms.ComboBox cboDevice;
        private System.Windows.Forms.Label lblStyle;
        private System.Windows.Forms.ComboBox cboStyle;
        private System.Windows.Forms.Label lblPaper;
        private System.Windows.Forms.ComboBox cboPaper;
        private System.Windows.Forms.CheckBox chkCombine;
        private System.Windows.Forms.Label lblFolder;
        private System.Windows.Forms.TextBox txtFolder;
        private System.Windows.Forms.Button btnBrowse;
        private System.Windows.Forms.Label lblPattern;
        private System.Windows.Forms.TextBox txtPattern;
        private System.Windows.Forms.CheckBox chkOpenFolder;
        private System.Windows.Forms.Label lblPreview;
        private System.Windows.Forms.TableLayoutPanel layoutButtons;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.Button btnPlot;
        private System.Windows.Forms.Button btnClose;
    }
}
