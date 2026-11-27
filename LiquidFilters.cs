// Ported from liquid-dsp (https://github.com/jgaeddert/liquid-dsp), src/filter/src/firdes.c and
// src/math/src/windows.c. Copyright (c) 2007 - 2026 Joseph Gaeddert. MIT License: Permission is hereby granted,
// free of charge, to any person obtaining a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy,
// modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom
// the Software is furnished to do so, subject to the following conditions: The above copyright notice and this
// permission notice shall be included in all copies or substantial portions of the Software. THE SOFTWARE IS
// PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
using System;

namespace SDRSharp.HFDL
{
    // Kaiser-windowed sinc low-pass design, as liquid_firdes_kaiser (used by the symbol synchronizer and the
    // equalizer's initial taps).
    public static class LiquidFilters
    {
        public static float KaiserBeta(float stopband)
        {
            stopband = Math.Abs(stopband);
            float beta;
            if (stopband > 50.0f)
            {
                beta = 0.1102f * (stopband - 8.7f);
            }
            else if (stopband > 21.0f)
            {
                beta = (float)(0.5842 * Math.Pow(stopband - 21, 0.4) + 0.07886 * (stopband - 21));
            }
            else
            {
                beta = 0.0f;
            }
            if (stopband > 110.0f)
            {
                beta *= 1.02f;
            }
            return beta;
        }

        // n taps, cut-off fc (cycles / sample, 0 < fc <= 0.5), stop-band attenuation (dB), fractional offset mu.
        public static float[] MakeKaiserLowPass(int n, float fc, float stopband, float mu)
        {
            var beta = KaiserBeta(stopband);
            var h = new float[n];
            for (var i = 0; i < n; i++)
            {
                var t = i - (n - 1) / 2.0 + mu;
                h[i] = (float)(Sinc(2.0 * fc * t) * Kaiser(i, n, beta));
            }
            return h;
        }

        private static double Sinc(double x)
        {
            if (Math.Abs(x) < 1e-12)
            {
                return 1.0;
            }
            return Math.Sin(Math.PI * x) / (Math.PI * x);
        }

        private static double Kaiser(int i, int length, double beta)
        {
            var t = i - (length - 1) / 2.0;
            var r = 2.0 * t / (length - 1);
            return BesselI0(beta * Math.Sqrt(Math.Max(0.0, 1.0 - r * r))) / BesselI0(beta);
        }

        // I0(z) by its power series sum ((z/2)^k / k!)^2.
        private static double BesselI0(double z)
        {
            var sum = 1.0;
            var term = 1.0;
            var half = 0.5 * z;
            for (var k = 1; k < 64; k++)
            {
                term *= half / k;
                sum += term * term;
            }
            return sum;
        }
    }
}
