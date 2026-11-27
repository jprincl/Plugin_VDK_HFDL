// Ported from liquid-dsp (https://github.com/jgaeddert/liquid-dsp), src/modem/src/modem_psk.proto.c,
// modem_bpsk.proto.c and modem_common.proto.c (demodulate, demodulate_soft_table, demodsoft_gentab,
// get_demodulator_phase_error). Copyright (c) 2007 - 2024 Joseph Gaeddert. MIT License: Permission is hereby granted,
// free of charge, to any person obtaining a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy,
// modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom
// the Software is furnished to do so, subject to the following conditions: The above copyright notice and this
// permission notice shall be included in all copies or substantial portions of the Software. THE SOFTWARE IS
// PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
using SDRSharp.Radio;
using System;

namespace SDRSharp.HFDL
{
    // Gray-coded M-PSK slicer (M = 2, 4, 8). Symbol value s sits at phase 2 pi gray_decode(s) / M; BPSK: 0 -> +1,
    // 1 -> -1. Soft bits are 0 (certain 0) .. 255 (certain 1), most significant bit first.
    public sealed class PskSlicer
    {
        private const int NeighbourCount = 2;
        private const float SoftScale = 16.0f;
        private const float SoftOffset = 127.0f;
        private const float BpskGamma = 4.0f;

        private readonly int _bits;
        private readonly int _m;
        private readonly Complex[] _map;
        private readonly int[] _neighbours;
        private readonly float _gamma;
        private Complex _received;
        private Complex _estimate;

        public PskSlicer(int bitsPerSymbol)
        {
            _bits = bitsPerSymbol;
            _m = 1 << bitsPerSymbol;
            _gamma = 1.2f * _m;
            _map = new Complex[_m];
            for (var s = 0; s < _m; s++)
            {
                if (_bits == 1)
                {
                    _map[s] = new Complex(s == 0 ? 1.0f : -1.0f, 0.0f);
                }
                else
                {
                    _map[s] = Complex.FromAngle(2.0 * Math.PI * GrayDecode(s) / _m);
                }
            }

            _neighbours = new int[_m * NeighbourCount];
            for (var i = 0; i < _neighbours.Length; i++)
            {
                _neighbours[i] = _m;
            }
            for (var i = 0; i < _m; i++)
            {
                for (var k = 0; k < NeighbourCount; k++)
                {
                    var dmin = 1e9f;
                    for (var j = 0; j < _m; j++)
                    {
                        var valid = i != j;
                        for (var l = 0; l < NeighbourCount; l++)
                        {
                            if (_neighbours[i * NeighbourCount + l] == j)
                            {
                                valid = false;
                            }
                        }
                        var d = (_map[i] - _map[j]).Modulus();
                        if (d < dmin && valid)
                        {
                            dmin = d;
                            _neighbours[i * NeighbourCount + k] = j;
                        }
                    }
                }
            }
        }

        public int BitsPerSymbol => _bits;

        // Im(r conj(x_hat)) of the last decision: the loop error of the carrier recovery.
        public float PhaseError => (_received * ~_estimate).Imag;

        public static int GrayEncode(int s)
        {
            return s ^ (s >> 1);
        }

        public static int GrayDecode(int s)
        {
            var mask = s >> 1;
            while (mask != 0)
            {
                s ^= mask;
                mask >>= 1;
            }
            return s;
        }

        public int Demodulate(Complex x)
        {
            int s;
            if (_bits == 1)
            {
                s = x.Real > 0 ? 0 : 1;
            }
            else
            {
                var theta = Math.Atan2(x.Imag, x.Real) - Math.PI * (1.0 - 1.0 / _m);
                if (theta < -Math.PI)
                {
                    theta += 2.0 * Math.PI;
                }
                var index = 0;
                for (var i = 0; i < _bits; i++)
                {
                    index <<= 1;
                    var reference = (1 << (_bits - i - 1)) * Math.PI / _m;
                    if (theta > 0)
                    {
                        index |= 1;
                        theta -= reference;
                    }
                    else
                    {
                        theta += reference;
                    }
                }
                s = GrayEncode(index);
            }
            _estimate = _map[s];
            _received = x;
            return s;
        }

        // Writes BitsPerSymbol soft bits to soft[offset ..]; returns the hard symbol.
        public int DemodulateSoft(Complex x, byte[] soft, int offset)
        {
            if (_bits == 1)
            {
                var llr = -2.0f * x.Real * BpskGamma;
                soft[offset] = ClampSoft(llr * SoftScale + SoftOffset);
                var symbol = x.Real > 0 ? 0 : 1;
                _estimate = _map[symbol];
                _received = x;
                return symbol;
            }

            var s = Demodulate(x);
            // zeroK / oneK: smallest squared distance to a symbol whose bit K (from the MSB) is 0 / 1.
            var zero0 = 8.0f;
            var zero1 = 8.0f;
            var zero2 = 8.0f;
            var one0 = 8.0f;
            var one1 = 8.0f;
            var one2 = 8.0f;
            var d = (x - _estimate).ModulusSquared();
            Assign(s, d, ref zero0, ref one0, ref zero1, ref one1, ref zero2, ref one2, false);
            for (var i = 0; i < NeighbourCount; i++)
            {
                var neighbour = _neighbours[s * NeighbourCount + i];
                if (neighbour >= _m)
                {
                    continue;
                }
                d = (x - _map[neighbour]).ModulusSquared();
                Assign(neighbour, d, ref zero0, ref one0, ref zero1, ref one1, ref zero2, ref one2, true);
            }

            soft[offset] = ClampSoft((zero0 - one0) * _gamma * SoftScale + SoftOffset);
            if (_bits > 1)
            {
                soft[offset + 1] = ClampSoft((zero1 - one1) * _gamma * SoftScale + SoftOffset);
            }
            if (_bits > 2)
            {
                soft[offset + 2] = ClampSoft((zero2 - one2) * _gamma * SoftScale + SoftOffset);
            }
            return s;
        }

        private void Assign(int symbol, float d, ref float zero0, ref float one0, ref float zero1, ref float one1, ref float zero2, ref float one2, bool keepMinimum)
        {
            for (var k = 0; k < _bits; k++)
            {
                var bit = (symbol >> (_bits - k - 1)) & 1;
                switch (k)
                {
                    case 0:
                        Update(bit, d, ref zero0, ref one0, keepMinimum);
                        break;

                    case 1:
                        Update(bit, d, ref zero1, ref one1, keepMinimum);
                        break;

                    case 2:
                        Update(bit, d, ref zero2, ref one2, keepMinimum);
                        break;
                }
            }
        }

        private static void Update(int bit, float d, ref float zero, ref float one, bool keepMinimum)
        {
            if (bit != 0)
            {
                if (!keepMinimum || d < one)
                {
                    one = d;
                }
            }
            else
            {
                if (!keepMinimum || d < zero)
                {
                    zero = d;
                }
            }
        }

        private static byte ClampSoft(float value)
        {
            var soft = (int)value;
            if (soft > 255)
            {
                soft = 255;
            }
            if (soft < 0)
            {
                soft = 0;
            }
            return (byte)soft;
        }
    }
}
