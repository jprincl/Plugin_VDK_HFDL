using SDRSharp.Radio;
using System;
using System.Threading;

namespace SDRSharp.HFDL
{
    // PreIF hook. Process shifts the HFDL burst (centred CarrierOffset above the tuned frequency) to 0 Hz, resamples
    // it to HFDLDemodulator.SampleRate and writes it to a ring; the decoder worker demodulates it and writes every
    // decoded frame (header + octets) to a byte FIFO, which the UI reads.
    public unsafe class HFDLProcessor : IIQProcessor, IFrameSink, IDisposable
    {
        public const double CarrierOffset = 1440.0; // Hz above the published HFDL frequency (dumphfdl, hfdl.c)

        // The burst spans about CarrierOffset +/- 1200 Hz; PreIF is flat to 0.4 x its rate (docs\02-stream-hooks.md 2.4).
        public const double MinSampleRate = (CarrierOffset + 1200.0) / 0.4; // S/s

        private const int BlockLength = 540; // samples at 5400 S/s: 100 ms
        private const int SlotCount = 30; // 3 s of input
        private const int MaxFrameOctets = 1024;

        private double _sampleRate;
        private volatile bool _enabled;
        private volatile bool _rebuildNeeded = true;
        private volatile bool _rateTooLow;
        private volatile bool _gapPending;
        private volatile string _failure;
        private volatile int _overflows;
        private volatile int _framesDecoded;
        private long _frequency;
        private long _lastInputTime;
        private Oscillator _mixer;
        private IQResampler _resampler;
        private UnsafeBuffer _mixBuffer;
        private UnsafeBuffer _resampleBuffer;
        private double _resampleRatio;
        private ComplexCircularBuffer _ring;
        private FifoStream _frames;
        private HFDLDemodulator _demodulator;
        private Thread _workerThread;
        private readonly byte[] _record = new byte[sizeof(FrameRecordHeader) + MaxFrameOctets];

