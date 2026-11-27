using SDRSharp.PanView;
using System;
using System.Text;
using System.Windows.Forms;

namespace SDRSharp.HFDL
{
    // Read-only view of the decoded text: the user selects it and copies it with Ctrl+C. New text waits while a
    // selection exists or the mouse button is held, so the selection and the scroll position stay where they are;
    // it is appended once the selection is cleared (a click in the text, or the focus leaving the box). Holds at
    // most MessageLog.MaxLength characters.
    public class MessageTextBox : DoubleBufferedTextBox
    {
        private readonly StringBuilder _pending = new StringBuilder();

        public MessageTextBox()
        {
            Multiline = true;
            ReadOnly = true;
            WordWrap = true;
            HideSelection = false;
            ScrollBars = ScrollBars.Vertical;
        }

        public void SetText(string text)
        {
            _pending.Clear();
            Text = text;
            SelectionStart = TextLength;
            ScrollToCaret();
        }

        public void AppendMessage(string text)
        {
            _pending.Append(text);
            if (_pending.Length > MessageLog.MaxLength)
            {
                _pending.Remove(0, _pending.Length - MessageLog.MaxLength / 2);
            }
            Flush();
        }

        private void Flush()
        {
            if (_pending.Length == 0 || SelectionLength > 0 || MouseButtons != MouseButtons.None)
            {
                return;
            }

            if (TextLength + _pending.Length > MessageLog.MaxLength)
            {
                var keep = Text + _pending.ToString();
                _pending.Clear();
                SetText(keep.Substring(keep.Length - MessageLog.MaxLength / 2));
                return;
            }

            AppendText(_pending.ToString());
            _pending.Clear();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Flush();
        }

        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            SelectionLength = 0;
            Flush();
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            Flush();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.A))
            {
                SelectAll();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
