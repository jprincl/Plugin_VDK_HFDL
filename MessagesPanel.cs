using SDRSharp.Common;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace SDRSharp.HFDL
{
    // Front panel: frame counts, the noise level and the decoded messages, in their own docked window.
    public partial class MessagesPanel : UserControl
    {
        private HFDLProcessor _processor;
        private MessageLog _messageLog;
        private ISharpControl _control;
        private Bitmap _clearIcon;
        private Bitmap _clearDarkIcon;

        public MessagesPanel(HFDLProcessor processor, MessageLog messageLog, ISharpControl control)
        {
            _processor = processor;
            _messageLog = messageLog;
            _control = control;

            InitializeComponent();

            Text = "HFDL Messages";
            Visible = false;

            _clearIcon = IconLoader.Load("clear.png");
            _clearDarkIcon = IconLoader.Load("clear_dark.png");
            toolTip.SetToolTip(clearButton, "Clear the messages and the frame counts");

            messageTextBox.SetText(_messageLog.Text);
            _messageLog.TextAdded += messageLog_TextAdded;
            _messageLog.Cleared += messageLog_Cleared;
            _control.PropertyChanged += control_PropertyChanged;
            ApplyTheme();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            refreshTimer.Enabled = Visible;
        }

        public void StopRefresh()
        {
            refreshTimer.Enabled = false;
        }

        private void ApplyTheme()
        {
            clearButton.BackgroundImage = _control.ThemeIsDark ? _clearDarkIcon : _clearIcon;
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

        private void refreshTimer_Tick(object sender, EventArgs e)
        {
            if (!_processor.Enabled)
            {
                return;
            }
            framesLabel.Text = _messageLog.GoodFrames + " decoded, " + _messageLog.BadFrames + " failed the frame check";
            noiseLabel.Text = _processor.NoiseLevel.ToString("0.0", CultureInfo.InvariantCulture) + " dB";
        }

        private void messageLog_TextAdded(object sender, TextAddedEventArgs e)
        {
            messageTextBox.AppendMessage(e.Text);
        }

        private void messageLog_Cleared(object sender, EventArgs e)
        {
            messageTextBox.SetText("");
        }

        private void clearButton_Click(object sender, EventArgs e)
        {
            _messageLog.Clear();
        }
    }
}
