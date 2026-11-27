// Physical layer of HFDL (ICAO Annex 10 Vol. III / ARINC 635), ported from dumphfdl src/hfdl.c
// (hfdl_decoder_thread, decode_user_data, framer and sampler). Copyright Tomasz Lemiech (szpajder),
// GPL-3.0-or-later. The liquid-dsp blocks dumphfdl uses are ported in SymbolSync, LmsEqualizer and PskSlicer.
using SDRSharp.Radio;
using System;

namespace SDRSharp.HFDL
{
    // Demodulates HFDL bursts from IQ at SampleRate (3 samples / symbol, 1800 Bd), the burst centred on 0 Hz, and
    // hands every complete frame (descrambled, deinterleaved, Viterbi decoded) to the sink. One instance per worker
    // thread; Process must not be called from two threads.
    public unsafe sealed class HFDLDemodulator : IDisposable
    {
        public const int SymbolRate = 1800; // Bd
        public const int SamplesPerSymbol = 3;
        public const int SampleRate = SymbolRate * SamplesPerSymbol; // S/s
        public const int MaxBlockLength = 4096; // samples per Process call

        public const int StateSearch = 0;
        public const int StatePreamble = 1;
        public const int StateFrame = 2;

        private const int PrekeyLength = 448;
        private const int ALength = 127;
        private const int M1Length = 127;
        private const int M2Length = 15;
        private const int TLength = 15;
        private const int DataFrameLength = 30;
        private const int SingleSlotSegments = 72;
        private const int DoubleSlotSegments = 168;
        private const int MaxDataSymbols = DoubleSlotSegments * DataFrameLength;
        private const int PreambleTrainingCount = 9;
        private const int SingleSlotFrameLength = PrekeyLength + 2 * ALength + M1Length + M2Length + PreambleTrainingCount * TLength + SingleSlotSegments * (DataFrameLength + TLength); // symbols
        private const int MaxSymbolsWithoutFrame = 13 * SingleSlotFrameLength;
        private const int MaxSearchRetries = 3;
        private const int MaxArity = 3;
        private const int MaxEncodedBits = MaxDataSymbols * MaxArity;
        private const int MaxDataBits = MaxEncodedBits / 2;
        private const int MaxOctets = (MaxDataBits + 7) / 8;
        private const int NoiseFloorPeriod = 255; // samples between noise floor updates
        private const int TrainingSequence = 0x9AF; // ICAO Annex 10 Vol. III, 15 bits
        private const int DescramblerLength = 120; // symbols
        private const int DescramblerInit = 0x4D4B;
        private const int DescramblerTaps = 0x4001;
        private const int DescramblerMask = 0x7FFF;

        private const float A1Threshold = 0.36f;
        private const float A2Threshold = 0.3f;
        private const float M1Threshold = 0.3f;
        private const float AgcBandwidth = 0.01f;
        private const double CostasAlpha = 0.1;
        private const double CostasBeta = 0.047 * CostasAlpha * CostasAlpha;
        private const double CostasResetRate = 0.25; // rad / symbol
        private const float EqualizerCutoff = 0.45f;
        private const float EqualizerMu = 0.1f;
        private const int EqualizerLength = 15;
        private const float SymbolSyncBandwidth = 0.001f;
        private const int SymbolSyncDelay = 3; // symbols
        private const int SymbolSyncPhases = 16;

        private const int FramerA1Search = 1;
        private const int FramerA2Search = 2;
        private const int FramerM1Search = 3;
        private const int FramerM2Skip = 4;
        private const int FramerTraining = 5;
        private const int FramerData1 = 6;
        private const int FramerData2 = 7;

        private const int SamplerBits = 1;
        private const int SamplerSymbols = 2;
        private const int SamplerSkip = 3;

        // Index = M1 sequence shift index: bits / symbol, data segments, code rate (1 / n), deinterleaver push shift.
        private static readonly int[] ModeArity = { 1, 1, 2, 3, 1, 1, 2, 3 };
        private static readonly int[] ModeSegments = { 72, 72, 72, 72, 168, 168, 168, 168 };
        private static readonly int[] ModeCodeRate = { 4, 2, 2, 2, 4, 2, 2, 2 };
        private static readonly int[] ModeColumnShift = { 17, 17, 17, 17, 23, 23, 23, 23 };
        private static readonly int[] M1Shifts = { 72, 82, 113, 123, 61, 103, 93, 9 };

