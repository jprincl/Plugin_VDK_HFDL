using System.Globalization;
using System.Text;

namespace SDRSharp.HFDL
{
    // Builds the indented text of one decoded message: two spaces per indent level, CR LF line ends.
    public sealed class TextWriterHelper
    {
        private const int BytesPerRow = 16;

        private readonly StringBuilder _text = new StringBuilder();

        public void Clear()
        {
            _text.Clear();
        }

        public override string ToString()
        {
            return _text.ToString();
        }

        public void Line(int indent, string line)
        {
            _text.Append(' ', indent * 2);
            _text.Append(line);
            _text.Append("\r\n");
        }

        // Multi-line text, each line indented; CR LF, LF and CR alone all end a line.
        public void Text(int indent, string text)
        {
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (i == lines.Length - 1 && lines[i].Length == 0)
                {
                    break;
                }
                Line(indent, lines[i]);
            }
        }

        // Hex dump, 16 octets per row with their printable characters.
        public void Hex(int indent, byte[] data, int offset, int length)
        {
            for (var row = 0; row < length; row += BytesPerRow)
            {
                var hex = new StringBuilder();
                var ascii = new StringBuilder();
                for (var i = row; i < row + BytesPerRow; i++)
                {
                    if (i < length)
                    {
                        var b = data[offset + i];
                        hex.Append(b.ToString("x2", CultureInfo.InvariantCulture)).Append(' ');
                        ascii.Append(b >= 0x20 && b < 0x7F ? (char)b : '.');
                    }
                    else
                    {
                        hex.Append("   ");
                    }
                }
                Line(indent, hex.ToString() + " |" + ascii.ToString() + "|");
            }
        }
    }
}
