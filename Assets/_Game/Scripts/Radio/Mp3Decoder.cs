using System;
using System.IO;
using NLayer;

namespace CityGame.Radio
{
    /// <summary>
    /// Bytes in, sound out: finds the frames in a stream of mp3 bytes that can start anywhere, skips ID3 tags and rubbish, and decodes them.
    /// After the first frames it makes no garbage, unless the data is damaged.
    /// </summary>
    public sealed class Mp3Decoder
    {
        private const int BufferBytes = 64 * 1024;
        private const int TagBytes = 10;
        private const int FoundFrames = 2;

        private readonly byte[] buffer = new byte[BufferBytes];
        private readonly Mp3Frame frame = new Mp3Frame();
        private readonly MpegFrameDecoder decoder = new MpegFrameDecoder();
        private readonly float[] samples = new float[2304];
        private int start;
        private int end;
        private long skipTag;
        private bool synced;

        /// <summary>The last frame's sound, channels after each other per sample.</summary>
        public float[] Samples => samples;

        public int Channels { get; private set; }
        public int SampleRate { get; private set; }

        /// <summary>Frames decoded so far, and bytes passed over because they were no sound.</summary>
        public long Frames { get; private set; }
        public long Rubbish { get; private set; }

        public int Room => BufferBytes - (end - start);

        public void Add(byte[] data, int offset, int count)
        {
            if (count > Room)
            {
                throw new ArgumentException("Decode what is there first.");
            }
            if (end + count > BufferBytes)
            {
                Buffer.BlockCopy(buffer, start, buffer, 0, end - start);
                end -= start;
                start = 0;
            }
            Buffer.BlockCopy(data, offset, buffer, end, count);
            end += count;
        }

        /// <summary>Forgets half frames and the past, for a new connection.</summary>
        public void Reset()
        {
            start = end = 0;
            skipTag = 0;
            synced = false;
            decoder.Reset();
        }

        /// <summary>Decodes the next frame. Returns the number of samples per channel in <see cref="Samples"/>, or 0 when more bytes are needed.</summary>
        /// <param name="last">No more bytes will come: the last frame does not have to be followed by another.</param>
        public int Next(bool last = false)
        {
            while (true)
            {
                if (skipTag > 0)
                {
                    int skip = (int)Math.Min(skipTag, end - start);
                    start += skip;
                    skipTag -= skip;
                }
                if (end - start < TagBytes || skipTag > 0)
                {
                    return 0;
                }
                if (buffer[start] == 'I' && buffer[start + 1] == 'D' && buffer[start + 2] == '3')
                {
                    skipTag = TagBytes + ((buffer[start + 6] & 0x7F) << 21 | (buffer[start + 7] & 0x7F) << 14 | (buffer[start + 8] & 0x7F) << 7 | buffer[start + 9] & 0x7F);
                    continue;
                }
                if (!frame.TryHeader(buffer, start))
                {
                    Skip();
                    continue;
                }
                int next = start + frame.FrameLength;
                if (!synced)
                {
                    // The same bytes can occur in the middle of a frame: only believe it when another frame follows.
                    if (next + Mp3Frame.HeaderBytes > end)
                    {
                        if (!last || next > end)
                        {
                            return 0;
                        }
                    }
                    else if (!Mp3Frame.SameStream(buffer, start, next))
                    {
                        Skip();
                        continue;
                    }
                }
                else if (next > end)
                {
                    return 0;
                }
                int count = Decode();
                start = next;
                synced = true;
                if (count > 0)
                {
                    return count;
                }
            }
        }

        private int Decode()
        {
            int total;
            try
            {
                total = decoder.DecodeFrame(frame, samples, 0);
            }
            catch (Exception e) when (e is InvalidDataException || e is IndexOutOfRangeException || e is ArgumentException)
            {
                // Damaged, or the first frame after joining in the middle: silence for this one.
                decoder.Reset();
                total = frame.SampleCount * frame.Channels;
                Array.Clear(samples, 0, total);
            }
            Channels = frame.Channels;
            SampleRate = frame.SampleRate;
            Frames++;
            return total / frame.Channels;
        }

        private void Skip()
        {
            synced = false;
            start++;
            Rubbish++;
        }

        /// <summary>These first bytes look like mp3: an ID3 tag, or frames that follow each other.</summary>
        public static bool LooksLikeMp3(byte[] data, int count)
        {
            if (count >= 3 && data[0] == 'I' && data[1] == 'D' && data[2] == '3')
            {
                return true;
            }
            Mp3Frame test = new Mp3Frame();
            for (int i = 0; i + Mp3Frame.HeaderBytes <= count; i++)
            {
                int at = i;
                int found = 0;
                while (at + Mp3Frame.HeaderBytes <= count && test.TryHeader(data, at) && (found == 0 || Mp3Frame.SameStream(data, i, at)))
                {
                    found++;
                    at += test.FrameLength;
                }
                if (found >= FoundFrames)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