        private static readonly byte[] AOctets = { 0x5B, 0xBC, 0x74, 0x57, 0x03, 0xD9, 0x89, 0x39, 0xF2, 0x08, 0xD5, 0x36, 0x94, 0x2C, 0x32, 0xFE }; // ICAO Annex 10 Vol. III
        private static readonly byte[] M1Bits =
        {
            0,1,1,1,0,1,1,0,1,1,1,1,0,1,0,0,0,1,0,1,1,0,0,
            1,0,1,1,1,1,1,0,0,0,1,0,0,0,0,0,0,1,1,0,0,1,1,0,1,1,
            0,0,0,1,1,1,0,0,1,1,1,0,1,0,1,1,1,0,0,0,0,1,0,0,1,1,
            0,0,0,0,0,1,0,1,0,1,0,1,1,0,1,0,0,1,0,0,1,0,1,0,0,1,
            1,1,1,0,0,1,0,0,0,1,1,0,1,0,1,0,0,0,0,1,1,1,1,1,1,1
        }; // ICAO Annex 10 Vol. III

        // 19 taps at 3 samples / symbol, 3 symbols of delay (dumphfdl hfdl.c).
        private static readonly float[] MatchedFilter =
        {
            -0.0170974647427123f, 0.01148231492068473f, 0.03138375667422348f, 0.009454398851680437f,
            -0.04161644170893816f, -0.06451564801420356f, -0.005495792933327306f, 0.1316404671361545f,
            0.2759693160697777f, 0.3375901874933208f, 0.2759693160697777f, 0.1316404671361545f,
            -0.005495792933327306f, -0.06451564801420356f, -0.04161644170893816f, 0.009454398851680437f,
            0.03138375667422348f, 0.01148231492068473f, -0.0170974647427123f
        };

        private static readonly UInt128 SequenceMask = (UInt128.One << ALength) - UInt128.One;

        private readonly IFrameSink _sink;
        private readonly UInt128 _aTemplate;
        private readonly UInt128[] _m1Templates = new UInt128[8];
        private readonly ComplexFilter _matchedFilter;
        private readonly SymbolSync _symbolSync;
        private readonly LmsEqualizer _equalizer;
        private readonly PskSlicer[] _slicers = new PskSlicer[MaxArity + 1];
        private readonly Deinterleaver[] _deinterleavers = new Deinterleaver[8];
        private readonly Viterbi27 _viterbi;
        private readonly Complex[] _syncOutput = new Complex[SymbolSync.MaxOutputs];
        private readonly Complex[] _trainingSymbols = new Complex[TLength];
        private readonly Complex[] _dataSymbols = new Complex[MaxDataSymbols];
        private readonly byte[] _soft = new byte[MaxArity];
        private readonly byte[] _viterbiInput = new byte[MaxEncodedBits];
        private readonly byte[] _octets = new byte[MaxOctets];
        private readonly Complex[][] _trainingTargets = new Complex[2][];
        private UnsafeBuffer _levels;

        private double _agcGain = 1.0;
        private double _agcPower = 1.0;
        private double _costasPhase;
        private double _costasRate;
        private bool _oddOutput;
        private int _noiseClock;
        private float _noiseFloor = 1.0f;
        private float _signalLevel;
        private float _frameSymbols;
        private int _symbolCount;
        private UInt128 _bits;

        private int _framerState;
        private int _samplerState;
        private int _symbolsWanted;
        private int _searchRetries;
        private int _trainingCount;
        private int _segmentCount;
        private int _currentArity;
        private int _dataArity;
        private int _mode;
        private int _bitMask;
        private int _trainingIndex;
        private bool _storeInData;
        private int _trainingStored;
        private int _dataStored;
        private int _trainingBits;
        private int _trainingBitErrors;
        private long _frameTicks;
        private float _frequencyError;

        public HFDLDemodulator(IFrameSink sink)
        {
            _sink = sink;

            for (var i = 0; i < ALength; i++)
            {
                var bit = (AOctets[i / 8] >> (7 - i % 8)) & 1;
                _aTemplate = (_aTemplate << 1) | (uint)bit;
            }
            for (var shift = 0; shift < 8; shift++)
            {
                UInt128 template = 0;
                for (var j = 0; j < M1Length; j++)
                {
                    template = (template << 1) | M1Bits[(M1Shifts[shift] + j) % M1Length];
                }
                _m1Templates[shift] = template;
            }

            var tPlus = new Complex[TLength];
            var tMinus = new Complex[TLength];
            for (var i = 0; i < TLength; i++)
            {
                var bit = (TrainingSequence >> (TLength - 1 - i)) & 1;
                tPlus[i] = new Complex(bit == 0 ? 1.0f : -1.0f, 0.0f);
                tMinus[i] = new Complex(bit == 0 ? -1.0f : 1.0f, 0.0f);
            }
            _trainingTargets[0] = tPlus;
            _trainingTargets[1] = tMinus;

            _matchedFilter = new ComplexFilter(MatchedFilter);
            _symbolSync = new SymbolSync(SamplesPerSymbol, SymbolSyncDelay, SymbolSyncPhases, 2, SymbolSyncBandwidth);
            _equalizer = new LmsEqualizer(EqualizerLength, EqualizerCutoff, EqualizerMu);
            _slicers[1] = new PskSlicer(1);
            _slicers[2] = new PskSlicer(2);
            _slicers[3] = new PskSlicer(3);
            for (var i = 0; i < 8; i++)
            {
                _deinterleavers[i] = new Deinterleaver(ModeSegments[i] * DataFrameLength * ModeArity[i] / Deinterleaver.RowCount, ModeColumnShift[i]);
            }
            _viterbi = new Viterbi27(MaxDataBits);
            _levels = UnsafeBuffer.Create(MaxBlockLength, sizeof(float));

            _framerState = FramerA1Search;
            FramerReset();
        }

