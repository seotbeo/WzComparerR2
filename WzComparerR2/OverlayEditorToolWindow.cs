using System;
using System.Drawing;
using System.Windows.Forms;
using WzComparerR2.Config;

namespace WzComparerR2
{
    internal sealed class OverlayEditorToolWindow : Form
    {
        public OverlayEditorToolWindow(Form mainForm, Control dockHost, OverlayEditorControl editor)
        {
            this.mainForm = mainForm;
            this.dockHost = dockHost;
            this.editor = editor;
            this.Owner = mainForm;
            this.Text = "애니메이션 중첩";
            this.FormBorderStyle = FormBorderStyle.SizableToolWindow;
            this.ControlBox = false;
            this.ShowInTaskbar = false;
            this.MinimizeBox = false;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.Manual;
            this.MinimumSize = new Size(280, 400);
            this.editor.PinToggleRequested += this.OnPinToggleRequested;
            this.editor.OverlayStateChanged += this.OnVisibilityStateChanged;
            this.mainForm.VisibleChanged += this.OnVisibilityStateChanged;
            this.mainForm.Resize += this.OnVisibilityStateChanged;
        }

        private readonly Form mainForm;
        private readonly Control dockHost;
        private readonly OverlayEditorControl editor;
        private DockStyle dockedStyle;
        private int dockedWidth;
        private int dockedChildIndex;
        private Rectangle detachedBounds;
        private int pendingSplitterPosition = OverlayEditorControl.DefaultSplitterPosition;
        private Point pendingLocation;
        private int pendingHeight;
        private bool pendingDetached;
        private bool isUpdatingLayout;
        private bool isDisposingWindow;

        public bool IsDetached { get; private set; }

        public void LoadLayout(UIStateConfig config)
        {
            int position = config.OverlaySplitterPosition?.Value ?? 0;
            int x = config.OverlayWindowX?.Value ?? 0;
            int y = config.OverlayWindowY?.Value ?? 0;
            int height = config.OverlayWindowHeight?.Value ?? 0;
            bool detached = config.OverlayPanelDetached?.Value ?? true;
            this.pendingSplitterPosition = position > 0 ? Math.Max(OverlayEditorControl.MinimumPanelHeight, position) : OverlayEditorControl.DefaultSplitterPosition;
            this.pendingLocation = new Point(x, y);
            this.pendingHeight = height > 0 ? Math.Max(this.MinimumSize.Height, height) : 0;
            this.pendingDetached = detached;
        }

        public void RestoreLayout()
        {
            this.editor.SplitterPosition = this.pendingSplitterPosition;
            if (this.pendingHeight > 0)
            {
                int width = this.SizeFromClientSize(new Size(Math.Max(300, this.editor.Width), 480)).Width;
                this.detachedBounds = this.ClampToWorkingArea(new Rectangle(this.pendingLocation, new Size(width, this.pendingHeight)));
            }
            if (this.pendingDetached)
            {
                this.DetachEditor();
            }
        }

        public void SaveLayout(UIStateConfig config)
        {
            config.OverlayPanelDetached = this.IsDetached;
            this.CaptureDetachedBounds();
            config.OverlaySplitterPosition = this.editor.SplitterPosition;
            config.OverlayWindowX = this.detachedBounds.X;
            config.OverlayWindowY = this.detachedBounds.Y;
            config.OverlayWindowHeight = this.detachedBounds.Height;
        }

        private void SetDetachedAndSave(bool detached)
        {
            bool wasDetached = this.IsDetached;
            if (detached)
            {
                this.DetachEditor();
            }
            else
            {
                this.DockEditor();
            }
            if (this.IsDetached != wasDetached)
            {
                this.SaveLayout(UIStateConfig.Default);
                ConfigManager.Save();
            }
        }

