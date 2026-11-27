using System.Globalization;
using System.Text;

namespace SDRSharp.HFDL
{
    // ACARS message block (ARINC 618) carried in an HFDL enveloped data HFNPDU, starting at SOH:
    // SOH, mode, address (7), acknowledgement, label (2), block ID, STX, text, ETX / ETB, block check (2), [DEL].
    // Characters carry odd parity in bit 7; the block check is CRC-16 (CCITT, reflected, initial value 0) over
    // mode .. ETX / ETB, sent LSB first.
    public static class AcarsFormatter
    {
        private const byte Soh = 0x01;
        private const byte Stx = 0x02;
        private const byte Etx = 0x03;
        private const byte Etb = 0x17;
        private const byte Nak = 0x15;
        private const byte Del = 0x7F;
        private const int HeaderLength = 12; // SOH .. block ID

        // Returns false when data is not an ACARS block (no SOH or too short); the caller then shows it as hex.
        public static bool Format(TextWriterHelper writer, int indent, byte[] data, int offset, int length, bool uplink)
        {
            if (length < HeaderLength + 3 || data[offset] != Soh)
            {
                return false;
            }

            var end = offset + length;
            if ((data[end - 1] & 0x7F) == Del)
            {
                end--;
            }
            var suffix = end - 3;
            if (suffix < offset + HeaderLength)
            {
                return false;
            }
            var terminator = (byte)(data[suffix] & 0x7F);
            if (terminator != Etx && terminator != Etb)
            {
                return false;
            }

            var crcLength = suffix + 1 - (offset + 1);
            var received = (ushort)(data[suffix + 1] | (data[suffix + 2] << 8));
            var computed = Crc16.Compute(data, offset + 1, crcLength, 0);

            var mode = (char)(data[offset + 1] & 0x7F);
            var registration = Characters(data, offset + 2, 7).TrimStart('.');
            var ackByte = (byte)(data[offset + 9] & 0x7F);
            var ack = ackByte == Nak ? "NAK" : ((char)ackByte).ToString();
            var label1 = (char)(data[offset + 10] & 0x7F);
            var label2Byte = (byte)(data[offset + 11] & 0x7F);
            var label = label1.ToString() + (label2Byte == Del ? 'd' : (char)label2Byte);
            var blockId = (char)(data[offset + 12] & 0x7F);

            writer.Line(indent, "ACARS:");
            indent++;
            writer.Line(indent, "Block check: " + (received == computed ? "OK" : "error (received " + received.ToString("X4") + ", computed " + computed.ToString("X4") + ")"));
            writer.Line(indent, "Mode: " + mode + "  Registration: " + registration + "  Ack: " + ack);
            writer.Line(indent, "Label: " + label + "  Block ID: " + blockId + (terminator == Etb ? "  (more blocks follow)" : ""));

            var textStart = offset + 13;
            if (textStart < suffix && (data[textStart] & 0x7F) == Stx)
            {
                textStart++;
                var text = Characters(data, textStart, suffix - textStart);
                if (!uplink && text.Length >= 10)
                {
                    writer.Line(indent, "Message number: " + text.Substring(0, 4) + "  Flight: " + text.Substring(4, 6).Trim());
                    text = text.Substring(10);
                }
                if (text.Length > 0)
                {
                    writer.Line(indent, "Text:");
                    writer.Text(indent + 1, text);
                }
            }
            return true;
        }

        private static string Characters(byte[] data, int offset, int length)
        {
            var sb = new StringBuilder(length);
            for (var i = 0; i < length; i++)
            {
                var c = data[offset + i] & 0x7F;
                if (c == '\r' || c == '\n' || (c >= 0x20 && c < 0x7F))
                {
                    sb.Append((char)c);
                }
                else
                {
                    sb.Append('<').Append(c.ToString("X2", CultureInfo.InvariantCulture)).Append('>');
                }
            }
            return sb.ToString();
        }
    }
}
