// Ported from liquid-dsp (https://github.com/jgaeddert/liquid-dsp), src/filter/src/symsync.proto.c
// (symsync_crcf_create_kaiser, step, advance_internal_loop, set_lf_bw, reset) with its polyphase filter bank and
// second-order loop filter. Copyright (c) 2007 - 2025 Joseph Gaeddert. MIT License: Permission is hereby granted,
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
    // Symbol timing recovery: a polyphase interpolator (FilterCount phases of a Kaiser low-pass) and its derivative
    // drive a maximum-likelihood timing error detector, Re(conj(mf) * dmf), through a second-order loop filter.
    // Input: InputRate samples / symbol; output: OutputRate samples / symbol, at most MaxOutputs per input sample.
    public sealed class SymbolSync
    {
        public const int MaxOutputs = 4;

        private const float KaiserCutoff = 0.75f;
        private const float KaiserStopband = 40.0f; // dB

        private readonly int _k;
        private readonly int _kOut;
        private readonly int _filterCount;
        private readonly int _subLength;
        private readonly float[][] _mf;
        private readonly float[][] _dmf;
        private readonly ComplexWindow _mfWindow;
        private readonly ComplexWindow _dmfWindow;
        private readonly float _b0;
        private readonly float _a1;
        private readonly float _rateAdjustment;

        private float _rate;
        private float _del;
        private float _tau;
        private int _b;
        private int _decimCounter;
        private float _v1;

        // k: input samples / symbol, m: filter delay (symbols), filterCount: phases, kOut: output samples / symbol,
        // loopBandwidth: timing loop bandwidth (normalized, 0..1).
        public SymbolSync(int k, int m, int filterCount, int kOut, float loopBandwidth)
        {
            _k = k;
            _kOut = kOut;
            _filterCount = filterCount;

            var length = 2 * filterCount * k * m + 1;
            var h = LiquidFilters.MakeKaiserLowPass(length, KaiserCutoff / (k * filterCount), KaiserStopband, 0.0f);
            for (var i = 0; i < length; i++)
            {
                h[i] *= 2.0f * KaiserCutoff;
            }

            var dh = new float[length];
            var hdhMax = 0.0f;
            for (var i = 0; i < length; i++)
            {
                if (i == 0)
                {
                    dh[i] = h[i + 1] - h[length - 1];
                }
                else if (i == length - 1)
                {
                    dh[i] = h[0] - h[i - 1];
                }
                else
                {
                    dh[i] = h[i + 1] - h[i - 1];
                }
                if (Math.Abs(h[i] * dh[i]) > hdhMax || i == 0)
                {
                    hdhMax = Math.Abs(h[i] * dh[i]);
                }
            }
            for (var i = 0; i < length; i++)
            {
                dh[i] *= 0.06f / hdhMax;
            }

            _subLength = length / filterCount;
            _mf = MakeBank(h);
            _dmf = MakeBank(dh);
            _mfWindow = new ComplexWindow(_subLength);
            _dmfWindow = new ComplexWindow(_subLength);

            var alpha = 1.000f - loopBandwidth;
            var beta = 0.220f * loopBandwidth;
            var a0 = 1.00f - 0.500f * alpha;
            var a1 = -0.495f * alpha;
            _b0 = beta / a0;
            _a1 = a1 / a0;
            _rateAdjustment = 0.5f * loopBandwidth;

            Reset();
        }

        // Filter p, reversed so that it runs over the window oldest first: y = sum h[p + n * M] x[newest - n].
        private float[][] MakeBank(float[] h)
        {
            var bank = new float[_filterCount][];
            for (var p = 0; p < _filterCount; p++)
            {
                var sub = new float[_subLength];
                for (var n = 0; n < _subLength; n++)
                {
                    sub[_subLength - n - 1] = h[p + n * _filterCount];
                }
                bank[p] = sub;
            }
            return bank;
        }

        public void Reset()
        {
            _mfWindow.Reset();
            _rate = (float)_k / _kOut;
            _del = _rate;
            _b = 0;
            _tau = 0.0f;
            _decimCounter = 0;
            _v1 = 0.0f;
        }

        // Pushes one input sample; writes 0 .. MaxOutputs samples to output and returns their count.
        public int Step(Complex x, Complex[] output)
        {
            _mfWindow.Push(x);
            _dmfWindow.Push(x);

            var n = 0;
            while (_b < _filterCount && n < MaxOutputs)
            {
                var mf = Execute(_mf[_b], _mfWindow);
                output[n] = mf * (1.0f / _k);

                if (_decimCounter == _kOut)
                {
                    _decimCounter = 0;
                    var dmf = Execute(_dmf[_b], _dmfWindow);
                    AdvanceLoop(mf, dmf);
                }

                _decimCounter++;
                _tau += _del;
                _b = (int)MathF.Round(_tau * _filterCount, MidpointRounding.AwayFromZero);
                if (_b < 0)
                {
                    _b = 0;
                }
                n++;
            }

            if (_b >= _filterCount)
            {
                _tau -= 1.0f;
                _b -= _filterCount;
            }
            else
            {
                Reset();
            }
            return n;
        }

        private static Complex Execute(float[] h, ComplexWindow window)
        {
            var data = window.Data;
            var start = window.Start;
            var sum = new Complex(0.0f, 0.0f);
            for (var j = 0; j < h.Length; j++)
            {
                sum += data[start + j] * h[j];
            }
            return sum;
        }

        private void AdvanceLoop(Complex mf, Complex dmf)
        {
            var q = (~mf * dmf).Real;
            if (q > 1.0f)
            {
                q = 1.0f;
            }
            else if (q < -1.0f)
            {
                q = -1.0f;
            }

            var v = q - _a1 * _v1;
            var qHat = _b0 * v;
            _v1 = v;

            _rate += _rateAdjustment * qHat;
            _del = _rate + qHat;
        }
    }
}
