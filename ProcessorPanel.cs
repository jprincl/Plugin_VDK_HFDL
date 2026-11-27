using SDRSharp.Common;
using SDRSharp.PanView;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace SDRSharp.HFDL
{
    public partial class ProcessorPanel : UserControl
    {
        private const int NoInputTimeout = 1000; // ms without a buffer from the host

        private HFDLProcessor _processor;
        private ISharpControl _control;
        private MessageLog _messageLog;
        private MessagesPanel _messagesPanel;
        private Bitmap _messagesIcon;
        private Bitmap _messagesDarkIcon;

        public ProcessorPanel(HFDLProcessor processor, ISharpControl control, MessageLog messageLog, MessagesPanel messagesPanel)
        {
            _processor = processor;
            _control = control;
            _messageLog = messageLog;
            _messagesPanel = messagesPanel;

            InitializeComponent();

            this.AutoSize = true;
            this.Dock = DockStyle.Top;

            _messagesIcon = IconLoader.Load("messages.png");
            _messagesDarkIcon = IconLoader.Load("messages_dark.png");
            toolTip.SetToolTip(messagesCheckBox, "Show / hide the HFDL messages window");

            enableCheckBox.Checked = _processor.Enabled;
            enableCheckBox_ValueChanged(null, null);

            _messagesPanel.VisibleChanged += messagesPanel_VisibleChanged;
            _control.PropertyChanged += control_PropertyChanged;
            messagesPanel_VisibleChanged(null, null);
            ApplyTheme();
        }

        public void StopRefresh()
        {
            refreshTimer.Enabled = false;
        }

        private void ApplyTheme()
        {
            var dark = _control.ThemeIsDark;
            messagesCheckBox.BackgroundImage = dark ? _messagesDarkIcon : _messagesIcon;
            messagesCheckBox.FlatAppearance.CheckedBackColor = dark ? ThemeService.DarkButtonColor : ThemeService.LightButtonColor;
        }

        private void control_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case "ThemeIsDark":
                    ApplyTheme();
                    break;
            }
        }

        private void enableCheckBox_ValueChanged(object sender, EventArgs e)
        {
            _processor.Enabled = enableCheckBox.Checked;
            _messageLog.Enabled = enableCheckBox.Checked;
            refreshTimer.Enabled = enableCheckBox.Checked;
            refreshTimer_Tick(null, null);
        }

        private void messagesCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            _messagesPanel.Visible = messagesCheckBox.Checked;
        }

        private void messagesPanel_VisibleChanged(object sender, EventArgs e)
        {
            messagesCheckBox.CheckedChanged -= messagesCheckBox_CheckedChanged;
            messagesCheckBox.Checked = _messagesPanel.Visible;
            messagesCheckBox.CheckedChanged += messagesCheckBox_CheckedChanged;
        }

        private void refreshTimer_Tick(object sender, EventArgs e)
        {
            if (!_processor.Enabled)
            {
                var failure = _processor.Failure;
                statusLabel.Text = failure != null ? "Failed: " + failure : "Off";
                return;
            }

            string status;
            if (Environment.TickCount64 - _processor.LastInputTime > NoInputTimeout)
            {
                status = "No input";
            }
            else if (_processor.RateTooLow)
            {
                status = "Rate too low: " + _processor.SampleRate.ToString("0", CultureInfo.InvariantCulture) + " S/s < " + HFDLProcessor.MinSampleRate.ToString("0", CultureInfo.InvariantCulture) + " S/s";
            }
            else
            {
                switch (_processor.DemodulatorState)
                {
                    case HFDLDemodulator.StatePreamble:
                        status = "Preamble";
                        break;

                    case HFDLDemodulator.StateFrame:
                        status = "Receiving frame";
                        break;

                    default:
                        status = "Searching";
                        break;
                }
            }
            var overflows = _processor.Overflows;
            if (overflows > 0)
            {
                status += ", " + overflows + " input gaps";
            }
            statusLabel.Text = status;
        }
    }
}
