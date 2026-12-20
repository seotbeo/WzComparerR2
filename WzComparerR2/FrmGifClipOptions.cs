using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using DevComponents.Editors;
using WzComparerR2.Controls;

namespace WzComparerR2
{
    public partial class FrmGifClipOptions : DevComponents.DotNetBar.Office2007Form
    {
        public FrmGifClipOptions()
        {
#if NET6_0_OR_GREATER
            // https://learn.microsoft.com/en-us/dotnet/core/compatibility/fx-core#controldefaultfont-changed-to-segoe-ui-9pt
            this.Font = new Font("굴림", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(129)));
#endif
            InitializeComponent();
            this.buttonCancel.Click += (sender, e) => this.Close();
        }

        public AnimationClipOptions ClipOptions
        {
            get { return this.CollectControlValues(false); }
            set { this.ApplyControlValues(value, false); }
        }

        public AnimationClipOptions ClipOptionsNew
        {
            get { return this.CollectControlValues(true); }
            set { this.ApplyControlValues(value, true); }
        }

        private bool isUpdating;
        public event EventHandler OptionsChanged;

        public void SetOptions(AnimationClipOptions defaults, AnimationClipOptions options)
        {
            this.LockEvent(() =>
            {
                if (defaults != null)
                {
                    this.ApplyControlValues(defaults, false);
                    this.onUpdateDuration(false);
                    this.onUpdateSizeAndScale(false, isBoundChanging: true);
                }
                this.ApplyControlValues(options, true);
                this.onUpdateDuration(true);
                this.onUpdateSizeAndScale(true, isBoundChanging: true);
            });
        }

