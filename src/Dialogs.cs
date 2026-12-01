using System;
using System.Drawing;
using System.Windows.Forms;

namespace ResolutionTray
{
    internal sealed class DialogButton
    {
        public readonly string Text;
        public readonly DialogResult Result;
        public readonly bool Primary;

        public DialogButton(string text, DialogResult result, bool primary)
        {
            Text = text; Result = result; Primary = primary;
        }
    }

    // Okno komunikatu / pytania w kolorach motywu; opcjonalnie z odliczaniem.
    internal sealed class ThemedDialog : Form
    {
        private readonly Label _countdown;
        private readonly string _countdownFormat;
        private readonly DialogResult _timeoutResult;
        private int _left;
        private Timer _timer;

        private ThemedDialog(string title, string message, string countdownFormat, int seconds, DialogResult timeoutResult, DialogButton[] buttons)
        {
            Palette p = Theme.Current;
            Text = "ResolutionTray";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = p.Surface;
            ForeColor = p.Text;
            Font = Theme.UiFont(9.75f);
            Padding = new Padding(Theme.S(24), Theme.S(20), Theme.S(24), Theme.S(20));
            Icon = TrayApp.LoadAppIcon(new Size(32, 32));

            int maxW = Theme.S(460);
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.AutoSize = true;
            layout.ColumnCount = 1;
            layout.BackColor = p.Surface;

            Label t = new Label();
            t.AutoSize = true;
            t.MaximumSize = new Size(maxW, 0);
            t.Font = Theme.SemiBold(13f);
            t.Text = title;
            t.Margin = new Padding(0, 0, 0, Theme.S(8));
            layout.Controls.Add(t);

            if (!string.IsNullOrEmpty(message))
            {
                Label m = new Label();
                m.AutoSize = true;
                m.MaximumSize = new Size(maxW, 0);
                m.ForeColor = p.TextMuted;
                m.Text = message;
                m.Margin = new Padding(0, 0, 0, Theme.S(8));
                layout.Controls.Add(m);
            }

            if (seconds > 0)
            {
                _countdownFormat = countdownFormat;
                _timeoutResult = timeoutResult;
                _left = seconds;
                _countdown = new Label();
                _countdown.AutoSize = true;
                _countdown.MaximumSize = new Size(maxW, 0);
                _countdown.Font = Theme.SemiBold(9.75f);
                _countdown.ForeColor = p.Warning;
                _countdown.Margin = new Padding(0, 0, 0, Theme.S(8));
                layout.Controls.Add(_countdown);
                UpdateCountdown();
            }

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.AutoSize = true;
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Dock = DockStyle.Fill;
            row.MinimumSize = new Size(Math.Min(maxW, Theme.S(360)), 0);
            row.Margin = new Padding(0, Theme.S(12), 0, 0);
            row.BackColor = p.Surface;
            // Pierwszy przycisk = główny, po prawej.
            foreach (DialogButton db in buttons)
            {
                FlatButton b = new FlatButton(db.Text, db.Primary);
                DialogResult result = db.Result;
                b.Margin = new Padding(Theme.S(8), 0, 0, 0);
                b.Click += delegate { DialogResult = result; Close(); };
                row.Controls.Add(b);
            }
            layout.Controls.Add(row);
            Controls.Add(layout);

            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = buttons.Length > 1 ? buttons[buttons.Length - 1].Result : buttons[0].Result; Close(); }
                else if (e.KeyCode == Keys.Enter) { DialogResult = buttons[0].Result; Close(); }
            };
        }

        private void UpdateCountdown()
        {
            if (_countdown != null) _countdown.Text = string.Format(_countdownFormat, _left);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            if (_countdown != null)
            {
                _timer = new Timer();
                _timer.Interval = 1000;
                _timer.Tick += delegate
                {
                    _left--;
                    if (_left <= 0)
                    {
                        _timer.Stop();
                        DialogResult = _timeoutResult;
                        Close();
                    }
                    else UpdateCountdown();
                };
                _timer.Start();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null) _timer.Dispose();
            base.Dispose(disposing);
        }

        public static DialogResult Ask(IWin32Window owner, string title, string message, params DialogButton[] buttons)
        {
            return ShowCore(owner, title, message, null, 0, DialogResult.None, buttons);
        }

        public static DialogResult AskWithCountdown(IWin32Window owner, string title, string message, string countdownFormat,
            int seconds, DialogResult timeoutResult, params DialogButton[] buttons)
        {
            return ShowCore(owner, title, message, countdownFormat, seconds, timeoutResult, buttons);
        }

        public static void Info(IWin32Window owner, string title, string message)
        {
            ShowCore(owner, title, message, null, 0, DialogResult.OK, new[] { new DialogButton("OK", DialogResult.OK, true) });
        }

        private static DialogResult ShowCore(IWin32Window owner, string title, string message, string countdownFormat,
            int seconds, DialogResult timeoutResult, DialogButton[] buttons)
        {
            using (ThemedDialog d = new ThemedDialog(title, message, countdownFormat, seconds, timeoutResult, buttons))
            {
                d.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                return owner != null ? d.ShowDialog(owner) : d.ShowDialog();
            }
        }
    }

    // Wspólna logika zmiany trybu (menu w trayu i okno główne).
    internal static class ModeChanger
    {
        private static bool _busy;

        // force: zastosuj ponownie nawet ten sam tryb (np. po zmianie sposobu skalowania).
        public static bool Change(IWin32Window owner, DisplayInfo display, int width, int height, int hz, bool force = false)
        {
            if (_busy || display == null) return false;
            string device = display.DeviceName;
            DisplayMode previous = display.Current;
            DisplayMode target = new DisplayMode(width, height, hz);
            bool gpu = AppSettings.GpuScaling;
            if (previous.SameAs(target) && !force) return false;

            _busy = true;
            try
            {
                // Zapis całej konfiguracji - pozwala dokładnie wrócić do poprzedniego stanu.
                DisplayConfigSnapshot snapshot = DisplayConfigSnapshot.Capture();
                int result = gpu
                    ? DisplayManager.ApplyScaled(device, display.Native, width, height, hz, AppSettings.ScalingMode, false)
                    : DisplayManager.Apply(device, target);
                if (result == NativeMethods.DISP_CHANGE_RESTART)
                {
                    ThemedDialog.Info(owner, L.T("Wymagany restart", "Restart required"), DisplayManager.ErrorText(result));
                    return false;
                }
                if (result != NativeMethods.DISP_CHANGE_SUCCESSFUL)
                {
                    ThemedDialog.Info(owner, L.T("Nie udało się zmienić trybu", "Could not change the mode"),
                        L.T("Nie udało się ustawić ", "Could not set ") + target.FullText + ".\n" + DisplayManager.ErrorText(result));
                    return false;
                }

                if (AppSettings.AskConfirmation)
                {
                    string info = L.T("Nowy tryb: ", "New mode: ") + target.FullText;
                    if (gpu && !target.SameResolution(display.Native))
                        info += L.T("\nMonitor dostaje natywny sygnał ", "\nThe monitor receives its native signal ") + display.Native.ResolutionText + " @ " + hz + L.T(" Hz, obraz skaluje karta graficzna.", " Hz; the graphics card scales the image.");
                    DialogResult answer = ThemedDialog.AskWithCountdown(owner,
                        L.T("Zachować te ustawienia ekranu?", "Keep these display settings?"),
                        info,
                        L.T("Poprzedni tryb ({0}) wróci za {1} s.", "The previous mode ({0}) will return in {1} s.").Replace("{0}", previous.FullText).Replace("{1}", "{0}"),
                        AppSettings.ConfirmSeconds, DialogResult.Cancel,
                        new DialogButton(L.T("Zachowaj", "Keep"), DialogResult.OK, true),
                        new DialogButton(L.T("Przywróć", "Revert"), DialogResult.Cancel, false));

                    if (answer != DialogResult.OK)
                    {
                        int back = snapshot != null ? snapshot.Restore() : DisplayManager.Apply(device, previous);
                        if (back != NativeMethods.DISP_CHANGE_SUCCESSFUL)
                            ThemedDialog.Info(owner, L.T("Nie udało się przywrócić trybu", "Could not restore the mode"), DisplayManager.ErrorText(back));
                        return false;
                    }
                }
                return true;
            }
            finally
            {
                _busy = false;
            }
        }

        // Nowy sposób skalowania: zapisz i od razu zastosuj na ekranach, które są skalowane przez GPU.
        public static void SetScaling(IWin32Window owner, uint mode)
        {
            AppSettings.ScalingMode = mode;
            if (!AppSettings.GpuScaling) return;
            foreach (DisplayInfo d in DisplayManager.GetDisplays())
            {
                if (d.IsGpuScaled) Change(owner, d, d.Current.Width, d.Current.Height, d.Current.Frequency, true);
            }
        }
    }
}
