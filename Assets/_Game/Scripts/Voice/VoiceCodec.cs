using System;
using Concentus;
using Concentus.Enums;
using Concentus.Structs;

namespace CityGame.Voice
{
    /// <summary>Opus for voice: mono, 16 kHz (wideband), 20 ms frames, about 18 kbit/s. Buffers are reused, nothing is made per frame.</summary>
    public sealed class VoiceEncoder
    {
        private readonly OpusEncoder encoder;
        private readonly byte[] output = new byte[VoiceFormat.MaxPacket];

        public VoiceEncoder(int bitrate = VoiceFormat.Bitrate)
        {
            encoder = new OpusEncoder(VoiceFormat.SampleRate, 1, OpusApplication.OPUS_APPLICATION_VOIP)
            {
                Bitrate = bitrate,
                UseVBR = true,
                Complexity = 4,
                UseInbandFEC = true,
                PacketLossPercent = 8,
                SignalType = OpusSignal.OPUS_SIGNAL_VOICE,
                MaxBandwidth = OpusBandwidth.OPUS_BANDWIDTH_WIDEBAND
            };
        }

        /// <summary>Encodes one frame (320 samples from <paramref name="offset"/>) into <paramref name="packet"/>. Returns the length.</summary>
        public int Encode(float[] frame, int offset, byte[] packet)
        {
            int length = encoder.Encode(new ReadOnlySpan<float>(frame, offset, VoiceFormat.FrameSamples), VoiceFormat.FrameSamples, new Span<byte>(output), output.Length);
            if (length < 0)
            {
                return 0;
            }
            Buffer.BlockCopy(output, 0, packet, 0, length);
            return length;
        }

        public void Reset()
        {
            encoder.ResetState();
        }
    }

    public sealed class VoiceDecoder
    {
        private readonly OpusDecoder decoder = new OpusDecoder(VoiceFormat.SampleRate, 1);

        /// <summary>Decodes a packet into 320 samples. With <paramref name="fec"/> the packet is the one after a lost one and gives the lost frame.</summary>
        public bool Decode(byte[] packet, int length, bool fec, float[] frame, int offset)
        {
            try
            {
                int made = decoder.Decode(new ReadOnlySpan<byte>(packet, 0, length), new Span<float>(frame, offset, VoiceFormat.FrameSamples), VoiceFormat.FrameSamples, fec);
                return made == VoiceFormat.FrameSamples;
            }
            catch (OpusException)
            {
                return false;
            }
        }

        /// <summary>A frame that never came: the decoder makes up something that fits what came before.</summary>
        public void Conceal(float[] frame, int offset)
        {
            try
            {
                decoder.Decode(ReadOnlySpan<byte>.Empty, new Span<float>(frame, offset, VoiceFormat.FrameSamples), VoiceFormat.FrameSamples, false);
            }
            catch (OpusException)
            {
                Array.Clear(frame, offset, VoiceFormat.FrameSamples);
            }
        }

        public void Reset()
        {
            decoder.ResetState();
        }
    }
}
