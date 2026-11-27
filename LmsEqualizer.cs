// Ported from liquid-dsp (https://github.com/jgaeddert/liquid-dsp), src/equalization/src/eqlms.proto.c
// (eqlms_cccf_create_lowpass, reset, set_bw, push, execute, step). Copyright (c) 2007 - 2026 Joseph Gaeddert.
// MIT License: Permission is hereby granted, free of charge, to any person obtaining a copy of this software and
// associated documentation files (the "Software"), to deal in the Software without restriction, including without
// limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the
// Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:
// The above copyright notice and this permission notice shall be included in all copies or substantial portions of
// the Software. THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
using SDRSharp.Radio;
using System;

namespace SDRSharp.HFDL
{
    // Normalized LMS equalizer: y = sum conj(w[i]) x[i] over the last Length inputs (oldest first);
    // training step w += mu conj(d - y) x / sum |x|^2. The weights start as a Kaiser low-pass.
    public sealed class LmsEqualizer
    {
        private const float InitialStopband = 40.0f; // dB

        private readonly int _length;
        private readonly Complex[] _initial;
        private readonly Complex[] _weights;
        private readonly ComplexWindow _window;
        private readonly float[] _power;
        private readonly float _mu;
        private int _powerIndex;
        private float _powerSum;
        private int _count;

        // length: taps, cutoff: initial low-pass cut-off (cycles / sample), mu: learning rate.
        public LmsEqualizer(int length, float cutoff, float mu)
        {
            _length = length;
            _mu = mu;
            var h = LiquidFilters.MakeKaiserLowPass(length, cutoff, InitialStopband, 0.0f);
            _initial = new Complex[length];
            for (var i = 0; i < length; i++)
            {
                _initial[i] = new Complex(h[length - i - 1] * 2.0f * cutoff, 0.0f);
            }
            _weights = new Complex[length];
            _window = new ComplexWindow(length);
            _power = new float[length];
            Reset();
        }

        public void Reset()
        {
            Array.Copy(_initial, _weights, _length);
            _window.Reset();
            Array.Clear(_power, 0, _length);
            _powerIndex = 0;
            _powerSum = 0.0f;
            _count = 0;
        }

        public void Push(Complex x)
        {
            _window.Push(x);

            var p = x.ModulusSquared();
            _powerSum += p - _power[_powerIndex];
            _power[_powerIndex] = p;
            if (_powerIndex < _length - 1)
            {
                _powerIndex++;
            }
            else
            {
                _powerIndex = 0;
            }

            if (_count < _length)
            {
                _count++;
            }
        }

        public Complex Execute()
        {
            var data = _window.Data;
            var start = _window.Start;
            var y = new Complex(0.0f, 0.0f);
            for (var i = 0; i < _length; i++)
            {
                y += ~_weights[i] * data[start + i];
            }
            return y;
        }

        // d: the known symbol, dHat: the output Execute returned for it.
        public void Step(Complex d, Complex dHat)
        {
            if (_count < _length || _powerSum <= 0.0f)
            {
                return;
            }
            var alpha = ~(d - dHat) * (_mu / _powerSum);
            var data = _window.Data;
            var start = _window.Start;
            for (var i = 0; i < _length; i++)
            {
                _weights[i] += alpha * data[start + i];
            }
        }
    }
}