        private void DetachEditor()
        {
            if (this.IsDetached || this.isUpdatingLayout || this.isDisposingWindow || this.editor.IsDisposed || this.mainForm.IsDisposed || this.mainForm.Disposing)
            {
                return;
            }

            this.isUpdatingLayout = true;
            this.dockHost.SuspendLayout();
            this.SuspendLayout();
            try
            {
                this.dockedStyle = this.editor.Dock;
                this.dockedWidth = this.editor.Width;
                this.dockedChildIndex = this.dockHost.Controls.GetChildIndex(this.editor);
                this.Font = this.editor.Font;
                if (this.detachedBounds.IsEmpty)
                {
                    this.ClientSize = new Size(Math.Max(300, this.editor.Width), Math.Max(480, this.editor.Height));
                    this.detachedBounds = new Rectangle(this.editor.PointToScreen(Point.Empty), this.Size);
                }
                this.Bounds = this.ClampToWorkingArea(this.detachedBounds);
                this.dockHost.Controls.Remove(this.editor);
                this.editor.Dock = DockStyle.Fill;
                this.Controls.Add(this.editor);
                this.IsDetached = true;
                this.editor.SetPinButtonStyle(false);
            }
            finally
            {
                this.ResumeLayout(true);
                this.dockHost.ResumeLayout(true);
                this.isUpdatingLayout = false;
            }
            this.UpdateWindowVisibility();
        }

        private void DockEditor()
        {
            if (!this.IsDetached || this.isUpdatingLayout || this.editor.IsDisposed || this.dockHost.IsDisposed)
            {
                return;
            }

            this.isUpdatingLayout = true;
            this.CaptureDetachedBounds();
            this.dockHost.SuspendLayout();
            this.SuspendLayout();
            try
            {
                this.Hide();
                this.Controls.Remove(this.editor);
                this.editor.Dock = this.dockedStyle;
                this.editor.Width = this.dockedWidth;
                this.dockHost.Controls.Add(this.editor);
                this.dockHost.Controls.SetChildIndex(this.editor, Math.Min(this.dockedChildIndex, this.dockHost.Controls.Count - 1));
                this.IsDetached = false;
                this.editor.SetPinButtonStyle(true);
            }
            finally
            {
                this.ResumeLayout(true);
                this.dockHost.ResumeLayout(true);
                this.isUpdatingLayout = false;
            }
        }

        private void UpdateWindowVisibility()
        {
            if (this.isUpdatingLayout || this.isDisposingWindow || this.IsDisposed || !this.IsDetached)
            {
                return;
            }

            bool show = this.editor.IsOverlayActive && this.mainForm.Visible && this.mainForm.WindowState != FormWindowState.Minimized;
            if (show && !this.Visible)
            {
                var bounds = this.ClampToWorkingArea(this.detachedBounds);
                this.isUpdatingLayout = true;
                try
                {
                    this.Bounds = bounds;
                    this.Show();
                    this.Bounds = this.ClampToWorkingArea(bounds);
                }
                finally
                {
                    this.isUpdatingLayout = false;
                }
                this.CaptureDetachedBounds();
            }
            else if (!show && this.Visible)
            {
                this.CaptureDetachedBounds();
                this.Hide();
            }
        }

        private Rectangle ClampToWorkingArea(Rectangle bounds)
        {
            var area = Screen.FromRectangle(bounds).WorkingArea;
            int width = Math.Min(area.Width, Math.Max(this.MinimumSize.Width, bounds.Width));
            int height = Math.Min(area.Height, Math.Max(this.MinimumSize.Height, bounds.Height));
            return new Rectangle(Math.Max(area.Left, Math.Min(bounds.Left, area.Right - width)),
                Math.Max(area.Top, Math.Min(bounds.Top, area.Bottom - height)), width, height);
        }

        private void CaptureDetachedBounds()
        {
            if (this.IsDetached && this.Visible && this.WindowState == FormWindowState.Normal && !this.Bounds.IsEmpty)
            {
                this.detachedBounds = this.Bounds;
            }
        }

        private void OnPinToggleRequested(object sender, EventArgs e)
        {
            this.SetDetachedAndSave(!this.IsDetached);
        }

        private void OnVisibilityStateChanged(object sender, EventArgs e) => this.UpdateWindowVisibility();

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (!this.isUpdatingLayout)
            {
                this.CaptureDetachedBounds();
            }
        }

        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            this.CaptureDetachedBounds();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel)
            {
                return;
            }
            if (e.CloseReason == CloseReason.UserClosing && !this.isDisposingWindow)
            {
                e.Cancel = true;
                this.SetDetachedAndSave(false);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !this.isDisposingWindow)
            {
                this.isDisposingWindow = true;
                this.editor.PinToggleRequested -= this.OnPinToggleRequested;
                this.editor.OverlayStateChanged -= this.OnVisibilityStateChanged;
                this.mainForm.VisibleChanged -= this.OnVisibilityStateChanged;
                this.mainForm.Resize -= this.OnVisibilityStateChanged;
                this.DockEditor();
            }
            base.Dispose(disposing);
        }
    }
}
