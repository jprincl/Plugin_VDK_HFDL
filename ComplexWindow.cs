using SDRSharp.Radio;
using System;

namespace SDRSharp.HFDL
{
    // The last Span samples of a stream, oldest first, kept contiguous in a linear buffer of RebaseFactor spans
    // (docs\04-streams-threads.md 4.8): Push writes after the newest sample; at the end of the buffer the Span - 1
    // newest samples are copied to the start. One copy of the span per RebaseFactor - 1 spans of input.
    public sealed class ComplexWindow
    {
        private const int RebaseFactor = 8;

        private readonly Complex[] _data;
        private readonly int _span;
        private int _start;

        public ComplexWindow(int span)
        {
            _span = span;
            _data = new Complex[span * RebaseFactor];
        }

        public int Span => _span;

        // Index of the oldest sample in Data; Data[Start + Span - 1] is the newest.
        public int Start => _start;

        public Complex[] Data => _data;

        public void Push(Complex sample)
        {
            if (_start + _span < _data.Length)
            {
                _data[_start + _span] = sample;
                _start++;
            }
            else
            {
                Array.Copy(_data, _start + 1, _data, 0, _span - 1);
                _data[_span - 1] = sample;
                _start = 0;
            }
        }

        public void Reset()
        {
            Array.Clear(_data, 0, _data.Length);
            _start = 0;
        }
    }
}
