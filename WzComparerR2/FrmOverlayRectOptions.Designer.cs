using DevComponents.DotNetBar;
using DevComponents.DotNetBar.Controls;

namespace WzComparerR2
{
    partial class FrmOverlayRectOptions // base code from FrmGifClipOptions
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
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
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            DevComponents.DotNetBar.SuperTooltipInfo superTooltipInfo2 = new DevComponents.DotNetBar.SuperTooltipInfo();
            DevComponents.DotNetBar.SuperTooltipInfo superTooltipInfo1 = new DevComponents.DotNetBar.SuperTooltipInfo();
            this.buttonOK = new DevComponents.DotNetBar.ButtonX();
            this.buttonCancel = new DevComponents.DotNetBar.ButtonX();
            this.buttonVertex = new DevComponents.DotNetBar.ButtonX();
            this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            this.labelX1 = new DevComponents.DotNetBar.LabelX();
            this.labelX3 = new DevComponents.DotNetBar.LabelX();
            this.labelX4 = new DevComponents.DotNetBar.LabelX();
            this.labelX8 = new DevComponents.DotNetBar.LabelX();
            this.labelX13 = new DevComponents.DotNetBar.LabelX();
            this.labelX14 = new DevComponents.DotNetBar.LabelX();
            this.txtLeft = new DevComponents.Editors.IntegerInput();
            this.txtRight = new DevComponents.Editors.IntegerInput();
            this.txtTop = new DevComponents.Editors.IntegerInput();
            this.txtBottom = new DevComponents.Editors.IntegerInput();
            this.txtRadius = new DevComponents.Editors.IntegerInput();
            this.chkAutoArea = new DevComponents.DotNetBar.Controls.CheckBoxX();
            this.chkIsCircle = new DevComponents.DotNetBar.Controls.CheckBoxX();
            this.chkIsPolygon = new DevComponents.DotNetBar.Controls.CheckBoxX();
            this.superTooltip1 = new DevComponents.DotNetBar.SuperTooltip();
            this.tableLayoutPanel2 = new System.Windows.Forms.TableLayoutPanel();
            this.tableLayoutPanel1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.txtLeft)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtRight)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtTop)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtBottom)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtRadius)).BeginInit();
            this.tableLayoutPanel2.SuspendLayout();
            this.SuspendLayout();
            // 
            // buttonOK
            // 
            this.buttonOK.AccessibleRole = System.Windows.Forms.AccessibleRole.PushButton;
            this.buttonOK.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.buttonOK.ColorTable = DevComponents.DotNetBar.eButtonColor.OrangeWithBackground;
            this.buttonOK.DialogResult = System.Windows.Forms.DialogResult.OK;
            this.buttonOK.Location = new System.Drawing.Point(74, 3);
            this.buttonOK.Margin = new System.Windows.Forms.Padding(35, 3, 4, 3);
            this.buttonOK.Name = "buttonOK";
            this.buttonOK.Size = new System.Drawing.Size(88, 23);
            this.buttonOK.Style = DevComponents.DotNetBar.eDotNetBarStyle.StyleManagerControlled;
            this.buttonOK.Symbol = "";
            this.buttonOK.SymbolSize = 1F;
            this.buttonOK.TabIndex = 20;
            this.buttonOK.Text = "OK";
            // 
            // buttonCancel
            // 
            this.buttonCancel.AccessibleRole = System.Windows.Forms.AccessibleRole.PushButton;
            this.buttonCancel.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.buttonCancel.ColorTable = DevComponents.DotNetBar.eButtonColor.OrangeWithBackground;
            this.buttonCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.buttonCancel.Location = new System.Drawing.Point(248, 3);
            this.buttonCancel.Margin = new System.Windows.Forms.Padding(4, 3, 35, 3);
            this.buttonCancel.Name = "buttonCancel";
            this.buttonCancel.Size = new System.Drawing.Size(88, 23);
            this.buttonCancel.Style = DevComponents.DotNetBar.eDotNetBarStyle.StyleManagerControlled;
            this.buttonCancel.TabIndex = 22;
            this.buttonCancel.Text = "Cancel";
            // 
            // buttonVertex
            // 
            this.buttonVertex.AccessibleRole = System.Windows.Forms.AccessibleRole.PushButton;
            this.buttonVertex.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.buttonVertex.ColorTable = DevComponents.DotNetBar.eButtonColor.OrangeWithBackground;
            this.buttonVertex.Enabled = false;
            this.buttonVertex.Location = new System.Drawing.Point(321, 107);
            this.buttonVertex.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.buttonVertex.Name = "buttonVertex";
            this.buttonVertex.Size = new System.Drawing.Size(80, 19);
            this.buttonVertex.Style = DevComponents.DotNetBar.eDotNetBarStyle.StyleManagerControlled;
            this.buttonVertex.TabIndex = 5;
            this.buttonVertex.Text = "정점 추가";
            // 
            // tableLayoutPanel1
            // 
            this.tableLayoutPanel1.ColumnCount = 4;
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 70F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 30F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.Controls.Add(this.labelX1, 0, 0);
            this.tableLayoutPanel1.Controls.Add(this.labelX3, 1, 0);
            this.tableLayoutPanel1.Controls.Add(this.labelX4, 1, 1);
            this.tableLayoutPanel1.Controls.Add(this.labelX8, 1, 2);
            this.tableLayoutPanel1.Controls.Add(this.labelX13, 1, 3);
            this.tableLayoutPanel1.Controls.Add(this.labelX14, 2, 3);
            this.tableLayoutPanel1.Controls.Add(this.txtLeft, 2, 0);
            this.tableLayoutPanel1.Controls.Add(this.txtRight, 2, 1);
            this.tableLayoutPanel1.Controls.Add(this.txtTop, 3, 0);
            this.tableLayoutPanel1.Controls.Add(this.txtBottom, 3, 1);
            this.tableLayoutPanel1.Controls.Add(this.txtRadius, 2, 2);
            this.tableLayoutPanel1.Controls.Add(this.chkAutoArea, 0, 1);
            this.tableLayoutPanel1.Controls.Add(this.chkIsCircle, 0, 2);
            this.tableLayoutPanel1.Controls.Add(this.chkIsPolygon, 0, 3);
            this.tableLayoutPanel1.Controls.Add(this.buttonVertex, 3, 3);
            this.tableLayoutPanel1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tableLayoutPanel1.Location = new System.Drawing.Point(9, 8);
            this.tableLayoutPanel1.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.tableLayoutPanel1.Name = "tableLayoutPanel1";
            this.tableLayoutPanel1.RowCount = 4;
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.Size = new System.Drawing.Size(410, 134);
            this.tableLayoutPanel1.TabIndex = 11;
            // 
            // labelX1
            // 
            this.labelX1.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.labelX1.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.labelX1.Location = new System.Drawing.Point(4, 3);
            this.labelX1.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.labelX1.Name = "labelX1";
            this.labelX1.Size = new System.Drawing.Size(62, 27);
            this.labelX1.TabIndex = 11;
            this.labelX1.Text = "설정";
            // 
            // labelX3
            // 
            this.labelX3.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.labelX3.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.labelX3.Location = new System.Drawing.Point(74, 3);
            this.labelX3.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.labelX3.Name = "labelX3";
            this.labelX3.Size = new System.Drawing.Size(137, 27);
            this.labelX3.TabIndex = 11;
            this.labelX3.Text = "LT";
            // 
            // labelX4
            // 
            this.labelX4.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.labelX4.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.labelX4.Location = new System.Drawing.Point(74, 36);
            this.labelX4.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.labelX4.Name = "labelX4";
            this.labelX4.Size = new System.Drawing.Size(137, 27);
            this.labelX4.TabIndex = 11;
            this.labelX4.Text = "RB";
            // 
            // labelX8
            // 
            this.labelX8.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.labelX8.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.labelX8.Location = new System.Drawing.Point(74, 69);
            this.labelX8.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.labelX8.Name = "labelX8";
            this.labelX8.Size = new System.Drawing.Size(137, 27);
            this.labelX8.TabIndex = 11;
            this.labelX8.Text = "반지름";
            // 
            // labelX13
            // 
            this.labelX13.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.labelX13.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.labelX13.Location = new System.Drawing.Point(74, 102);
            this.labelX13.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.labelX13.Name = "labelX13";
            this.labelX13.Size = new System.Drawing.Size(137, 29);
            this.labelX13.TabIndex = 0;
            this.labelX13.Text = "정점 개수";
            // 
            // labelX14
            // 
            this.labelX14.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.labelX14.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.labelX14.Location = new System.Drawing.Point(219, 102);
            this.labelX14.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.labelX14.Name = "labelX14";
            this.labelX14.Size = new System.Drawing.Size(89, 29);
            this.labelX14.TabIndex = 0;
            this.labelX14.Text = "0";
            // 
            // txtLeft
            // 
            this.txtLeft.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.txtLeft.BackgroundStyle.Class = "DateTimeInputBackground";
            this.txtLeft.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.txtLeft.ButtonFreeText.Shortcut = DevComponents.DotNetBar.eShortcut.F2;
            this.txtLeft.ForeColor = System.Drawing.SystemColors.ControlText;
            this.txtLeft.Location = new System.Drawing.Point(219, 3);
            this.txtLeft.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.txtLeft.MaxValue = 16384;
            this.txtLeft.MinValue = -16384;
            this.txtLeft.Name = "txtLeft";
            this.txtLeft.ShowUpDown = true;
            this.txtLeft.Size = new System.Drawing.Size(89, 21);
            this.txtLeft.TabIndex = 0;
            // 
            // txtRight
            // 
            this.txtRight.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.txtRight.BackgroundStyle.Class = "DateTimeInputBackground";
            this.txtRight.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.txtRight.ButtonFreeText.Shortcut = DevComponents.DotNetBar.eShortcut.F2;
            this.txtRight.ForeColor = System.Drawing.SystemColors.ControlText;
            this.txtRight.Location = new System.Drawing.Point(219, 36);
            this.txtRight.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.txtRight.MaxValue = 16384;
            this.txtRight.MinValue = -16384;
            this.txtRight.Name = "txtRight";
            this.txtRight.ShowUpDown = true;
            this.txtRight.Size = new System.Drawing.Size(89, 21);
            this.txtRight.TabIndex = 2;
            // 
            // txtTop
            // 
            this.txtTop.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.txtTop.BackgroundStyle.Class = "DateTimeInputBackground";
            this.txtTop.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.txtTop.ButtonFreeText.Shortcut = DevComponents.DotNetBar.eShortcut.F2;
            this.txtTop.ForeColor = System.Drawing.SystemColors.ControlText;
            this.txtTop.Location = new System.Drawing.Point(316, 3);
            this.txtTop.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.txtTop.MaxValue = 16384;
            this.txtTop.MinValue = -16384;
            this.txtTop.Name = "txtTop";
            this.txtTop.ShowUpDown = true;
            this.txtTop.Size = new System.Drawing.Size(90, 21);
            this.txtTop.TabIndex = 1;
            // 
            // txtBottom
            // 
            this.txtBottom.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.txtBottom.BackgroundStyle.Class = "DateTimeInputBackground";
            this.txtBottom.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.txtBottom.ButtonFreeText.Shortcut = DevComponents.DotNetBar.eShortcut.F2;
            this.txtBottom.ForeColor = System.Drawing.SystemColors.ControlText;
            this.txtBottom.Location = new System.Drawing.Point(316, 36);
            this.txtBottom.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.txtBottom.MaxValue = 16384;
            this.txtBottom.MinValue = -16384;
            this.txtBottom.Name = "txtBottom";
            this.txtBottom.ShowUpDown = true;
            this.txtBottom.Size = new System.Drawing.Size(90, 21);
            this.txtBottom.TabIndex = 3;
            // 
            // txtRadius
            // 
            this.txtRadius.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            // 
            // 
            // 
            this.txtRadius.BackgroundStyle.Class = "DateTimeInputBackground";
            this.txtRadius.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.txtRadius.ButtonFreeText.Shortcut = DevComponents.DotNetBar.eShortcut.F2;
            this.tableLayoutPanel1.SetColumnSpan(this.txtRadius, 2);
            this.txtRadius.Enabled = false;
            this.txtRadius.ForeColor = System.Drawing.SystemColors.ControlText;
            this.txtRadius.Location = new System.Drawing.Point(219, 69);
            this.txtRadius.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.txtRadius.MaxValue = 8192;
            this.txtRadius.MinValue = 0;
            this.txtRadius.Name = "txtRadius";
            this.txtRadius.ShowUpDown = true;
            this.txtRadius.Size = new System.Drawing.Size(187, 21);
            this.txtRadius.TabIndex = 4;
            // 
            // chkAutoArea
            // 
            // 
            // 
            // 
            this.chkAutoArea.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.chkAutoArea.Location = new System.Drawing.Point(3, 36);
            this.chkAutoArea.Name = "chkAutoArea";
            this.chkAutoArea.Size = new System.Drawing.Size(57, 17);
            this.chkAutoArea.Style = DevComponents.DotNetBar.eDotNetBarStyle.StyleManagerControlled;
            superTooltipInfo2.BodyText = "현재 선택된 노드에서 하위 프레임들의 LT, RB를 찾아서 그립니다.";
            superTooltipInfo2.Color = DevComponents.DotNetBar.eTooltipColor.System;
            superTooltipInfo2.FooterVisible = false;
            this.superTooltip1.SetSuperTooltip(this.chkAutoArea, superTooltipInfo2);
            this.chkAutoArea.TabIndex = 18;
            this.chkAutoArea.Text = "자동";
            // 
            // chkIsCircle
            // 
            // 
            // 
            // 
            this.chkIsCircle.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.chkIsCircle.Location = new System.Drawing.Point(3, 69);
            this.chkIsCircle.Name = "chkIsCircle";
            this.chkIsCircle.Size = new System.Drawing.Size(57, 17);
            this.chkIsCircle.Style = DevComponents.DotNetBar.eDotNetBarStyle.StyleManagerControlled;
            this.chkIsCircle.TabIndex = 19;
            this.chkIsCircle.Text = "원";
            // 
            // chkIsPolygon
            // 
            // 
            // 
            // 
            this.chkIsPolygon.BackgroundStyle.CornerType = DevComponents.DotNetBar.eCornerType.Square;
            this.chkIsPolygon.Location = new System.Drawing.Point(3, 102);
            this.chkIsPolygon.Name = "chkIsPolygon";
            this.chkIsPolygon.Size = new System.Drawing.Size(64, 17);
            this.chkIsPolygon.Style = DevComponents.DotNetBar.eDotNetBarStyle.StyleManagerControlled;
            this.chkIsPolygon.TabIndex = 20;
            this.chkIsPolygon.Text = "다각형";
            // 
            // superTooltip1
            // 
            this.superTooltip1.DefaultTooltipSettings = superTooltipInfo1;
            // 
            // tableLayoutPanel2
            // 
            this.tableLayoutPanel2.ColumnCount = 2;
            this.tableLayoutPanel2.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.tableLayoutPanel2.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.tableLayoutPanel2.Controls.Add(this.buttonCancel, 1, 0);
            this.tableLayoutPanel2.Controls.Add(this.buttonOK, 0, 0);
            this.tableLayoutPanel2.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.tableLayoutPanel2.Location = new System.Drawing.Point(9, 142);
            this.tableLayoutPanel2.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.tableLayoutPanel2.Name = "tableLayoutPanel2";
            this.tableLayoutPanel2.RowCount = 1;
            this.tableLayoutPanel2.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 30F));
            this.tableLayoutPanel2.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tableLayoutPanel2.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 30F));
            this.tableLayoutPanel2.Size = new System.Drawing.Size(410, 30);
            this.tableLayoutPanel2.TabIndex = 11;
            // 
            // FrmOverlayRectOptions
            // 
            this.AcceptButton = this.buttonOK;
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.CancelButton = this.buttonCancel;
            this.ClientSize = new System.Drawing.Size(428, 180);
            this.Controls.Add(this.tableLayoutPanel1);
            this.Controls.Add(this.tableLayoutPanel2);
            this.DoubleBuffered = true;
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "FrmOverlayRectOptions";
            this.Padding = new System.Windows.Forms.Padding(9, 8, 9, 8);
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "범위 레이어 추가";
            this.tableLayoutPanel1.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.txtLeft)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtRight)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtTop)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtBottom)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtRadius)).EndInit();
            this.tableLayoutPanel2.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion

        private DevComponents.DotNetBar.ButtonX buttonOK;
        private DevComponents.DotNetBar.ButtonX buttonCancel;
        private DevComponents.DotNetBar.ButtonX buttonVertex;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel2;
        private DevComponents.Editors.IntegerInput txtLeft;
        private DevComponents.Editors.IntegerInput txtRight;
        private DevComponents.Editors.IntegerInput txtTop;
        private DevComponents.Editors.IntegerInput txtBottom;
        private DevComponents.Editors.IntegerInput txtRadius;
        private DevComponents.DotNetBar.LabelX labelX1;
        private DevComponents.DotNetBar.LabelX labelX3;
        private DevComponents.DotNetBar.LabelX labelX4;
        private DevComponents.DotNetBar.LabelX labelX8;
        private DevComponents.DotNetBar.LabelX labelX13;
        private DevComponents.DotNetBar.LabelX labelX14;
        private DevComponents.DotNetBar.Controls.CheckBoxX chkAutoArea;
        private DevComponents.DotNetBar.Controls.CheckBoxX chkIsCircle;
        private DevComponents.DotNetBar.Controls.CheckBoxX chkIsPolygon;
        private DevComponents.DotNetBar.SuperTooltip superTooltip1;
    }
}