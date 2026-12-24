#nullable disable

namespace YFaster.UI.Cad
{
    partial class CadSettingsForm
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
            this.lblPath = new System.Windows.Forms.Label();
            this.propertyGrid = new System.Windows.Forms.PropertyGrid();
            this.layoutButtons = new System.Windows.Forms.TableLayoutPanel();
            this.btnDefault = new System.Windows.Forms.Button();
            this.btnSave = new System.Windows.Forms.Button();
            this.btnCancel = new System.Windows.Forms.Button();
            this.layoutRoot.SuspendLayout();
            this.layoutButtons.SuspendLayout();
            this.SuspendLayout();
            //
            // layoutRoot
            //
            this.layoutRoot.ColumnCount = 1;
            this.layoutRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.Controls.Add(this.lblTitle, 0, 0);
            this.layoutRoot.Controls.Add(this.lblPath, 0, 1);
            this.layoutRoot.Controls.Add(this.propertyGrid, 0, 2);
            this.layoutRoot.Controls.Add(this.layoutButtons, 0, 3);
            this.layoutRoot.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutRoot.Location = new System.Drawing.Point(0, 0);
            this.layoutRoot.Name = "layoutRoot";
            this.layoutRoot.Padding = new System.Windows.Forms.Padding(12);
            this.layoutRoot.RowCount = 4;
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutRoot.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutRoot.Size = new System.Drawing.Size(564, 521);
            this.layoutRoot.TabIndex = 0;
            //
            // lblTitle
            //
            this.lblTitle.AutoSize = true;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblTitle.Margin = new System.Windows.Forms.Padding(3, 0, 3, 2);
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.TabIndex = 0;
            this.lblTitle.Text = "Cài đặt khối CAD";
            //
            // lblPath
            //
            this.lblPath.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.lblPath.AutoEllipsis = true;
            this.lblPath.Margin = new System.Windows.Forms.Padding(3, 0, 3, 8);
            this.lblPath.Name = "lblPath";
            this.lblPath.Size = new System.Drawing.Size(534, 15);
            this.lblPath.TabIndex = 1;
            this.lblPath.Tag = "muted";
            this.lblPath.Text = "Tệp:";
            //
            // propertyGrid
            //
            this.propertyGrid.Dock = System.Windows.Forms.DockStyle.Fill;
            this.propertyGrid.HelpVisible = true;
            this.propertyGrid.Name = "propertyGrid";
            this.propertyGrid.PropertySort = System.Windows.Forms.PropertySort.Categorized;
            this.propertyGrid.TabIndex = 2;
            this.propertyGrid.ToolbarVisible = false;
            //
            // layoutButtons
            //
            this.layoutButtons.AutoSize = true;
            this.layoutButtons.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.layoutButtons.ColumnCount = 4;
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.layoutButtons.Controls.Add(this.btnDefault, 0, 0);
            this.layoutButtons.Controls.Add(this.btnSave, 2, 0);
            this.layoutButtons.Controls.Add(this.btnCancel, 3, 0);
            this.layoutButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.layoutButtons.Margin = new System.Windows.Forms.Padding(0, 8, 0, 0);
            this.layoutButtons.Name = "layoutButtons";
            this.layoutButtons.RowCount = 1;
            this.layoutButtons.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.layoutButtons.TabIndex = 3;
            //
            // btnDefault
            //
            this.btnDefault.AutoSize = true;
            this.btnDefault.MinimumSize = new System.Drawing.Size(90, 30);
            this.btnDefault.Name = "btnDefault";
            this.btnDefault.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnDefault.TabIndex = 0;
            this.btnDefault.Text = "Mặc định";
            this.btnDefault.UseVisualStyleBackColor = true;
            this.btnDefault.Click += new System.EventHandler(this.btnDefault_Click);
            //
            // btnSave
            //
            this.btnSave.AutoSize = true;
            this.btnSave.MinimumSize = new System.Drawing.Size(90, 30);
            this.btnSave.Name = "btnSave";
            this.btnSave.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnSave.TabIndex = 1;
            this.btnSave.Tag = "primary";
            this.btnSave.Text = "Lưu";
            this.btnSave.UseVisualStyleBackColor = true;
            this.btnSave.Click += new System.EventHandler(this.btnSave_Click);
            //
            // btnCancel
            //
            this.btnCancel.AutoSize = true;
            this.btnCancel.MinimumSize = new System.Drawing.Size(90, 30);
            this.btnCancel.Name = "btnCancel";
            this.btnCancel.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btnCancel.TabIndex = 2;
            this.btnCancel.Text = "Hủy";
            this.btnCancel.UseVisualStyleBackColor = true;
            this.btnCancel.Click += new System.EventHandler(this.btnCancel_Click);
            //
            // CadSettingsForm
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.CancelButton = this.btnCancel;
            this.ClientSize = new System.Drawing.Size(564, 521);
            this.Controls.Add(this.layoutRoot);
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(460, 420);
            this.Name = "CadSettingsForm";
            this.Text = "Cài đặt YFaster — khối CAD";
            this.layoutRoot.ResumeLayout(false);
            this.layoutRoot.PerformLayout();
            this.layoutButtons.ResumeLayout(false);
            this.layoutButtons.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel layoutRoot;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblPath;
        private System.Windows.Forms.PropertyGrid propertyGrid;
        private System.Windows.Forms.TableLayoutPanel layoutButtons;
        private System.Windows.Forms.Button btnDefault;
        private System.Windows.Forms.Button btnSave;
        private System.Windows.Forms.Button btnCancel;
    }
}