        public double SampleRate
        {
            get { return _sampleRate; }
            set
            {
                Interlocked.Exchange(ref _sampleRate, value);
                _rebuildNeeded = true;
            }
        }

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                if (value)
                {
                    if (!_enabled)
                    {
                        Start();
                        _enabled = true;
                    }
                }
                else
                {
                    _enabled = false;
                    if (_workerThread != null)
                    {
                        Stop();
                    }
                }
            }
        }

        // Hz, the VFO frequency, stored with each frame.
        public long Frequency
        {
            get { return Interlocked.Read(ref _frequency); }
            set
            {
                Interlocked.Exchange(ref _frequency, value);
            }
        }

        public string Failure => _failure;

        public bool RateTooLow => _rateTooLow;

        public long LastInputTime => Interlocked.Read(ref _lastInputTime);

        public int Overflows => _overflows;

        public int FramesDecoded => _framesDecoded;

        // HFDLDemodulator.State* of the running decoder, or -1 without one; display read.
        public int DemodulatorState
        {
            get
            {
                var demodulator = _demodulator;
                return demodulator != null ? demodulator.State : -1;
            }
        }

        // dB re IQ amplitude 1.0; display read.
        public float NoiseLevel
        {
            get
            {
                var demodulator = _demodulator;
                return demodulator != null ? demodulator.NoiseLevel : 0.0f;
            }
        }

        // The frames decoded since the enable, each a FrameRecordHeader and its octets; read on the UI thread.
        public FifoStream Frames => _frames;

        private void Start()
        {
            if (_workerThread != null)
            {
                Stop();
            }
            _failure = null;
            _gapPending = false;
            _overflows = 0;
            _framesDecoded = 0;
            if (_frames != null)
            {
                _frames.Dispose();
            }
            _frames = new FifoStream(BlockMode.None);
            _demodulator = new HFDLDemodulator(this);
            _ring = new ComplexCircularBuffer(BlockLength, SlotCount);
            _workerThread = new Thread(WorkerProc);
            _workerThread.Name = "HFDL Decoder";
            _workerThread.Start();
        }

        private void Stop()
        {
            _ring.Close();
            _workerThread.Join();
            _workerThread = null;
            _ring.Dispose();
            _demodulator.Dispose();
        }

        public void Process(Complex* buffer, int length)
        {
            if (_rebuildNeeded)
            {
                _rebuildNeeded = false;
                Rebuild();
            }

            Interlocked.Exchange(ref _lastInputTime, Environment.TickCount64);
            if (_rateTooLow || length <= 0)
            {
                return;
            }

            if (_mixBuffer == null || _mixBuffer.Length < length)
            {
                if (_mixBuffer != null)
                {
                    _mixBuffer.Dispose();
                }
                _mixBuffer = UnsafeBuffer.Create(length, sizeof(Complex));
            }
            var outLength = (int)Math.Ceiling((length + 1) * _resampleRatio) + 1;
            if (_resampleBuffer == null || _resampleBuffer.Length < outLength)
            {
                if (_resampleBuffer != null)
                {
                    _resampleBuffer.Dispose();
                }
                _resampleBuffer = UnsafeBuffer.Create(outLength, sizeof(Complex));
            }

            var mixPtr = (Complex*)_mixBuffer;
            var resamplePtr = (Complex*)_resampleBuffer;
            var mixer = _mixer;
            for (var i = 0; i < length; i++)
            {
                mixer.Tick();
                mixPtr[i] = buffer[i] * mixer.Phase;
            }

            var count = _resampler.Process(mixPtr, resamplePtr, length);
            if (count > 0 && !_ring.Write(resamplePtr, count, false))
            {
                _gapPending = true;
                if (_overflows < int.MaxValue)
                {
                    _overflows++;
                }
            }
        }

        private void Rebuild()
        {
            var sampleRate = _sampleRate;
            _rateTooLow = sampleRate < MinSampleRate;
            if (_rateTooLow)
            {
                return;
            }

            _mixer = new Oscillator();
            _mixer.SampleRate = sampleRate;
            _mixer.Frequency = -CarrierOffset;

            if (_resampler != null)
            {
                _resampler.Dispose();
            }
            _resampler = new IQResampler(sampleRate, HFDLDemodulator.SampleRate);
            _resampleRatio = _resampler.ActualSampleRate / sampleRate;
            _gapPending = true;
        }

        private void WorkerProc()
        {
            var ring = _ring;
            var demodulator = _demodulator;

            while (true)
            {
                var block = ring.Acquire();
                if (block == null)
                {
                    return;
                }

                try
                {
                    if (_gapPending)
                    {
                        _gapPending = false;
                        demodulator.Restart();
                    }
                    demodulator.Process(block, BlockLength);
                }
                catch (Exception ex)
                {
                    _failure = ex.Message;
                    _enabled = false;
                    return;
                }

                ring.Release();
            }
        }

        // Decoder worker thread: one record into the FIFO, no allocation after the FIFO's first blocks.
        public void FrameDecoded(byte[] data, int length, ref FrameInfo info)
        {
            if (length > MaxFrameOctets)
            {
                length = MaxFrameOctets;
            }
            var header = new FrameRecordHeader();
            header.UtcTicks = info.UtcTicks;
            header.Frequency = Frequency;
            header.FrequencyError = info.FrequencyError;
            header.SignalLevel = info.SignalLevel;
            header.NoiseLevel = info.NoiseLevel;
            header.Length = length;
            header.Mode = info.Mode;
            header.TrainingBitErrors = info.TrainingBitErrors;
            header.TrainingBits = info.TrainingBits;

            fixed (byte* recordPtr = _record)
            {
                *(FrameRecordHeader*)recordPtr = header;
                fixed (byte* dataPtr = data)
                {
                    Utils.Memcpy(recordPtr + sizeof(FrameRecordHeader), dataPtr, length);
                }
                _frames.Write(recordPtr, sizeof(FrameRecordHeader) + length);
            }

            if (_framesDecoded < int.MaxValue)
            {
                _framesDecoded++;
            }
        }

        public void Dispose()
        {
            Enabled = false;
            if (_resampler != null)
            {
                _resampler.Dispose();
                _resampler = null;
            }
            if (_mixBuffer != null)
            {
                _mixBuffer.Dispose();
                _mixBuffer = null;
            }
            if (_resampleBuffer != null)
            {
                _resampleBuffer.Dispose();
                _resampleBuffer = null;
            }
            if (_frames != null)
            {
                _frames.Dispose();
            }
        }
    }
}
