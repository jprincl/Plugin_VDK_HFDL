// Ported from dumphfdl src/libfec/viterbi27_port.c: K=7 r=1/2 Viterbi decoder in portable C,
// Copyright Feb 2004, Phil Karn, KA9Q. May be used under the terms of the GNU Lesser General Public License (LGPL).
using System;

namespace SDRSharp.HFDL
{
    // Soft-decision Viterbi decoder for the K = 7, rate 1/2 code with polynomials 0x6D, 0x4F. Input: two soft
    // symbols per data bit, 0 (certain 0) .. 255 (certain 1). The traceback starts in state 0 six decisions past the
    // last data bit, as dumphfdl does (it feeds no tail; the unwritten decisions stay zero).
    public sealed class Viterbi27
    {
        private const int PolyA = 0x6D;
        private const int PolyB = 0x4F;
        private const int StateCount = 64;
        private const int TailLength = 6;

        private static readonly byte[] BranchA = MakeBranch(PolyA);
        private static readonly byte[] BranchB = MakeBranch(PolyB);

        private readonly uint[] _metrics1 = new uint[StateCount];
        private readonly uint[] _metrics2 = new uint[StateCount];
        private readonly uint[] _decisions;
        private readonly int _maxBits;

        // maxBits: the largest number of data bits one Decode call handles.
        public Viterbi27(int maxBits)
        {
            _maxBits = maxBits;
            _decisions = new uint[(maxBits + TailLength) * 2];
        }

        private static byte[] MakeBranch(int poly)
        {
            var branch = new byte[32];
            for (var state = 0; state < 32; state++)
            {
                branch[state] = (byte)(Parity((2 * state) & poly) != 0 ? 255 : 0);
            }
            return branch;
        }

        private static int Parity(int x)
        {
            return System.Numerics.BitOperations.PopCount((uint)x) & 1;
        }

        // Decodes bitCount data bits from 2 * bitCount soft symbols into ceil(bitCount / 8) octets, first bit in the
        // most significant bit of output[0].
        public void Decode(byte[] symbols, int bitCount, byte[] output)
        {
            if (bitCount > _maxBits)
            {
                throw new ArgumentOutOfRangeException("bitCount");
            }

            for (var i = 0; i < StateCount; i++)
            {
                _metrics1[i] = 63;
            }
            _metrics1[0] = 0;
            Array.Clear(_decisions, 0, (bitCount + TailLength) * 2);

            var oldMetrics = _metrics1;
            var newMetrics = _metrics2;
            for (var n = 0; n < bitCount; n++)
            {
                var sym0 = symbols[2 * n];
                var sym1 = symbols[2 * n + 1];
                var d = 2 * n;
                for (var i = 0; i < 32; i++)
                {
                    var metric = (uint)((BranchA[i] ^ sym0) + (BranchB[i] ^ sym1));
                    var m0 = oldMetrics[i] + metric;
                    var m1 = oldMetrics[i + 32] + (510u - metric);
                    var decision = (int)(m0 - m1) > 0 ? 1u : 0u;
                    newMetrics[2 * i] = decision != 0 ? m1 : m0;
                    _decisions[d + i / 16] |= decision << ((2 * i) & 31);
                    m0 -= metric + metric - 510u;
                    m1 += metric + metric - 510u;
                    decision = (int)(m0 - m1) > 0 ? 1u : 0u;
                    newMetrics[2 * i + 1] = decision != 0 ? m1 : m0;
                    _decisions[d + i / 16] |= decision << ((2 * i + 1) & 31);
                }
                var swap = oldMetrics;
                oldMetrics = newMetrics;
                newMetrics = swap;
            }

            var endState = 0;
            for (var bit = bitCount - 1; bit >= 0; bit--)
            {
                var index = bit + TailLength;
                var state = endState >> 2;
                var k = (int)(_decisions[2 * index + state / 32] >> (state % 32)) & 1;
                endState = (endState >> 1) | (k << 7);
                output[bit >> 3] = (byte)endState;
            }
        }
    }
}
