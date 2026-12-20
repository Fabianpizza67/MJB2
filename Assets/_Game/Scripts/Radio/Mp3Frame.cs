using System;
using NLayer;

namespace CityGame.Radio
{
    /// <summary>One frame inside a buffer, in the form the decoder wants. The same object is used for every frame, so playing makes no garbage.</summary>
    public sealed class Mp3Frame : IMpegFrame
    {
        public const int HeaderBytes = 4;
        private static readonly int[] Rates = { 44100, 48000, 32000 };
        private static readonly int[][] KiloBits =
        {
            new[] { 0, 32, 64, 96, 128, 160, 192, 224, 256, 288, 320, 352, 384, 416, 448 },
            new[] { 0, 32, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 384 },
            new[] { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320 },
            new[] { 0, 32, 48, 56, 64, 80, 96, 112, 128, 144, 160, 176, 192, 224, 256 },
            new[] { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160 }
        };

        private byte[] data;
        private int start;
        private int at;
        private int end;
        private uint bucket;
        private int bits;

        public int SampleRate { get; private set; }
        public int SampleRateIndex { get; private set; }
        public int FrameLength { get; private set; }
        public int BitRate { get; private set; }
        public MpegVersion Version { get; private set; }
        public MpegLayer Layer { get; private set; }
        public MpegChannelMode ChannelMode { get; private set; }
        public int ChannelModeExtension { get; private set; }
        public int SampleCount { get; private set; }
        public int BitRateIndex { get; private set; }
        public bool IsCopyrighted { get; private set; }
        public bool HasCrc { get; private set; }
        public bool IsCorrupted => false;

        public int Channels => ChannelMode == MpegChannelMode.Mono ? 1 : 2;

        /// <summary>Reads the four header bytes. False when this is not the start of a frame.</summary>
        public bool TryHeader(byte[] buffer, int offset)
        {
            int b1 = buffer[offset + 1];
            int b2 = buffer[offset + 2];
            int b3 = buffer[offset + 3];
            int version = (b1 >> 3) & 3;
            int layer = (b1 >> 1) & 3;
            BitRateIndex = b2 >> 4;
            SampleRateIndex = (b2 >> 2) & 3;
            // Layer 0 is AAC; bit rate 0 ("free") is not used by radio stations and has no length in the header.
            if (buffer[offset] != 0xFF || (b1 & 0xE0) != 0xE0 || version == 1 || layer == 0 || BitRateIndex == 0 || BitRateIndex == 15 || SampleRateIndex == 3)
            {
                return false;
            }
            Version = version == 3 ? MpegVersion.Version1 : version == 2 ? MpegVersion.Version2 : MpegVersion.Version25;
            Layer = (MpegLayer)(4 - layer);
            HasCrc = (b1 & 1) == 0;
            SampleRate = Rates[SampleRateIndex] >> (Version == MpegVersion.Version1 ? 0 : Version == MpegVersion.Version2 ? 1 : 2);
            int table = Version == MpegVersion.Version1 ? (int)Layer - 1 : Layer == MpegLayer.LayerI ? 3 : 4;
            BitRate = KiloBits[table][BitRateIndex] * 1000;
            int padding = (b2 >> 1) & 1;
            SampleCount = Layer == MpegLayer.LayerI ? 384 : Layer == MpegLayer.LayerIII && Version != MpegVersion.Version1 ? 576 : 1152;
            FrameLength = Layer == MpegLayer.LayerI ? (12 * BitRate / SampleRate + padding) * 4 : SampleCount / 8 * BitRate / SampleRate + padding;
            ChannelMode = (MpegChannelMode)(b3 >> 6);
            ChannelModeExtension = (b3 >> 4) & 3;
            IsCopyrighted = (b3 & 8) != 0;
            data = buffer;
            start = offset;
            end = offset + FrameLength;
            Reset();
            return true;
        }

        /// <summary>The second header belongs to the same stream: version, layer and sample rate never change halfway.</summary>
        public static bool SameStream(byte[] buffer, int first, int second)
        {
            return buffer[second] == 0xFF && (buffer[first + 1] & 0xFE) == (buffer[second + 1] & 0xFE) && (buffer[first + 2] & 0x0C) == (buffer[second + 2] & 0x0C);
        }

        public void Reset()
        {
            at = start + HeaderBytes + (HasCrc ? 2 : 0);
            bucket = 0;
            bits = 0;
        }

        public int ReadBits(int bitCount)
        {
            int result = 0;
            while (bitCount > 0)
            {
                if (bits == 0)
                {
                    if (at >= end)
                    {
                        return -1;
                    }
                    bucket = data[at++];
                    bits = 8;
                }
                int take = Math.Min(bits, bitCount);
                bits -= take;
                result = (result << take) | (int)((bucket >> bits) & ((1u << take) - 1u));
                bitCount -= take;
            }
            return result;
        }
    }
}
