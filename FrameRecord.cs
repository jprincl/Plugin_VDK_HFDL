using System.Runtime.InteropServices;

namespace SDRSharp.HFDL
{
    // Header written before each decoded frame in the processor's frame FIFO; Length octets of the frame follow.
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct FrameRecordHeader
    {
        public long UtcTicks;          // DateTime ticks, UTC
        public long Frequency;         // Hz, the VFO frequency when the frame was decoded
        public float FrequencyError;   // Hz
        public float SignalLevel;      // dB re IQ amplitude 1.0
        public float NoiseLevel;       // dB re IQ amplitude 1.0
        public int Length;             // octets that follow
        public int Mode;               // 0 .. 7, HFDLDemodulator mode index
        public int TrainingBitErrors;
        public int TrainingBits;
    }
}
