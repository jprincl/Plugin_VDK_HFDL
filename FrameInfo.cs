namespace SDRSharp.HFDL
{
    // Physical-layer facts about one received frame, filled by the demodulator when the frame ends.
    public struct FrameInfo
    {
        public long UtcTicks;          // DateTime.UtcNow.Ticks when the A2 sequence was found
        public int Mode;               // 0 .. 7: index into HFDLDemodulator.Modes (rate, interleaver length)
        public float FrequencyError;   // Hz, carrier offset measured by the carrier loop
        public float SignalLevel;      // dB re IQ amplitude 1.0, average over the frame
        public float NoiseLevel;       // dB re IQ amplitude 1.0, estimated between frames
        public int TrainingBitErrors;  // training sequence bits received wrong in this frame
        public int TrainingBits;       // training sequence bits received in this frame
    }

    public interface IFrameSink
    {
        // data: the decoded frame, length octets; called on the decoder's thread.
        void FrameDecoded(byte[] data, int length, ref FrameInfo info);
    }
}
