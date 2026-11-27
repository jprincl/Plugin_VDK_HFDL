using SDRSharp.Radio;
using System;
using System.Text;
using System.Windows.Forms;

namespace SDRSharp.HFDL
{
    public class TextAddedEventArgs : EventArgs
    {
        public TextAddedEventArgs(string text)
        {
            Text = text;
        }

        public string Text { get; }
    }

    // Every RefreshInterval on the UI thread: takes all decoded frames queued in the processor's FIFO (none is lost),
    // turns them into text with the formatter and passes the new text to every view. Keeps up to MaxLength characters.
    public unsafe class MessageLog : IDisposable
    {
        public const int MaxLength = 262144; // characters

        private const int RefreshInterval = 500; // ms
        private const int MaxFrameOctets = 4096;

        private readonly HFDLProcessor _processor;
        private readonly HFDLFormatter _formatter = new HFDLFormatter();
        private readonly StringBuilder _text = new StringBuilder();
        private readonly StringBuilder _added = new StringBuilder();
        private readonly byte[] _frame = new byte[MaxFrameOctets];
        private FrameRecordHeader _header;
        private bool _headerRead;
        private FifoStream _source;
        private Timer _timer;

        public event EventHandler<TextAddedEventArgs> TextAdded;

        public event EventHandler Cleared;

        public MessageLog(HFDLProcessor processor)
        {
            _processor = processor;
            _timer = new Timer();
            _timer.Interval = RefreshInterval;
            _timer.Tick += timer_Tick;
        }

        public bool Enabled
        {
            get { return _timer.Enabled; }
            set
            {
                _timer.Enabled = value;
            }
        }

        public string Text => _text.ToString();

        public int GoodFrames => _formatter.GoodFrames;

        public int BadFrames => _formatter.BadFrames;

        public void Clear()
        {
            _text.Clear();
            _formatter.ResetCounts();

            var handler = Cleared;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void timer_Tick(object sender, EventArgs e)
        {
            var frames = _processor.Frames;
            if (frames == null)
            {
                return;
            }
            if (frames != _source)
            {
                _source = frames;
                _headerRead = false;
            }

            _added.Clear();
            while (true)
            {
                if (!_headerRead)
                {
                    if (frames.Length < sizeof(FrameRecordHeader))
                    {
                        break;
                    }
                    fixed (FrameRecordHeader* headerPtr = &_header)
                    {
                        frames.Read((byte*)headerPtr, sizeof(FrameRecordHeader));
                    }
                    _headerRead = true;
                }

                var length = _header.Length;
                if (length < 0 || length > MaxFrameOctets)
                {
                    _source = null;
                    break;
                }
                if (frames.Length < length)
                {
                    break;
                }
                fixed (byte* framePtr = _frame)
                {
                    frames.Read(framePtr, length);
                }
                _headerRead = false;
                _added.Append(_formatter.Format(ref _header, _frame));
            }
            if (_added.Length == 0)
            {
                return;
            }

            var added = _added.ToString();
            _text.Append(added);
            if (_text.Length > MaxLength)
            {
                _text.Remove(0, _text.Length - MaxLength / 2);
            }

            var handler = TextAdded;
            if (handler != null)
            {
                handler(this, new TextAddedEventArgs(added));
            }
        }

        public void Dispose()
        {
            if (_timer != null)
            {
                _timer.Enabled = false;
                _timer.Dispose();
                _timer = null;
            }
        }
    }
}