        public static int ModeBitRate(int mode)
        {
            return SymbolRate * ModeArity[mode] / ModeCodeRate[mode] * DataFrameLength / (DataFrameLength + TLength);
        }

        public static bool ModeIsDoubleSlot(int mode)
        {
            return ModeSegments[mode] == DoubleSlotSegments;
        }

        // StateSearch, StatePreamble or StateFrame; read by the display.
        public int State
        {
            get
            {
                var state = _framerState;
                if (state == FramerA1Search)
                {
                    return StateSearch;
                }
                if (state <= FramerM2Skip)
                {
                    return StatePreamble;
                }
                return StateFrame;
            }
        }

        // dB re IQ amplitude 1.0; read by the display.
        public float NoiseLevel => 20.0f * MathF.Log10(_noiseFloor);

        // Drops the frame in progress and restarts the search (a gap in the input).
        public void Restart()
        {
            FramerReset();
            _symbolCount = 0;
            _costasPhase = 0.0;
            _costasRate = 0.0;
        }

        public void Process(Complex* block, int length)
        {
            if (length > MaxBlockLength)
            {
                throw new ArgumentOutOfRangeException("length");
            }

            var levels = (float*)_levels;
            var gain = _agcGain;
            var power = _agcPower;
            for (var i = 0; i < length; i++)
            {
                var y = block[i] * (float)gain;
                block[i] = y;
                power = (1.0 - AgcBandwidth) * power + AgcBandwidth * y.ModulusSquared();
                if (power > 1e-6)
                {
                    gain *= Math.Exp(-0.5 * AgcBandwidth * Math.Log(power));
                }
                if (gain > 1e6)
                {
                    gain = 1e6;
                }
                levels[i] = (float)(1.0 / gain);
            }
            _agcGain = gain;
            _agcPower = power;

            _matchedFilter.Process(block, length);

            for (var i = 0; i < length; i++)
            {
                if (_framerState == FramerA1Search)
                {
                    if (_noiseClock < NoiseFloorPeriod)
                    {
                        _noiseClock++;
                    }
                    else
                    {
                        _noiseClock = 0;
                        _noiseFloor = 0.65f * _noiseFloor + 0.35f * Math.Min(_noiseFloor, levels[i]) + 1e-6f;
                    }
                }

                var count = _symbolSync.Step(block[i], _syncOutput);
                for (var j = 0; j < count; j++)
                {
                    ProcessSymbol(_syncOutput[j], levels[i]);
                }
            }
        }

