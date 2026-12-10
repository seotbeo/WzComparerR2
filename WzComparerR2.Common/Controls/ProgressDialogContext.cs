using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

namespace WzComparerR2.Controls
{
    public interface IProgressDialogContext
    {
        string Message { get; set; }
        string FullMessage { get; set; }
        int Progress { get; set; }
        int ProgressMin { get; set; }
        int ProgressMax { get; set; }
    }

    internal class ProgressDialogContext : IProgressDialogContext
    {
        internal ProgressDialogContext(
            string text,
            string caption,
            bool closeOnComplete,
            bool closeOnError,
            Func<ProgressDialogContext, CancellationToken, Task> factory)
        {
            this.dialog = new FrmProgressDialog();
            if (caption != null)
            {
                this.dialog.Text = caption;
            }
            if (text != null)
            {
                this.dialog.Message = text;
            }
            this.cancellationTokenSource = new CancellationTokenSource();
            this.closeOnComplete = closeOnComplete;
            this.closeOnError = closeOnError;
            this.factory = factory;
        }

        public string Message
        {
            get { return this.dialog.Message; }
            set { this.dialog.Message = value; }
        }

        public string FullMessage
        {
            get { return this.dialog.FullMessage; }
            set { this.dialog.FullMessage = value; }
        }

        public int Progress
        {
            get { return this.dialog.Progress; }
            set { this.dialog.Progress = value; }
        }

        public int ProgressMin
        {
            get { return this.dialog.ProgressMin; }
            set { this.dialog.ProgressMin = value; }
        }

        public int ProgressMax
        {
            get { return this.dialog.ProgressMax; }
            set { this.dialog.ProgressMax = value; }
        }

        private readonly FrmProgressDialog dialog;
        private readonly CancellationTokenSource cancellationTokenSource;
        private readonly bool closeOnComplete;
        private readonly bool closeOnError;
        private readonly Func<ProgressDialogContext, CancellationToken, Task> factory;

        private DialogResult dialogResult;
        private bool running;
        private bool closeRequested;

        internal DialogResult ShowDialog(IWin32Window owner)
        {
            this.dialog.Load += Dialog_Load;
            this.dialog.FormClosing += Dialog_FormClosing;
            this.dialogResult = DialogResult.None;
            try
            {
                this.dialog.ShowDialog(owner);
                return this.dialogResult;
            }
            finally
            {
                this.dialog.Load -= Dialog_Load;
                this.dialog.FormClosing -= Dialog_FormClosing;
                this.dialog.Dispose();
                this.cancellationTokenSource.Dispose();
            }
        }

        private async void Dialog_Load(object sender, EventArgs e)
        {
            bool failed = false;
            this.running = true;
            try
            {
                if (this.factory != null)
                {
                    await this.factory(this, this.cancellationTokenSource.Token);
                }
                this.dialogResult = this.cancellationTokenSource.IsCancellationRequested ? DialogResult.Cancel : DialogResult.OK;
            }
            catch (OperationCanceledException) when (this.cancellationTokenSource.IsCancellationRequested)
            {
                this.dialogResult = DialogResult.Cancel;
            }
            catch
            {
                failed = true;
                this.dialogResult = DialogResult.Cancel;
            }
            finally
            {
                this.running = false;
            }

            if (this.closeRequested || this.cancellationTokenSource.IsCancellationRequested
                || (failed ? this.closeOnError : this.closeOnComplete))
            {
                this.dialog.Close();
            }
        }

        private void Dialog_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (this.running)
            {
                e.Cancel = true;
                this.closeRequested = true;
                this.dialog.Message = "취소 중...";
                this.OnCancel();
            }
            else if (this.dialogResult == DialogResult.None)
            {
                this.dialogResult = DialogResult.Cancel;
            }
        }

        private void OnCancel()
        {
            this.dialogResult = DialogResult.Cancel;
            if (!this.cancellationTokenSource.IsCancellationRequested)
            {
                this.cancellationTokenSource.Cancel();
            }
        }
    }
}
