using SDRSharp.Common;
using SDRSharp.Radio;
using System.ComponentModel;
using System.Windows.Forms;

namespace SDRSharp.HFDL
{
    public class HFDLPlugin : ISharpPlugin, ICanLazyLoadGui, ISupportStatus, IExtendedNameProvider
    {
        private ISharpControl _control;
        private HFDLProcessor _processor;
        private MessageLog _messageLog;
        private MessagesPanel _messagesPanel;
        private ProcessorPanel _configGui;

        public UserControl Gui
        {
            get
            {
                LoadGui();
                return _configGui;
            }
        }

        public bool IsActive => _processor.Enabled;

        public string DisplayName => "HFDL Decoder";

        public string Category => SharpConstants.CategoryNameFFT;

        public string MenuItemName => "HFDL Decoder";

        public void Initialize(ISharpControl control)
        {
            _control = control;

            _processor = new HFDLProcessor();
            _processor.Frequency = _control.Frequency;

            _control.RegisterStreamHook(_processor, ProcessorType.PreIF);
            _control.PropertyChanged += control_PropertyChanged;

            _messageLog = new MessageLog(_processor);
            _messagesPanel = new MessagesPanel(_processor, _messageLog, _control);
            _control.RegisterFrontControl(_messagesPanel, PluginPosition.Bottom);

            _processor.Enabled = Utils.GetBooleanSetting("plugin.hfdl.enabled");
            _messageLog.Enabled = _processor.Enabled;
        }

        public void Close()
        {
            Utils.SaveSetting("plugin.hfdl.enabled", _processor.Enabled);

            _processor.Enabled = false;
            _messageLog.Enabled = false;
            _messagesPanel.StopRefresh();
            if (_configGui != null)
            {
                _configGui.StopRefresh();
            }

            _messageLog.Dispose();
            _processor.Dispose();
        }

        public void LoadGui()
        {
            if (_configGui == null)
            {
                _configGui = new ProcessorPanel(_processor, _control, _messageLog, _messagesPanel);
            }
        }

        private void control_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case "Frequency":
                    _processor.Frequency = _control.Frequency;
                    break;
            }
        }
    }
}