        private void ProcessSymbol(Complex sample, float level)
        {
            _costasPhase += _costasRate;
            if (_costasPhase > Math.PI)
            {
                _costasPhase -= 2.0 * Math.PI;
            }
            else if (_costasPhase < -Math.PI)
            {
                _costasPhase += 2.0 * Math.PI;
            }
            var r = sample * Complex.FromAngle(-_costasPhase);
            if (Math.Abs(_costasRate) > CostasResetRate && _framerState == FramerA1Search)
            {
                _costasPhase = 0.0;
                _costasRate = 0.0;
                _symbolSync.Reset();
            }

            _equalizer.Push(r);
            var odd = _oddOutput;
            _oddOutput = !odd;
            if (!odd)
            {
                return;
            }

            var s = _equalizer.Execute();
            if (_framerState == FramerTraining && _trainingIndex < TLength)
            {
                _equalizer.Step(_trainingTargets[_bitMask & 1][_trainingIndex], s);
                _trainingIndex++;
            }

            var slicer = _slicers[_currentArity];
            var bits = slicer.Demodulate(s);
            var error = slicer.PhaseError;
            if (error > 1.0f)
            {
                error = 1.0f;
            }
            else if (error < -1.0f)
            {
                error = -1.0f;
            }
            _costasPhase += CostasAlpha * error;
            _costasRate += CostasBeta * error;

            if (_symbolCount < MaxSymbolsWithoutFrame)
            {
                _symbolCount++;
            }
            if (_symbolCount >= MaxSymbolsWithoutFrame && _framerState == FramerA1Search)
            {
                _symbolCount = 0;
                _costasPhase = 0.0;
                _costasRate = 0.0;
                _symbolSync.Reset();
            }

            if (_samplerState == SamplerBits)
            {
                bits ^= _bitMask;
                for (var b = 0; b < _currentArity; b++)
                {
                    _bits = ((_bits << 1) | (uint)(bits & 1)) & SequenceMask;
                    bits >>= 1;
                }
            }
            else if (_samplerState == SamplerSymbols)
            {
                if (_storeInData)
                {
                    if (_dataStored < MaxDataSymbols)
                    {
                        _dataSymbols[_dataStored] = s;
                        _dataStored++;
                    }
                }
                else if (_trainingStored < TLength)
                {
                    _trainingSymbols[_trainingStored] = s;
                    _trainingStored++;
                }
            }

            if (_framerState > FramerA1Search)
            {
                _signalLevel = (_signalLevel * _frameSymbols + level) / (_frameSymbols + 1.0f);
                _frameSymbols += 1.0f;
            }

            if (_symbolsWanted > 1)
            {
                _symbolsWanted--;
                return;
            }

            switch (_framerState)
            {
                case FramerA1Search:
                    {
                        var corr = Correlation(_aTemplate, _bits);
                        if (Math.Abs(corr) > A1Threshold)
                        {
                            _bitMask = corr > 0.0f ? 0 : ~0;
                            _signalLevel = level;
                            _frameSymbols = 1.0f;
                            _symbolsWanted = ALength;
                            _searchRetries = 0;
                            _framerState = FramerA2Search;
                        }
                    }
                    break;

                case FramerA2Search:
                    {
                        var corr = Correlation(_aTemplate, _bits);
                        if (Math.Abs(corr) > A2Threshold)
                        {
                            _frameTicks = DateTime.UtcNow.Ticks - TimeSpan.TicksPerSecond * (PrekeyLength + 2 * ALength) / SymbolRate;
                            _frequencyError = (float)(_costasRate * SymbolRate / (2.0 * Math.PI));
                            _symbolsWanted = M1Length;
                            _searchRetries = 0;
                            _framerState = FramerM1Search;
                        }
                        else if (_searchRetries < MaxSearchRetries - 1)
                        {
                            _searchRetries++;
                        }
                        else
                        {
                            FramerReset();
                        }
                    }
                    break;

                case FramerM1Search:
                    {
                        var best = -1;
                        var bestCorr = 0.0f;
                        for (var i = 0; i < 8; i++)
                        {
                            var corr = Math.Abs(Correlation(_m1Templates[i], _bits));
                            if (corr > bestCorr)
                            {
                                bestCorr = corr;
                                best = i;
                            }
                        }
                        if (bestCorr > M1Threshold)
                        {
                            _mode = best;
                            _segmentCount = ModeSegments[best];
                            _dataArity = ModeArity[best];
                            _symbolsWanted = M2Length;
                            _searchRetries = 0;
                            _framerState = FramerM2Skip;
                            _samplerState = SamplerSkip;
                        }
                        else
                        {
                            FramerReset();
                        }
                    }
                    break;

                case FramerM2Skip:
                    _trainingStored = 0;
                    _symbolsWanted = TLength;
                    _trainingCount = PreambleTrainingCount;
                    _framerState = FramerTraining;
                    _samplerState = SamplerSymbols;
                    break;

                case FramerTraining:
                    CountTrainingErrors();
                    _trainingStored = 0;
                    if (_trainingCount > 1)
                    {
                        _trainingCount--;
                        _symbolsWanted = TLength;
                        _trainingIndex = 0;
                    }
                    else if (_segmentCount > 0)
                    {
                        _symbolsWanted = DataFrameLength / 2;
                        _framerState = FramerData1;
                        _currentArity = _dataArity;
                        _storeInData = true;
                    }
                    else
                    {
                        DecodeFrame();
                        FramerReset();
                        _symbolCount = 0;
                    }
                    break;

                case FramerData1:
                    _symbolsWanted = DataFrameLength / 2;
                    _framerState = FramerData2;
                    break;

                case FramerData2:
                    _segmentCount--;
                    _currentArity = 1;
                    _storeInData = false;
                    _framerState = FramerTraining;
                    _trainingCount = 1;
                    _symbolsWanted = TLength;
                    _trainingIndex = 0;
                    break;
            }
        }

