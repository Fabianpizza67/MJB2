using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CityGame.Core.EditorTools;
using CityGame.Vehicles.Screens;
using UnityEditor;
using UnityEngine;

namespace CityGame.Radio.EditorTools
{
    /// <summary>The parts of the radio one by one: decoder, titles in the stream, sample rates, links, the station list. No network.</summary>
    public static partial class SelfTestsRadio
    {
        private const string Folder = "Assets/_Game/Scripts/Radio/Editor/TestData/";
        private const int Rate = 48000;

        public static void Run()
        {
            Decoder();
            Garbage();
            Titles();
            Rates();
            Ring();
            Links();
            Stations();
            Network();
            Live();
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "radio: " + what);
        }

        /// <summary>Two seconds of a test tone, made for this test: 440 Hz left and 1000 Hz right, or 440 Hz mono at a low rate.</summary>
        private static byte[] Tone(string name)
        {
            return AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + name + ".bytes").bytes;
        }

        private static byte[] Join(params byte[][] parts)
        {
            MemoryStream all = new MemoryStream();
            foreach (byte[] part in parts)
            {
                all.Write(part, 0, part.Length);
            }
            return all.ToArray();
        }

        private static List<float> DecodeAll(byte[] data, int step, out Mp3Decoder decoder)
        {
            decoder = new Mp3Decoder();
            List<float> sound = new List<float>();
            for (int at = 0; at < data.Length; at += step)
            {
                bool last = at + step >= data.Length;
                decoder.Add(data, at, Math.Min(step, data.Length - at));
                for (int n = decoder.Next(last); n > 0; n = decoder.Next(last))
                {
                    for (int i = 0; i < n * decoder.Channels; i++)
                    {
                        sound.Add(decoder.Samples[i]);
                    }
                }
            }
            return sound;
        }

        /// <summary>How much of one frequency is in the sound (the size of that sine), away from the soft start.</summary>
        private static float Level(IReadOnlyList<float> sound, int channel, int channels, int rate, float frequency)
        {
            int from = rate / 4;
            int count = Math.Min(rate, sound.Count / channels - from);
            double a = 0.0;
            double b = 0.0;
            for (int i = 0; i < count; i++)
            {
                double phase = 2.0 * Math.PI * frequency * i / rate;
                a += sound[(from + i) * channels + channel] * Math.Cos(phase);
                b += sound[(from + i) * channels + channel] * Math.Sin(phase);
            }
            return (float)(2.0 * Math.Sqrt(a * a + b * b) / Math.Max(1, count));
        }

        private static void Decoder()
        {
            const float size = 12000f / 32768f;
            byte[] stereo = Tone("tone-44-stereo");
            List<float> whole = DecodeAll(stereo, 4096, out Mp3Decoder d);
            float left = Level(whole, 0, 2, 44100, 440f);
            float right = Level(whole, 1, 2, 44100, 1000f);
            Check(d.SampleRate == 44100 && d.Channels == 2 && whole.Count >= 2 * 2 * 44100, "stereo mp3: rate, channels and length (" + d.SampleRate + ", " + d.Channels + ", " + whole.Count + ")");
            Check(Mathf.Abs(left - size) < 0.02f && Mathf.Abs(right - size) < 0.02f, "stereo mp3: the right tones at the right volume (" + left + ", " + right + ")");
            Check(Level(whole, 0, 2, 44100, 1000f) < 0.01f && Level(whole, 1, 2, 44100, 440f) < 0.01f, "stereo mp3: left and right are not mixed up");
            List<float> mono = DecodeAll(Tone("tone-22-mono"), 4096, out d);
            Check(d.SampleRate == 22050 && d.Channels == 1 && Mathf.Abs(Level(mono, 0, 1, 22050, 440f) - size) < 0.02f, "mono mp3 with a low sample rate");
            bool same = true;
            foreach (int step in new[] { 1, 7, 417, 1000 })
            {
                List<float> pieces = DecodeAll(stereo, step, out _);
                same &= pieces.Count == whole.Count && Mathf.Abs(pieces[50000] - whole[50000]) < 1e-6f;
            }
            Check(same, "the size of the pieces that arrive makes no difference");
            byte[] tag = new byte[300];
            Encoding.ASCII.GetBytes("ID3").CopyTo(tag, 0);
            tag[8] = 2;
            tag[9] = 34;
            for (int i = 10; i < tag.Length; i++)
            {
                tag[i] = 0xFF;
            }
            Check(DecodeAll(Join(tag, stereo), 999, out d).Count == whole.Count && d.Rubbish == 0, "an ID3 tag is skipped");
            byte[] middle = new byte[stereo.Length - 5000];
            Buffer.BlockCopy(stereo, 5000, middle, 0, middle.Length);
            List<float> joined = DecodeAll(middle, 1000, out d);
            Check(d.Frames > 50 && Mathf.Abs(Level(joined, 0, 2, 44100, 440f) - size) < 0.02f, "joining in the middle of a frame, like live radio");
            byte[] damaged = (byte[])stereo.Clone();
            System.Random random = new System.Random(5);
            for (int i = 8000; i < 12000; i++)
            {
                damaged[i] = (byte)random.Next(256);
            }
            List<float> rest = DecodeAll(damaged, 1000, out d);
            Check(d.Frames > 50 && rest.TrueForAll(v => !float.IsNaN(v) && !float.IsInfinity(v)), "damaged data does not stop it");
            byte[] noise = new byte[200000];
            random.NextBytes(noise);
            DecodeAll(noise, 5000, out d);
            Check(d.Frames < 10 && !Mp3Decoder.LooksLikeMp3(Encoding.ASCII.GetBytes(new string('x', 5000)), 5000), "rubbish is not taken for sound (" + d.Frames + " frames)");
        }

        private static void Garbage()
        {
            byte[] tone = Tone("tone-44-stereo");
            Mp3Decoder decoder = new Mp3Decoder();
            Resampler resampler = new Resampler();
            SampleRing ring = new SampleRing(Rate);
            float[] output = new float[2 * Resampler.MaxOutput(1152, 8000, Rate)];
            float[] card = new float[2048];
            long before = 0;
            for (int round = 0; round < 12; round++)
            {
                if (round == 2)
                {
                    GC.Collect();
                    before = GC.GetTotalMemory(false);
                }
                for (int at = 0; at < tone.Length; at += 4096)
                {
                    decoder.Add(tone, at, Math.Min(4096, tone.Length - at));
                    for (int n = decoder.Next(); n > 0; n = decoder.Next())
                    {
                        ring.Write(output, resampler.Run(decoder.Samples, n, decoder.Channels, decoder.SampleRate, Rate, output));
                        while (ring.Ready > 1024)
                        {
                            ring.Mix(card, 2, 1f, 1f);
                        }
                    }
                }
            }
            long made = GC.GetTotalMemory(false) - before;
            Check(made < 256 * 1024, "twenty seconds of playing (900 frames) make next to no garbage (" + made + " bytes)");
        }

        private static void Titles()
        {
            System.Random random = new System.Random(3);
            byte[] sound = new byte[5000];
            random.NextBytes(sound);
            byte[] mixed = WithTitles(sound, 700);
            bool right = true;
            foreach (int step in new[] { 1, 16, 699, 701, 3000, 9000 })
            {
                IcyFilter filter = new IcyFilter(700);
                MemoryStream got = new MemoryStream();
                for (int at = 0; at < mixed.Length; at += step)
                {
                    byte[] piece = new byte[Math.Min(step, mixed.Length - at)];
                    Buffer.BlockCopy(mixed, at, piece, 0, piece.Length);
                    got.Write(piece, 0, filter.Clean(piece, piece.Length));
                }
                right &= Convert.ToBase64String(got.ToArray()) == Convert.ToBase64String(sound);
            }
            Check(right, "song titles in the stream are taken out, however it is cut");
            Check(new IcyFilter(0).Clean(mixed, 100) == 100, "a stream without titles is left alone");
        }

        private static byte[] WithTitles(byte[] sound, int every)
        {
            MemoryStream mixed = new MemoryStream();
            for (int at = 0; at < sound.Length; at += every)
            {
                int count = Math.Min(every, sound.Length - at);
                mixed.Write(sound, at, count);
                if (count == every)
                {
                    bool empty = at / every % 3 == 1;
                    byte[] title = Encoding.ASCII.GetBytes(empty ? string.Empty : "StreamTitle='Test';".PadRight(32, '\0'));
                    mixed.WriteByte((byte)(title.Length / 16));
                    mixed.Write(title, 0, title.Length);
                }
            }
            return mixed.ToArray();
        }

        private static void Rates()
        {
            foreach (int from in new[] { 22050, 44100, 48000 })
            {
                Resampler resampler = new Resampler();
                float[] block = new float[450];
                float[] output = new float[2 * Resampler.MaxOutput(450, from, Rate)];
                List<float> all = new List<float>();
                for (int start = 0; start < from * 2; start += 450)
                {
                    for (int i = 0; i < 450; i++)
                    {
                        block[i] = 0.5f * Mathf.Sin((float)(2.0 * Math.PI * 1000.0 * (start + i) / from));
                    }
                    int pairs = resampler.Run(block, 450, 1, from, Rate, output);
                    for (int i = 0; i < pairs * 2; i++)
                    {
                        all.Add(output[i]);
                    }
                }
                float tone = Level(all, 0, 2, Rate, 1000f);
                Check(Math.Abs(all.Count / 2 - Rate * 2) < 1000 && Mathf.Abs(tone - 0.5f) < 0.01f && Mathf.Abs(Level(all, 1, 2, Rate, 1000f) - tone) < 0.001f,
                    "from " + from + " to " + Rate + " Hz: same length, pitch and volume (" + all.Count / 2 + ", " + tone + ")");
            }
        }

        private static void Ring()
        {
            SampleRing ring = new SampleRing(100);
            float[] data = new float[60];
            float[] card = new float[40];
            bool right = true;
            int wrote = 0;
            int read = 0;
            for (int round = 0; round < 50; round++)
            {
                while (ring.Room >= 30)
                {
                    for (int i = 0; i < 60; i++)
                    {
                        data[i] = wrote++;
                    }
                    ring.Write(data, 30);
                }
                Array.Clear(card, 0, card.Length);
                ring.Mix(card, 2, 1f, 1f);
                for (int i = 0; i < card.Length; i++)
                {
                    right &= card[i] == read++;
                }
            }
            Check(right, "what goes into the buffer comes out in order, also around its end");
            float[] surround = new float[6 * 5];
            ring.Mix(surround, 6, 1f, 1f);
            Check(surround[1] == surround[0] + 1f && surround[2] == 0f && surround[6] == surround[0] + 2f, "more than two speakers: only the front two");
            ring.Clear();
            Check(ring.Ready == 0 && ring.Mix(card, 2, 1f, 1f) == 0, "empty is silence, not an error");
        }

        private static LinkKind Judge(string type, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            return RadioLink.Judge(type, bytes, bytes.Length, true);
        }

        private static void Links()
        {
            byte[] tone = Tone("tone-44-stereo");
            Check(RadioLink.Judge("application/octet-stream", tone, 8000, false) == LinkKind.Mp3 && RadioLink.Judge("audio/mpeg", tone, 100, false) == LinkKind.NeedsMore, "mp3 is known by its frames");
            Check(Judge("audio/ogg", "OggS....") == LinkKind.Ogg, "ogg is known");
            byte[] aac = new byte[400];
            for (int i = 0; i < 400; i += 100)
            {
                new byte[] { 0xFF, 0xF1, 0x50, 0x80, 0x0C, 0x9F }.CopyTo(aac, i);
            }
            Check(RadioLink.Judge("", aac, 400, false) == LinkKind.Aac && Judge("audio/aacp", "x") == LinkKind.Aac, "AAC is known by its frames and by its name");
            const string hls = "#EXTM3U\n#EXT-X-VERSION:3\n#EXT-X-STREAM-INF:BANDWIDTH=1\nlist.m3u8\n";
            Check(Judge("application/vnd.apple.mpegurl", hls) == LinkKind.Hls, "HLS is known");
            Check(Judge("text/html", "<html>no https://example.com/a.mp3</html>") == LinkKind.Other && Judge("", "") == LinkKind.Other, "a web page is not a station");
            const string pls = "[playlist]\r\nnumberofentries=2\r\nTitle1=x\r\nFile1=https://a.example.com/one\r\nFile2=https://a.example.com/two\r\n";
            Check(Judge("audio/x-scpls", pls) == LinkKind.Playlist && RadioLink.FirstAddress(pls, null).AbsoluteUri == "https://a.example.com/one", "a .pls list gives its first address");
            Check(Judge("audio/x-mpegurl", "/live\n") == LinkKind.Playlist, "a list with only a relative address is a list too");
            Uri from = new Uri("https://a.example.com/lists/x.m3u");
            Check(RadioLink.FirstAddress("#EXTM3U\r\n#EXTINF:-1,Name\r\nhttp://b.example.com:8000/live\r\n", from).AbsoluteUri == "http://b.example.com:8000/live", "an .m3u list gives its first address");
            Check(RadioLink.FirstAddress("song.mp3", from).AbsoluteUri == "https://a.example.com/lists/song.mp3" && RadioLink.FirstAddress("file:///c:/x.mp3\nC:\\x.mp3", from) == null,
                "a list can have addresses without a host, but never files of this computer");
        }

        private static void Stations()
        {
            List<RadioStations.Entry> list = RadioStations.Parse("\uFEFF# note\r\nOne | https://a.example.com/1\r\n\r\nno link\r\nBad | file:///c:/x\r\n | https://a.example.com/2\r\nTwo|http://a.example.com/3");
            Check(list.Count == 2 && list[0].name == "One" && list[1].link == "http://a.example.com/3", "the station file: notes, empty lines and mistakes are skipped");
            Check(RadioStations.All.Count >= 5, "there are built-in stations (" + RadioStations.All.Count + ")");
            Check(RadioStations.All.TrueForAll(s => Phones.UI.PhoneRadio.Check(s.link, out _) != null), "every built-in link is a web link");
            Check(CarRadioPage.After(-1, 1, 4) == 0 && CarRadioPage.After(-1, -1, 4) == 3 && CarRadioPage.After(3, 1, 4) == 0 && CarRadioPage.After(0, -1, 4) == 3, "next and previous go around the end");
        }
    }
}