        private void PublishOptions()
        {
            if (this.isUpdating)
            {
                return;
            }
            var options = this.ClipOptionsNew;
            bool valid = options.StartTime >= 0 && options.StopTime > options.StartTime
                && options.Left.HasValue && options.Top.HasValue && options.Right > options.Left && options.Bottom > options.Top
                && options.OutputWidth > 0 && options.OutputHeight > 0 && options.OutputWidth <= 16384 && options.OutputHeight <= 16384
                && (!options.OutputScale.HasValue || options.OutputScale > 0);
            if (options.OutputScale is int scale && options.Left.HasValue && options.Right.HasValue && options.Top.HasValue && options.Bottom.HasValue)
            {
                valid &= (options.Right.Value - (double)options.Left.Value) * scale / 100 <= 16384
                    && (options.Bottom.Value - (double)options.Top.Value) * scale / 100 <= 16384;
            }
            if (valid)
            {
                this.OptionsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private IntegerInput[] GetInputGroup(bool isNew)
        {
            return isNew
               ? new[] { this.txtStartTimeNew, this.txtStopTimeNew, this.txtClipLeftNew, this.txtClipTopNew, this.txtClipRightNew, this.txtClipBottomNew, this.txtWidthNew, this.txtHeightNew, this.txtScaleNew }
               : new[] { this.txtStartTime, this.txtStopTime, this.txtClipLeft, this.txtClipTop, this.txtClipRight, this.txtClipBottom, this.txtWidth, this.txtHeight, this.txtScale };
        }

        private void ApplyControlValues(AnimationClipOptions value, bool isNew)
        {
            var controls = GetInputGroup(isNew);

            if (value != null)
            {
                controls[0].ValueObject = value.StartTime;
                controls[1].ValueObject = value.StopTime;
                controls[2].ValueObject = value.Left;
                controls[3].ValueObject = value.Top;
                controls[4].ValueObject = value.Right;
                controls[5].ValueObject = value.Bottom;
                controls[6].ValueObject = value.OutputWidth;
                controls[7].ValueObject = value.OutputHeight;
                controls[8].ValueObject = value.OutputScale;
            }
            else
            {
                foreach (var txt in controls)
                {
                    txt.ValueObject = null;
                }
            }
        }

        private AnimationClipOptions CollectControlValues(bool isNew)
        {
            var controls = GetInputGroup(isNew);

            return new AnimationClipOptions()
            {
                StartTime = controls[0].ValueObject as int?,
                StopTime = controls[1].ValueObject as int?,
                Left = controls[2].ValueObject as int?,
                Top = controls[3].ValueObject as int?,
                Right = controls[4].ValueObject as int?,
                Bottom = controls[5].ValueObject as int?,
                OutputWidth = controls[6].ValueObject as int?,
                OutputHeight = controls[7].ValueObject as int?,
                OutputScale = controls[8].ValueObject as int?,
            };
        }

        private void LockEvent(Action action)
        {
            if (this.isUpdating)
            {
                return;
            }
            this.isUpdating = true;
            try
            {
                action?.Invoke();
            }
            finally
            {
                this.isUpdating = false;
            }
        }

        private void txtTime_ValueObjectChanged(object sender, EventArgs e)
        {
            LockEvent(()=>this.onUpdateDuration(false));
        }

        private void txtTimeNew_ValueObjectChanged(object sender, EventArgs e)
        {
            LockEvent(() => this.onUpdateDuration(true));
            this.PublishOptions();
        }

        private void txtBound_ValueObjectChanged(object sender, EventArgs e)
        {
            LockEvent(() => this.onUpdateSizeAndScale(false, isBoundChanging: true));
        }

        private void txtBoundNew_ValueObjectChanged(object sender, EventArgs e)
        {
            LockEvent(() => this.onUpdateSizeAndScale(true, isBoundChanging: true));
            this.PublishOptions();
        }

        private void txtSize_ValueObjectChanged(object sender, EventArgs e)
        {
            LockEvent(() => this.onUpdateSizeAndScale(false, isOutSizeChanging: true));
        }

        private void txtSizeNew_ValueObjectChanged(object sender, EventArgs e)
        {
            LockEvent(() => this.onUpdateSizeAndScale(true, isOutSizeChanging: true));
            this.PublishOptions();
        }

        private void txtScaleNew_ValueObjectChanged(object sender, EventArgs e)
        {
            LockEvent(() => this.onUpdateSizeAndScale(true, isScaleChanging: true));
            this.PublishOptions();
        }

        private void onUpdateDuration(bool isNew)
        {
            var controls = GetInputGroup(isNew);
            var lbl = isNew ? this.lblDurationNew : this.lblDuration;
            int? duration = (controls[1].ValueObject as int?) - (controls[0].ValueObject as int?);
            lbl.Text = $"{duration?.ToString() ?? "-"} ms";
        }

        private void onUpdateSizeAndScale(bool isNew, bool isBoundChanging = false, bool isOutSizeChanging = false, bool isScaleChanging = false)
        {
            var controls = GetInputGroup(isNew);

            int? width = (controls[4].ValueObject as int?) - (controls[2].ValueObject as int?);
            int? height = (controls[5].ValueObject as int?) - (controls[3].ValueObject as int?);
            var lblSize = isNew ? this.lblClipSizeNew : this.lblClipSize;
            var txtScale = isNew ? this.txtScaleNew : this.txtScale;

            if (isBoundChanging)
            {
                lblSize.Text = $"{width?.ToString() ?? "?"}x{height?.ToString() ?? "?"}";
                isScaleChanging = isNew && txtScale.ValueObject is int;
            }

            if (isOutSizeChanging && isNew)
            {
                txtScale.ValueObject = null;
            }

            if (isScaleChanging && width > 0 && height > 0 && txtScale.ValueObject is int scale && scale > 0)
            {
                double scaledWidth = Math.Round(width.Value * scale / 100.0);
                double scaledHeight = Math.Round(height.Value * scale / 100.0);
                if (scaledWidth <= controls[6].MaxValue && scaledHeight <= controls[7].MaxValue)
                {
                    controls[6].ValueObject = Math.Max(1, (int)scaledWidth);
                    controls[7].ValueObject = Math.Max(1, (int)scaledHeight);
                }
            }
        }
    }
}