        // 2 * (matching bits) / 127 - 1: +1 for the template, -1 for its inverse.
        private static float Correlation(UInt128 template, UInt128 bits)
        {
            var errors = (int)UInt128.PopCount((template ^ bits) & SequenceMask);
            return 2.0f * (ALength - errors) / ALength - 1.0f;
        }

        private void CountTrainingErrors()
        {
            var received = 0;
            var slicer = _slicers[1];
            for (var i = 0; i < _trainingStored; i++)
            {
                var bit = slicer.Demodulate(_trainingSymbols[i]) ^ (_bitMask & 1);
                received = (received << 1) | bit;
            }
            if (_trainingStored == TLength)
            {
                _trainingBitErrors += System.Numerics.BitOperations.PopCount((uint)(received ^ TrainingSequence));
                _trainingBits += TLength;
            }
        }

        private void FramerReset()
        {
            _framerState = FramerA1Search;
            _symbolsWanted = 1;
            _searchRetries = 0;
            _currentArity = 1;
            _trainingBits = 0;
            _trainingBitErrors = 0;
            _trainingIndex = 0;
            _storeInData = false;
            _equalizer.Reset();
            _dataStored = 0;
            _trainingStored = 0;
            for (var i = 0; i < 8; i++)
            {
                _deinterleavers[i].Reset();
            }
            _symbolSync.Reset();
            _samplerState = SamplerBits;
            _bitMask = 0;
        }

        private void DecodeFrame()
        {
            var mode = _mode;
            var symbolCount = ModeSegments[mode] * DataFrameLength;
            if (_dataStored != symbolCount)
            {
                return;
            }

            var arity = _dataArity;
            var slicer = _slicers[arity];
            var deinterleaver = _deinterleavers[mode];
            var inverted = (_bitMask & 1) != 0;
            var scramblerState = DescramblerInit;
            var scramblerPosition = 0;
            for (var i = 0; i < symbolCount; i++)
            {
                if (scramblerPosition == DescramblerLength)
                {
                    scramblerPosition = 0;
                    scramblerState = DescramblerInit;
                }
                scramblerPosition++;
                var scramblerBit = System.Numerics.BitOperations.PopCount((uint)(scramblerState & DescramblerTaps)) & 1;
                scramblerState = ((scramblerState << 1) | scramblerBit) & DescramblerMask;

                var symbol = _dataSymbols[i];
                if ((scramblerBit != 0) != inverted)
                {
                    symbol = symbol * -1.0f;
                }
                slicer.DemodulateSoft(symbol, _soft, 0);
                for (var j = 0; j < arity; j++)
                {
                    deinterleaver.Push(_soft[j]);
                }
            }

            var encodedBits = symbolCount * arity;
            var inputLength = encodedBits;
            if (ModeCodeRate[mode] == 4)
            {
                inputLength /= 2;
                for (var i = 0; i < inputLength; i++)
                {
                    var a = deinterleaver.Pop();
                    var b = deinterleaver.Pop();
                    _viterbiInput[i] = (byte)((a & b) + ((a ^ b) >> 1));
                }
            }
            else
            {
                for (var i = 0; i < inputLength; i++)
                {
                    _viterbiInput[i] = deinterleaver.Pop();
                }
            }

            var dataBits = inputLength / 2;
            var octets = (dataBits + 7) / 8;
            _viterbi.Decode(_viterbiInput, dataBits, _octets);
            for (var i = 0; i < octets; i++)
            {
                _octets[i] = ReverseBits(_octets[i]);
            }

            var info = new FrameInfo();
            info.UtcTicks = _frameTicks;
            info.Mode = mode;
            info.FrequencyError = _frequencyError;
            info.SignalLevel = 20.0f * MathF.Log10(Math.Max(_signalLevel, 1e-12f));
            info.NoiseLevel = 20.0f * MathF.Log10(_noiseFloor);
            info.TrainingBitErrors = _trainingBitErrors;
            info.TrainingBits = _trainingBits;
            _sink.FrameDecoded(_octets, octets, ref info);
        }

        private static byte ReverseBits(byte b)
        {
            var r = 0;
            for (var i = 0; i < 8; i++)
            {
                r = (r << 1) | ((b >> i) & 1);
            }
            return (byte)r;
        }

        public void Dispose()
        {
            _matchedFilter.Dispose();
            if (_levels != null)
            {
                _levels.Dispose();
                _levels = null;
            }
        }
    }
}
