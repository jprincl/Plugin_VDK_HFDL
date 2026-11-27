namespace SDRSharp.HFDL
{
    // CRC-16-CCITT, bit-reflected (polynomial 0x1021, processed LSB first as 0x8408), table driven.
    public static class Crc16
    {
        private static readonly ushort[] Table = MakeTable();

        private static ushort[] MakeTable()
        {
            var table = new ushort[256];
            for (var i = 0; i < 256; i++)
            {
                var crc = i;
                for (var b = 0; b < 8; b++)
                {
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0x8408 : crc >> 1;
                }
                table[i] = (ushort)crc;
            }
            return table;
        }

        public static ushort Compute(byte[] data, int offset, int length, ushort init)
        {
            var crc = init;
            for (var i = 0; i < length; i++)
            {
                crc = (ushort)((crc >> 8) ^ Table[(crc ^ data[offset + i]) & 0xFF]);
            }
            return crc;
        }

        // HFDL frame check sequence over data[offset .. offset + length - 1], received LSB first right after it
        // (dumphfdl pdu.c: CRC init 0xFFFF, complemented).
        public static bool CheckFcs(byte[] data, int offset, int length)
        {
            var received = (ushort)(data[offset + length] | (data[offset + length + 1] << 8));
            var computed = (ushort)(Compute(data, offset, length, 0xFFFF) ^ 0xFFFF);
            return received == computed;
        }
    }
}
