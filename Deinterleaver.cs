// Ported from dumphfdl src/hfdl.c (deinterleaver_*). Copyright Tomasz Lemiech (szpajder), GPL-3.0-or-later.
namespace SDRSharp.HFDL
{
    // Block deinterleaver of HFDL: RowCount rows by ColumnCount columns. Writes walk down a column and then step back
    // by the push column shift; reads walk the rows in steps of PopRowShift.
    public sealed class Deinterleaver
    {
        public const int RowCount = 40;

        private const int PopRowShift = 9;

        private readonly byte[] _table;
        private readonly int _columnCount;
        private readonly int _pushColumnShift;
        private int _row;
        private int _column;

        public Deinterleaver(int columnCount, int pushColumnShift)
        {
            _columnCount = columnCount;
            _pushColumnShift = pushColumnShift;
            _table = new byte[RowCount * columnCount];
        }

        public int Size => RowCount * _columnCount;

        public void Reset()
        {
            _row = 0;
            _column = 0;
        }

        public void Push(byte value)
        {
            _table[_row * _columnCount + _column] = value;
            if (_row < RowCount - 1)
            {
                _row++;
            }
            else
            {
                _row = 0;
                _column++;
            }
            _column -= _pushColumnShift;
            if (_column < 0)
            {
                _column += _columnCount;
            }
        }

        public byte Pop()
        {
            var value = _table[_row * _columnCount + _column];
            _row = (_row + PopRowShift) % RowCount;
            if (_row == 0 && _column < _columnCount - 1)
            {
                _column++;
            }
            return value;
        }
    }
}
