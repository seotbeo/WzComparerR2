using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WzComparerR2.Config;

namespace WzComparerR2
{
    internal sealed class OverlaySettingsControl : ScrollableControl
    {
        public OverlaySettingsControl()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            this.BackColor = Color.Transparent;
            this.AutoScroll = true;
            this.TabStop = true;
            this.Dock = DockStyle.Fill;

            this.mainPanel = new BufferedTableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                Padding = new Padding(2)
            };
            this.mainPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            this.Controls.Add(this.mainPanel);

            this.MouseDown += this.FocusBackground;
            this.mainPanel.MouseDown += this.FocusBackground;
        }

        private readonly TableLayoutPanel mainPanel;

        // 카테고리 순서 지정
        private static readonly string[] Categories = { "레이어", "범위", "시간", "프레임", "위치/변환", "색상/투명도", "이동", "회전", "크기" };
        // 기본으로 접을 카테고리
        private readonly HashSet<string> collapsedCategories = new HashSet<string> { "이동", "회전", "크기" };
        // key 속성 / value 에디터
        private readonly Dictionary<string, Control> editors = new Dictionary<string, Control>();

        private OverlayLayerSettings selected;

        // 갱신 최적화
        private string propertyNames;
        private Dictionary<string, object> lastBoundValues = new Dictionary<string, object>();

        private bool updating;


        public event PropertyChangedEventHandler ValuesChanged;
        public OverlayLayerSettings SelectedSettings => this.selected;

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
                return parameters;
            }
        }

        public void Bind(OverlayLayerSettings value)
        {
            var properties = value?.GetProperties().Cast<PropertyDescriptor>().ToArray() ?? new PropertyDescriptor[0];
            string newPropertyNames = string.Join("|", properties.Select(property => property.Name));
            bool sameLayer = this.selected?.Layer == value?.Layer;
            bool rebuild = this.propertyNames != newPropertyNames;
            var values = properties.ToDictionary(property => property.Name, property => property.GetValue(value));
            if (sameLayer && !rebuild && values.Count == this.lastBoundValues.Count
                && values.All(entry => this.lastBoundValues.TryGetValue(entry.Key, out object previous) && Equals(previous, entry.Value)))
            {
                this.selected = value;
                return;
            }

            Point scroll = new Point(-this.AutoScrollPosition.X, -this.AutoScrollPosition.Y);
            using var redraw = new RedrawScope(this);
            this.SuspendLayout();
            this.mainPanel.SuspendLayout();
            this.selected = value;
            this.updating = true;
            try
            {
                if (rebuild)
                {
                    foreach (Control child in this.mainPanel.Controls.Cast<Control>().ToArray())
                    {
                        child.Dispose();
                    }
                    this.mainPanel.Controls.Clear();
                    this.mainPanel.RowStyles.Clear();
                    this.mainPanel.RowCount = 0;
                    this.editors.Clear();
                    foreach (string category in Categories)
                    {
                        var entries = properties.Where(property => property.Category == category).ToArray();
                        if (entries.Length == 0)
                        {
                            continue;
                        }
                        var group = this.CreateCategory(category, entries);
                        this.mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                        this.mainPanel.Controls.Add(group, 0, this.mainPanel.RowCount++);
                    }
                }
                this.UpdateEditors(properties, values, sameLayer);
                this.propertyNames = newPropertyNames;
                this.lastBoundValues = values;
            }
            finally
            {
                this.mainPanel.ResumeLayout(true);
                this.ResumeLayout(true);
                if (-this.AutoScrollPosition.X != scroll.X || -this.AutoScrollPosition.Y != scroll.Y)
                {
                    this.AutoScrollPosition = scroll;
                }
                this.updating = false;
            }
        }

        private Control CreateCategory(string category, PropertyDescriptor[] entries)
        {
            var group = new BufferedTableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(4)
            };
            group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            group.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            group.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            group.MouseDown += this.FocusBackground;

            var header = new Button
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                MinimumSize = new Size(0, 24),
                TextAlign = ContentAlignment.MiddleLeft,
                FlatStyle = FlatStyle.Flat,
                Margin = Padding.Empty,
                BackColor = Color.Transparent,
                UseVisualStyleBackColor = false
            };
            header.FlatAppearance.BorderSize = 0;

            var propertyPanel = new BufferedTableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2
            };
            propertyPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            propertyPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            propertyPanel.MouseDown += this.FocusBackground;

            foreach (var property in entries)
            {
                var label = new Label
                {
                    Text = property.DisplayName,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoSize = false,
                    BackColor = Color.Transparent
                };
                label.MouseDown += this.FocusBackground;

                Control editor = this.CreateEditor(property);
                editor.Dock = DockStyle.Fill;
                editor.Margin = new Padding(2);

                int row = propertyPanel.RowCount++;
                propertyPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
                propertyPanel.Controls.Add(label, 0, row);
                propertyPanel.Controls.Add(editor, 1, row);
                this.editors.Add(property.Name, editor);
            }

            bool collapsed = this.collapsedCategories.Contains(category);
            ApplyCategoryState(group, header, propertyPanel, category, collapsed);

            header.Click += (sender, e) =>
            {
                if (propertyPanel.ContainsFocus)
                {
                    header.Focus();
                }
                using var categoryRedraw = new RedrawScope(this);
                this.SuspendLayout();
                this.mainPanel.SuspendLayout();
                group.SuspendLayout();
                try
                {
                    collapsed = !collapsed;
                    if (collapsed)
                    {
                        this.collapsedCategories.Add(category);
                    }
                    else
                    {
                        this.collapsedCategories.Remove(category);
                    }
                    ApplyCategoryState(group, header, propertyPanel, category, collapsed);
                }
                finally
                {
                    group.ResumeLayout(true);
                    this.mainPanel.ResumeLayout(true);
                    this.ResumeLayout(true);
                }
                int maximum = Math.Max(0, this.mainPanel.Bottom + this.VerticalScroll.Value - this.ClientSize.Height);
                this.AutoScrollPosition = new Point(0, Math.Min(this.VerticalScroll.Value, maximum));
            };

            group.Controls.Add(header, 0, 0);
            group.Controls.Add(propertyPanel, 0, 1);
            return group;
        }

        private static void ApplyCategoryState(TableLayoutPanel group, Button header, Control content, string category, bool collapsed)
        {
            header.Text = (collapsed ? "○ " : "● ") + category;
            content.Visible = !collapsed;
            group.RowStyles[1].SizeType = collapsed ? SizeType.Absolute : SizeType.AutoSize;
            group.RowStyles[1].Height = 0;
        }

        private Control CreateEditor(PropertyDescriptor property)
        {
            if (property.PropertyType == typeof(int))
            {
                var number = new OverlayNumericInput();
                number.ValueChanged += (sender, e) => this.Commit(property.Name, (int)number.Value);
                return number;
            }

            if (property.PropertyType == typeof(bool))
            {
                var check = new CheckBox();
                check.CheckedChanged += (sender, e) => this.Commit(property.Name, check.Checked);
                return check;
            }

            if (property.PropertyType == typeof(Color))
            {
                var button = new Button { UseVisualStyleBackColor = false };
                button.Click += (sender, e) =>
                {
                    var customColors = ImageHandlerConfig.Default.OverlayCustomColors;
                    using (var dialog = new OverlayColorDialog
                    {
                        Color = (Color)property.GetValue(this.selected),
                        FullOpen = true,
                        CustomColors = customColors.Take(16).ToArray()
                    })
                    {
                        dialog.CustomColorsChanged += (dialogSender, dialogEvent) =>
                        {
                            if (!customColors.SequenceEqual(dialog.CustomColors))
                            {
                                customColors.Clear();
                                foreach (int color in dialog.CustomColors)
                                {
                                    customColors.Add(color);
                                }
                                ConfigManager.Save();
                            }
                        };
                        var result = dialog.ShowDialog(this);
                        if (result == DialogResult.OK)
                        {
                            this.Commit(property.Name, dialog.Color);
                        }
                    }
                };
                return button;
            }

            if (property.Converter.GetStandardValuesSupported(new OverlaySettingsContext(this.selected, property)))
            {
                var combo = new OverlayComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                combo.SelectedIndexChanged += (sender, e) => this.Commit(property.Name, combo.SelectedItem);
                return combo;
            }

            var text = new TextBox();
            text.TextChanged += (sender, e) => this.Commit(property.Name, text.Text);
            return text;
        }

        private void UpdateEditors(PropertyDescriptor[] properties, Dictionary<string, object> values, bool sameLayer)
        {
            foreach (var property in properties)
            {
                var editor = this.editors[property.Name];
                object current = values[property.Name];

                bool enabled = editor is TextBox || !property.IsReadOnly;
                if (editor.Enabled != enabled)
                {
                    editor.Enabled = enabled;
                }

                if (editor is OverlayNumericInput number)
                {
                    number.BindValue(Convert.ToDecimal(current), this.selected.GetNumberRule(property.Name), sameLayer);
                }
                else if (editor is CheckBox check)
                {
                    check.Checked = (bool)current;
                }
                else if (editor is ComboBox combo)
                {
                    var choices = property.Converter.GetStandardValues(new OverlaySettingsContext(this.selected, property))?.Cast<object>().ToArray() ?? new object[0];
                    if (!combo.Items.Cast<object>().SequenceEqual(choices))
                    {
                        combo.BeginUpdate();
                        try
                        {
                            combo.Items.Clear();
                            combo.Items.AddRange(choices);
                        }
                        finally
                        {
                            combo.EndUpdate();
                        }
                    }
                    if (!Equals(combo.SelectedItem, current))
                    {
                        combo.SelectedItem = current;
                    }
                }
                else if (editor is Button color && current is Color tint)
                {
                    if (color.BackColor != tint)
                    {
                        color.BackColor = tint;
                    }
                    if (color.Text != tint.Name)
                    {
                        color.Text = tint.Name;
                    }
                    Color foreground = tint.GetBrightness() < 0.5f ? Color.White : Color.Black;
                    if (color.ForeColor != foreground)
                    {
                        color.ForeColor = foreground;
                    }
                }
                else if (editor is TextBox text)
                {
                    if (text.ReadOnly != property.IsReadOnly)
                    {
                        text.ReadOnly = property.IsReadOnly;
                    }
                    if (text.Text != Convert.ToString(current))
                    {
                        text.Text = Convert.ToString(current);
                    }
                }
            }
        }

        private void Commit(string name, object value)
        {
            if (this.updating || this.selected == null)
            {
                return;
            }

            var property = this.selected.GetProperties()[name];
            if (property == null || property.IsReadOnly || Equals(property.GetValue(this.selected), value))
            {
                return;
            }
            property.SetValue(this.selected, value);

            if (this.selected.Layer.IsHitbox)
            {
                if (name == nameof(OverlayLayerSettings.Tint))
                {
                    ImageHandlerConfig.Default.OverlayRectColor = this.selected.Tint;
                }
                else if (name == nameof(OverlayLayerSettings.Alpha))
                {
                    ImageHandlerConfig.Default.OverlayRectAlpha = this.selected.Alpha;
                }
            }

            if (name == nameof(OverlayLayerSettings.Start) || name == nameof(OverlayLayerSettings.Duration)
                || name == nameof(OverlayLayerSettings.End) || name == nameof(OverlayLayerSettings.FirstFrame)
                || name == nameof(OverlayLayerSettings.LastFrame) || name == nameof(OverlayLayerSettings.Animation))
            {
                int length = this.selected.Layer.PlaybackLength;
                this.selected.Layer.Options.AlphaStart = Math.Min(this.selected.Layer.Options.AlphaStart, length);
                this.selected.Layer.Options.AlphaEnd = Math.Min(this.selected.Layer.Options.AlphaEnd, length);
            }

            if (name == nameof(OverlayLayerSettings.Gradation) && this.selected.Layer.Options.AlphaGradation)
            {
                this.selected.Layer.Options.AlphaEnd = this.selected.Layer.PlaybackLength;
            }
            if (name == nameof(OverlayLayerSettings.ScaleGradation) && this.selected.Layer.Options.ScaleGradation)
            {
                this.selected.Layer.Options.ScaleEndTime = this.selected.Layer.PlaybackLength;
            }

            this.ValuesChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private static void ScrollFromEditor(Control editor, MouseEventArgs e)
        {
            if (e is HandledMouseEventArgs handled)
            {
                handled.Handled = true;
            }
            for (Control parent = editor.Parent; parent != null; parent = parent.Parent)
            {
                if (parent is OverlaySettingsControl settings)
                {
                    Point location = settings.PointToClient(editor.PointToScreen(e.Location));
                    settings.OnMouseWheel(new HandledMouseEventArgs(e.Button, e.Clicks, location.X, location.Y, e.Delta));
                    return;
                }
            }
        }

        private void FocusBackground(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                this.Focus();
            }
        }

        private sealed class BufferedTableLayoutPanel : TableLayoutPanel
        {
            public BufferedTableLayoutPanel()
            {
                this.DoubleBuffered = true;
                this.SetStyle(ControlStyles.SupportsTransparentBackColor, true);
                this.BackColor = Color.Transparent;
            }
        }

        private sealed class OverlayComboBox : ComboBox
        {
            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if (this.ContainsFocus)
                {
                    base.OnMouseWheel(e);
                }
                else
                {
                    ScrollFromEditor(this, e);
                }
            }
        }

        private sealed class OverlaySettingsContext : ITypeDescriptorContext
        {
            public OverlaySettingsContext(object instance, PropertyDescriptor property)
            {
                this.Instance = instance;
                this.PropertyDescriptor = property;
            }

            public IContainer Container => null;
            public object Instance { get; }
            public PropertyDescriptor PropertyDescriptor { get; }
            public object GetService(Type serviceType) => null;
            public bool OnComponentChanging() => true;
            public void OnComponentChanged() { }
        }

        private sealed class OverlayNumericInput : NumericUpDown
        {
            private bool isUpdatingValue;
            private bool selectAllOnMouseUp;
            private int wheelDelta;
            private string acceptedText = "0";

            public OverlayNumericInput()
            {
                this.DecimalPlaces = 0;
                this.ThousandsSeparator = false;
                this.InterceptArrowKeys = true;
                foreach (var edit in this.Controls.OfType<TextBox>())
                {
                    edit.Enter += this.OnEditEnter;
                    this.MouseUp += (sender, e) => this.OnEditMouseUp(edit, e);
                    edit.KeyPress += this.OnEditKeyPress;
                    edit.KeyDown += this.OnEditKeyDown;
                    edit.TextChanged += this.OnEditTextChanged;
                }
            }

            public void BindValue(decimal value, OverlayNumberRule rule, bool sameLayer)
            {
                bool wasUpdatingValue = this.isUpdatingValue;
                bool userEdit = this.UserEdit;
                this.UserEdit = false;
                this.isUpdatingValue = true;
                try
                {
                    decimal next = Math.Max(rule.Minimum, Math.Min(rule.Maximum, value));
                    bool preserveText = sameLayer && this.ContainsFocus
                        && this.Value == next
                        && this.Minimum == rule.Minimum && this.Maximum == rule.Maximum;
                    if (this.Minimum != rule.Minimum || this.Maximum != rule.Maximum)
                    {
                        this.Minimum = Math.Min(this.Minimum, rule.Minimum);
                        this.Maximum = Math.Max(this.Maximum, rule.Maximum);
                        this.Value = next;
                        this.Minimum = rule.Minimum;
                        this.Maximum = rule.Maximum;
                    }
                    else if (this.Value != next)
                    {
                        this.Value = next;
                    }
                    this.Increment = rule.Increment;
                    if (preserveText)
                    {
                        this.UserEdit = userEdit;
                    }
                    else
                    {
                        this.SetDisplayText();
                    }
                }
                finally
                {
                    this.isUpdatingValue = wasUpdatingValue;
                }
            }

            private void OnEditEnter(object sender, EventArgs e)
            {
                if (!this.selectAllOnMouseUp)
                {
                    ((TextBox)sender).SelectAll();
                }
            }

            private void OnEditMouseUp(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left || !this.selectAllOnMouseUp)
                {
                    return;
                }
                this.selectAllOnMouseUp = false;
                var edit = (TextBox)sender;
                edit.BeginInvoke(new Action(() =>
                {
                    if (!edit.IsDisposed && edit.Focused)
                    {
                        edit.SelectAll();
                    }
                }));
            }

            private void OnEditKeyPress(object sender, KeyPressEventArgs e)
            {
                if (!char.IsControl(e.KeyChar) && (e.KeyChar < '0' || e.KeyChar > '9') && e.KeyChar != '-')
                {
                    e.Handled = true;
                }
            }

            private void OnEditKeyDown(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    this.ValidateEditText();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            }

            private void OnEditTextChanged(object sender, EventArgs e)
            {
                if (this.isUpdatingValue)
                {
                    return;
                }

                var edit = (TextBox)sender;
                string text = edit.Text;
                if (text.Length == 0 || text == "-")
                {
                    this.acceptedText = text;
                    return;
                }

                this.isUpdatingValue = true;
                try
                {
                    if (TryNumber(text, out decimal number))
                    {
                        this.acceptedText = text;
                        if (number >= this.Minimum && number <= this.Maximum)
                        {
                            this.UserEdit = false;
                            this.Value = number;
                        }
                    }
                    else
                    {
                        int caret = edit.SelectionStart;
                        edit.Text = this.acceptedText;
                        edit.SelectionStart = Math.Min(caret, edit.TextLength);
                    }
                }
                finally
                {
                    this.isUpdatingValue = false;
                }
            }

            private static bool TryNumber(string text, out decimal number)
            {
                number = 0;
                int firstDigit = text.StartsWith("-", StringComparison.Ordinal) ? 1 : 0;
                if (text.Length <= firstDigit || !text.Skip(firstDigit).All(character => character >= '0' && character <= '9'))
                {
                    return false;
                }
                if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number))
                {
                    number = firstDigit == 1 ? decimal.MinValue : decimal.MaxValue;
                }
                return true;
            }

            private void SetDisplayText()
            {
                this.UserEdit = false;
                this.Text = this.Value.ToString("F0", CultureInfo.CurrentCulture);
                this.acceptedText = this.Text;
            }

            public override void UpButton()
            {
                this.ValidateEditText();
                base.UpButton();
            }

            public override void DownButton()
            {
                this.ValidateEditText();
                base.DownButton();
            }

            protected override void OnEnter(EventArgs e)
            {
                this.selectAllOnMouseUp = (MouseButtons & MouseButtons.Left) != 0;
                base.OnEnter(e);
            }

            protected override void OnLeave(EventArgs e)
            {
                this.wheelDelta = 0;
                this.selectAllOnMouseUp = false;
                this.ValidateEditText();
                base.OnLeave(e);
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if (!this.ContainsFocus)
                {
                    this.wheelDelta = 0;
                    OverlaySettingsControl.ScrollFromEditor(this, e);
                    return;
                }
                if (e is HandledMouseEventArgs handled)
                {
                    if (handled.Handled)
                    {
                        return;
                    }
                    handled.Handled = true;
                }
                if ((ModifierKeys & (Keys.Shift | Keys.Alt)) != 0 || MouseButtons != MouseButtons.None)
                {
                    return;
                }
                this.wheelDelta += e.Delta;
                while (this.wheelDelta >= 120)
                {
                    this.wheelDelta -= 120;
                    this.UpButton();
                }
                while (this.wheelDelta <= -120)
                {
                    this.wheelDelta += 120;
                    this.DownButton();
                }
            }

            protected override void ValidateEditText()
            {
                if (this.isUpdatingValue)
                {
                    return;
                }

                this.isUpdatingValue = true;
                try
                {
                    this.UserEdit = false;
                    decimal number = this.Value;
                    if (this.Text.Length == 0)
                    {
                        number = 0;
                    }
                    else if (TryNumber(this.Text, out decimal parsed))
                    {
                        number = parsed;
                    }
                    this.Value = Math.Max(this.Minimum, Math.Min(this.Maximum, number));
                    this.SetDisplayText();
                }
                finally
                {
                    this.isUpdatingValue = false;
                }
            }
        }

        private sealed class OverlayColorDialog : ColorDialog
        {
            private const int WmInitDialog = 0x0110;
            private const int WmCommand = 0x0111;
            private const int WmDestroy = 0x0002;
            private const int ColorAdd = 712;

            private IntPtr customColorsPointer;
            private bool customColorsAdded;

            public event EventHandler CustomColorsChanged;

            protected override IntPtr HookProc(IntPtr hWnd, int msg, IntPtr wparam, IntPtr lparam)
            {
                if (msg == WmInitDialog && lparam != IntPtr.Zero)
                {
                    var options = Marshal.PtrToStructure<ChooseColor>(lparam);
                    this.customColorsPointer = options.CustomColors;
                    SetDlgItemText(hWnd, ColorAdd, "선택한 칸에 사용자 지정 색 저장(&A)");
                }
                else if (msg == WmCommand && (wparam.ToInt64() & 0xffff) == ColorAdd
                    && ((wparam.ToInt64() >> 16) & 0xffff) == 0)
                {
                    this.customColorsAdded = true;
                }
                else if (msg == WmDestroy && this.customColorsPointer != IntPtr.Zero)
                {
                    this.ReadCustomColors();
                    this.customColorsPointer = IntPtr.Zero;
                    if (this.customColorsAdded)
                    {
                        this.CustomColorsChanged?.Invoke(this, EventArgs.Empty);
                    }
                }
                return base.HookProc(hWnd, msg, wparam, lparam);
            }

            private void ReadCustomColors()
            {
                var colors = new int[16];
                Marshal.Copy(this.customColorsPointer, colors, 0, colors.Length);
                this.CustomColors = colors;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct ChooseColor
            {
                public int Size;
                public IntPtr Owner;
                public IntPtr Instance;
                public int Result;
                public IntPtr CustomColors;
                public int Flags;
                public IntPtr CustomData;
                public IntPtr Hook;
                public IntPtr TemplateName;
            }

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool SetDlgItemText(IntPtr hWnd, int controlId, string text);
        }

        private sealed class RedrawScope : IDisposable
        {
            private const int WM_SETREDRAW = 0x000B;
            private readonly Control root;
            private readonly List<Tuple<Control, IntPtr>> controls = new List<Tuple<Control, IntPtr>>();

            public RedrawScope(Control root)
            {
                this.root = root;
                this.Collect(root);
                for (int index = this.controls.Count - 1; index >= 0; index--)
                {
                    SendMessage(this.controls[index].Item2, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
                }
            }

            private void Collect(Control control)
            {
                if (control.IsHandleCreated && control.Visible)
                {
                    this.controls.Add(Tuple.Create(control, control.Handle));
                }
                foreach (Control child in control.Controls)
                {
                    this.Collect(child);
                }
            }

            public void Dispose()
            {
                for (int index = this.controls.Count - 1; index >= 0; index--)
                {
                    var entry = this.controls[index];
                    if (!entry.Item1.IsDisposed && entry.Item1.IsHandleCreated && entry.Item1.Handle == entry.Item2)
                    {
                        SendMessage(entry.Item2, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
                    }
                }
                if (!this.root.IsDisposed && this.root.IsHandleCreated && this.controls.Count > 0)
                {
                    RedrawWindow(this.root.Handle, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0004 | 0x0080 | 0x0400);
                }
            }

            [DllImport("user32.dll")]
            private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool RedrawWindow(IntPtr window, IntPtr updateRectangle, IntPtr updateRegion, uint flags);
        }
    }
}
