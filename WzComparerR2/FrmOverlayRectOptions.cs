using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.Xna.Framework;
using WzComparerR2.Controls;
using DevComponents.DotNetBar.Controls;

namespace WzComparerR2
{
    public partial class FrmOverlayRectOptions : DevComponents.DotNetBar.Office2007Form
    {
        public FrmOverlayRectOptions(bool enableAutoArea)
        {
            InitializeComponent();
#if NET6_0_OR_GREATER
            // https://learn.microsoft.com/en-us/dotnet/core/compatibility/fx-core#controldefaultfont-changed-to-segoe-ui-9pt
            this.Font = new System.Drawing.Font("굴림", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(129)));
#endif
            this.txtLeft.Value = 0;
            this.txtRight.Value = 0;
            this.txtTop.Value = 0;
            this.txtBottom.Value = 0;
            this.txtRadius.Value = 0;
            this.chkAutoArea.CheckedChanged += ChkAutoArea_CheckedChanged;
            this.chkIsCircle.CheckedChanged += this.ChkIsCircle_CheckedChanged;
            this.chkIsPolygon.CheckedChanged += this.ChkIsPolygon_CheckedChanged;
            this.buttonVertex.Click += ButtonVertex_Click;

            if (!enableAutoArea)
            {
                this.chkAutoArea.Checked = false;
                this.chkAutoArea.Enabled = false;
            }

            this.Vertices = new List<Point>();
        }

        public List<Point> Vertices { get; set; }

        public OverlayOptions GetValues()
        {
            OverlayShapeType shapeType = this.chkIsPolygon.Checked ? OverlayShapeType.Polygon : (this.chkIsCircle.Checked ? OverlayShapeType.Circle : OverlayShapeType.Rectangle);

            var ret = new OverlayOptions()
            {
                RectAutoArea = this.chkAutoArea.Checked,
                RectLT = new Point(this.txtLeft.ValueObject as int? ?? 0, this.txtTop.ValueObject as int? ?? 0),
                RectRB = new Point(this.txtRight.ValueObject as int? ?? 0, this.txtBottom.ValueObject as int? ?? 0),
                ShapeType = shapeType,
                RectRadius = this.txtRadius.ValueObject as int? ?? 0,
                Vertices = this.Vertices,
            };

            return ret;
        }

        private void ChkAutoArea_CheckedChanged(object sender, EventArgs e)
        {
            if ((sender as CheckBoxX).Checked)
            {
                this.chkIsCircle.Checked = false;
                this.chkIsPolygon.Checked = false;
                this.txtRight.Enabled = false;
                this.txtBottom.Enabled = false;
                this.chkIsCircle.Enabled = false;
                this.chkIsPolygon.Enabled = false;
                this.labelX3.Text = "X,Y 위치";
            }
            else
            {
                this.txtRight.Enabled = true;
                this.txtBottom.Enabled = true;
                this.chkIsCircle.Enabled = true;
                this.chkIsPolygon.Enabled = true;
                this.labelX3.Text = "LT";
            }
        }

        private void ChkIsCircle_CheckedChanged(object sender, System.EventArgs e)
        {
            if ((sender as CheckBoxX).Checked)
            {
                this.chkIsPolygon.Checked = false;
                this.txtRadius.Enabled = true;
                this.txtRight.Enabled = false;
                this.txtBottom.Enabled = false;
                this.buttonVertex.Enabled = false;
                this.labelX3.Text = "X,Y 위치";
            }
            else if (!this.chkIsPolygon.Checked)
            {
                this.txtRadius.Enabled = false;
                this.txtRight.Enabled = true;
                this.txtBottom.Enabled = true;
                this.labelX3.Text = "LT";
            }
        }

        private void ChkIsPolygon_CheckedChanged(object sender, System.EventArgs e)
        {
            if ((sender as CheckBoxX).Checked)
            {
                this.chkIsCircle.Checked = false;
                this.txtRadius.Enabled = false;
                this.txtRight.Enabled = false;
                this.txtBottom.Enabled = false;
                this.buttonVertex.Enabled = true;
                this.labelX3.Text = "X,Y 위치";
            }
            else if (!this.chkIsCircle.Checked)
            {
                this.txtRadius.Enabled = false;
                this.txtRight.Enabled = true;
                this.txtBottom.Enabled = true;
                this.buttonVertex.Enabled = false;
                this.labelX3.Text = "LT";
            }
        }

        private void ButtonVertex_Click(object sender, EventArgs e)
        {
            var frmOverlayPolygonOptions = new FrmOverlayPolygonOptions(new List<Point>(this.Vertices));

            if (frmOverlayPolygonOptions.ShowDialog() == DialogResult.OK)
            {
                this.Vertices = frmOverlayPolygonOptions.Vertices;
                this.labelX14.Text = $"{this.Vertices.Count}";
            }
        }
    }
}