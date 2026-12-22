using System;
using System.Collections.Generic;
using CityGame.Server;
using CityGame.Settings;
using UnityEngine;
using static CityGame.Core.EditorTools.SelfTests;

namespace CityGame.Voice.EditorTools
{
    public static partial class SelfTestsVoice
    {
        private sealed class Crowd
        {
            public readonly VoiceRouter router = new VoiceRouter(new VoiceSettingsOnServer());
            public readonly VoiceTarget[] targets = new VoiceTarget[64];
            public float now = 10f;

            public VoicePeer Add(ulong id, float x, float z = 0f)
            {
                VoicePeer peer = router.Add(id, (long)id + 100, "p" + id);
                peer.head = new Vector3(x, 1.6f, z);
                return peer;
            }

            public HashSet<ulong> Send(VoicePeer from, byte flags = VoiceUp.NearFlag, int bytes = 40)
            {
                now += 0.02f;
                int n = router.Route(from, flags, bytes, now, targets);
                HashSet<ulong> set = new HashSet<ulong>();
                for (int i = 0; i < n; i++)
                {
                    set.Add(targets[i].listener.clientId);
                }
                return set;
            }
        }

        private static void Relay()
        {
            Crowd c = new Crowd();
            VoicePeer talker = c.Add(1, 0f);
            c.Add(2, 5f);
            c.Add(3, 24.9f);
            c.Add(4, 25.5f);
            c.Add(5, 60f);
            HashSet<ulong> heard = c.Send(talker);
            Check(heard.Contains(2) && heard.Contains(3), "relay: people within 25 metres get the voice");
            Check(!heard.Contains(4) && !heard.Contains(5), "relay: people farther than 25 metres do not");
            Check(!heard.Contains(1), "relay: the talker does not get their own voice");
            c.router.Find(2).muted.Add(talker.accountId);
            heard = c.Send(talker);
            Check(!heard.Contains(2) && heard.Contains(3), "relay: somebody who muted the talker does not get it, others do");
            talker.serverMuted = true;
            Check(c.Send(talker).Count == 0, "relay: a voice that moderators muted goes to nobody");
            talker.serverMuted = false;
            c.router.Settings = new VoiceSettingsOnServer { enabled = false };
            Check(c.Send(talker).Count == 0, "relay: voice_enabled false stops everything");
            c.router.Settings = new VoiceSettingsOnServer { rangeMetres = 40f };
            Check(c.Send(talker).Contains(4), "relay: a larger voice_range_m reaches farther");

            Crowd many = new Crowd();
            many.Add(100, 0f);
            VoicePeer[] talkers = new VoicePeer[12];
            for (int i = 0; i < talkers.Length; i++)
            {
                talkers[i] = many.Add((ulong)(i + 1), 2f + i * 1.5f);
            }
            int[] counts = new int[12];
            for (int round = 0; round < 10; round++)
            {
                for (int i = 0; i < talkers.Length; i++)
                {
                    counts[i] += many.Send(talkers[i]).Contains(100) ? 1 : 0;
                }
            }
            int heardNear = 0, heardFar = 0;
            for (int i = 0; i < 12; i++)
            {
                if (counts[i] > 0)
                {
                    if (i < 8) { heardNear++; } else { heardFar++; }
                }
            }
            Check(heardNear == 8 && heardFar == 0, "relay: of 12 talkers a listener hears only the 8 nearest (near " + heardNear + ", far " + heardFar + ")");

            Crowd few = new Crowd();
            few.router.Settings = new VoiceSettingsOnServer { maxTalkers = 3 };
            few.Add(100, 0f);
            VoicePeer[] five = new VoicePeer[5];
            for (int i = 0; i < 5; i++)
            {
                five[i] = few.Add((ulong)(i + 1), 3f + i);
            }
            for (int round = 0; round < 5; round++)
            {
                for (int i = 4; i >= 0; i--)
                {
                    few.Send(five[i]);
                }
            }
            HashSet<ulong> chosen = new HashSet<ulong>();
            for (int i = 0; i < 5; i++)
            {
                if (few.Send(five[i]).Contains(100))
                {
                    chosen.Add(five[i].clientId);
                }
            }
            Check(chosen.Count == 3 && chosen.Contains(1) && chosen.Contains(2) && chosen.Contains(3), "relay: voice_max_talkers_per_listener 3 gives the three nearest (" + chosen.Count + ")");

            Crowd spam = new Crowd();
            VoicePeer spammer = spam.Add(1, 0f);
            spam.Add(2, 3f);
            int through = 0;
            for (int i = 0; i < 100; i++)
            {
                spam.now += 0.001f;
                through += spam.router.Route(spammer, VoiceUp.NearFlag, 150, spam.now, spam.targets) > 0 ? 1 : 0;
            }
            Check(through < 60, "relay: 100 big packets in a tenth of a second are about half refused (the budget is one second of the cap) (" + through + " went through)");
            Crowd normal = new Crowd();
            VoicePeer speaker = normal.Add(1, 0f);
            normal.Add(2, 3f);
            int passed = 0;
            for (int i = 0; i < 500; i++)
            {
                passed += normal.Send(speaker, VoiceUp.NearFlag, 50).Count;
            }
            Check(passed == 500, "relay: a normal talker (50 packets a second of 50 bytes) is never stopped (" + passed + " of 500)");
            Crowd capped = new Crowd();
            capped.router.Settings = new VoiceSettingsOnServer { bitrateCap = 8000, maxTalkers = 1 };
            VoicePeer one = capped.Add(1, 0f);
            capped.Add(2, 2f);
            int got = 0;
            for (int i = 0; i < 200; i++)
            {
                got += capped.Send(one, VoiceUp.NearFlag, 100).Count;
            }
            Check(got < 80, "relay: the limit per listener holds back too much (" + got + " of 200)");
        }

        private static void Calls()
        {
            Crowd c = new Crowd();
            VoicePeer a = c.Add(1, 0f);
            VoicePeer b = c.Add(2, 5000f);
            c.Add(3, 9000f);
            a.callId = b.callId = 7;
            HashSet<ulong> heard = c.Send(a, VoiceUp.CallFlag);
            Check(heard.Count == 1 && heard.Contains(2), "calls: voice in a call goes to the other person anywhere in the world, and only to them");
            Check(c.Send(a, VoiceUp.NearFlag).Count == 0, "calls: the talker's own voice is not carried into the call");
            a.callMicOff = true;
            Check(c.Send(a, VoiceUp.CallFlag).Count == 0, "calls: with the microphone off nothing goes to the call");
            a.callMicOff = false;
            VoicePeer other = c.Add(4, 6f);
            VoicePeer other2 = c.Add(5, 5001f);
            other.callId = other2.callId = 8;
            HashSet<ulong> sent = c.Send(a, VoiceUp.CallFlag);
            Check(!sent.Contains(4) && !sent.Contains(5), "calls: another call never gets it");
            b.muted.Add(a.accountId);
            Check(c.Send(a, VoiceUp.CallFlag).Count == 0, "calls: somebody who muted the talker does not hear them in a call either");
            b.muted.Clear();

            Crowd s = new Crowd();
            VoicePeer holder = s.Add(1, 0f);
            VoicePeer caller = s.Add(2, 8000f);
            s.Add(3, 2f);
            s.Add(4, 9f);
            holder.callId = caller.callId = 1;
            HashSet<ulong> noSpeaker = s.Send(caller, VoiceUp.CallFlag);
            Check(noSpeaker.Count == 1 && noSpeaker.Contains(1), "speaker: with the speaker off only the holder hears the other side");
            holder.speaker = true;
            s.now += 0.02f;
            int n = s.router.Route(caller, VoiceUp.CallFlag, 40, s.now, s.targets);
            bool nearHears = false, farHears = false;
            uint from = 0;
            for (int i = 0; i < n; i++)
            {
                if (s.targets[i].listener.clientId == 3 && s.targets[i].kind == VoiceKind.Speaker)
                {
                    nearHears = true;
                    from = s.targets[i].holder;
                }
                farHears |= s.targets[i].listener.clientId == 4;
            }
            Check(nearHears && from == 1u, "speaker: with the speaker on somebody 2 m away hears it, coming out of the holder's phone");
            Check(!farHears, "speaker: somebody 9 m away does not (the range is 4 m)");
            HashSet<ulong> own = s.Send(holder, VoiceUp.NearFlag);
            Check(own.Contains(3) && own.Contains(4), "speaker: the holder's own voice reaches the people near as normal");
            s.Add(5, 1f).muted.Add(caller.accountId);
            s.now += 0.02f;
            n = s.router.Route(caller, VoiceUp.CallFlag, 40, s.now, s.targets);
            bool muted = false;
            for (int i = 0; i < n; i++)
            {
                muted |= s.targets[i].listener.clientId == 5;
            }
            Check(!muted, "speaker: somebody who muted the caller does not hear them from the speaker");

            Crowd g = new Crowd();
            VoicePeer g1 = g.Add(1, 0f), g2 = g.Add(2, 4000f), g3 = g.Add(3, 8000f);
            g.Add(4, 12000f);
            g1.callId = g2.callId = g3.callId = 4;
            HashSet<ulong> toGroup = g.Send(g2, VoiceUp.CallFlag);
            Check(toGroup.Count == 2 && toGroup.Contains(1) && toGroup.Contains(3), "group call: everybody in it hears every other");
            Check(!toGroup.Contains(4) && g.router.CountInCall(4) == 3, "group call: and nobody else (3 people in the call)");

            Crowd r = new Crowd();
            VoicePeer r1 = r.Add(1, 0f), r2 = r.Add(2, 6000f);
            r.Add(3, 6001f);
            Check(r.Send(r1, VoiceUp.RadioFlag).Count == 0, "radio: without a radio the key does nothing");
            r1.radio = r2.radio = true;
            HashSet<ulong> officers = r.Send(r1, VoiceUp.RadioFlag);
            Check(officers.Count == 1 && officers.Contains(2), "radio: officers at work hear each other everywhere, and nobody else does");
        }

        private static void Acoustics()
        {
            VoiceAcoustics.Muffle(GraphicsPreset.High, false, true, false, false, out float gain, out float cutoff, out bool blocked);
            Check(!blocked && gain < 0.5f && cutoff < 1000f, "muffle: a wall makes a voice duller and quieter on High");
            VoiceAcoustics.Muffle(GraphicsPreset.Medium, false, false, true, false, out gain, out cutoff, out blocked);
            Check(!blocked && gain < 0.9f && cutoff < 3000f, "muffle: a closed car window does too on Medium");
            VoiceAcoustics.Muffle(GraphicsPreset.Medium, false, true, true, true, out float both, out float bothCut, out _);
            Check(both < gain && bothCut <= cutoff, "muffle: a wall and two closed cars is more than one");
            VoiceAcoustics.Muffle(GraphicsPreset.Low, false, true, false, false, out gain, out _, out blocked);
            Check(blocked && gain == 0f, "muffle: on Low a voice behind a wall is not heard at all");
            VoiceAcoustics.Muffle(GraphicsPreset.Low, false, false, true, false, out _, out _, out blocked);
            Check(blocked, "muffle: on Low a voice behind a closed car window is not heard at all");
            VoiceAcoustics.Muffle(GraphicsPreset.Low, false, false, false, false, out gain, out cutoff, out blocked);
            Check(!blocked && gain == 1f && cutoff >= 20000f, "muffle: nothing in between, nothing changes");
            VoiceAcoustics.Muffle(GraphicsPreset.High, true, true, true, true, out gain, out cutoff, out blocked);
            Check(!blocked && gain == 1f && cutoff >= 20000f, "muffle: people in the same car are never muffled");
            VoiceAcoustics.Muffle(GraphicsPreset.Low, true, true, true, true, out _, out _, out blocked);
            Check(!blocked, "muffle: people in the same car hear each other on Low too");
            Check(VoiceAcoustics.MaxTalkers(GraphicsPreset.Low) == 4 && VoiceAcoustics.MaxTalkers(GraphicsPreset.Medium) == 8 && VoiceAcoustics.MaxTalkers(GraphicsPreset.High) == 8, "quality: 4 voices on Low, 8 on Medium and High");
            Check(VoiceAcoustics.GainAt(0.5f, 25f) > 0.99f && VoiceAcoustics.GainAt(25f, 25f) < 0.001f && VoiceAcoustics.GainAt(5f, 25f) > VoiceAcoustics.GainAt(15f, 25f), "distance: near is loud, 25 metres is silent, in between falls");
        }

        private static void Persistence()
        {
            MemoryStore store = new MemoryStore(() => DateTime.UtcNow);
            NewAccount a = new NewAccount { username = "voicea", passwordHash = new byte[4], passwordSalt = new byte[4], iterations = 1 };
            NewAccount b = new NewAccount { username = "voiceb", passwordHash = new byte[4], passwordSalt = new byte[4], iterations = 1 };
            store.CreateAccount(a, out long idA);
            store.CreateAccount(b, out long idB);
            int batch = 0;
            Action<VoiceChange> persist = change => store.Apply("voice" + batch++, new List<WriteJob> { VoiceServerLink.JobOf(change) });
            VoiceService service = VoiceService.Reset();
            service.Persist = persist;
            StoredPlayer saved = store.LoadPlayer(idA);
            service.Admit(1, idA, "voicea", saved.voiceMutes, saved.voiceMutedUntil);
            Check(saved.voiceMutes.Count == 0 && !saved.voiceMutedUntil.HasValue, "mutes: a new account has none");
            service.Mute(1, idB, "Bea B", true);
            Check(service.Router.Find(1).muted.Contains(idB), "mutes: muting works at once");
            service.Forget(1);
            VoiceService again = VoiceService.Reset();
            again.Persist = persist;
            saved = store.LoadPlayer(idA);
            Check(saved.voiceMutes.Count == 1 && saved.voiceMutes[0].mutedAccountId == idB && saved.voiceMutes[0].name == "Bea B", "mutes: the mute is saved with the name known at that moment");
            again.Admit(11, idA, "voicea", saved.voiceMutes, saved.voiceMutedUntil);
            Check(again.Router.Find(11).muted.Contains(idB) && again.MutesOf(11).Count == 1, "mutes: after logging in again it is still there, and in the list for the settings page");
            again.Mute(11, idB, "Bea B", false);
            Check(store.LoadPlayer(idA).voiceMutes.Count == 0 && !again.Router.Find(11).muted.Contains(idB), "mutes: unmuting is saved too");
            again.Mute(11, idB, "Bea B", true);
            again.Mute(11, idB, "Bea B", true);
            Check(store.LoadPlayer(idA).voiceMutes.Count == 1, "mutes: muting twice is one row");
            again.Mute(11, idA, "me", true);
            Check(!again.Router.Find(11).muted.Contains(idA), "mutes: you cannot mute yourself");

            again.Admit(12, idB, "voiceb", store.LoadPlayer(idB).voiceMutes, null);
            again.ServerMute(idB, 30);
            Check(again.Router.Find(12).serverMuted && store.LoadPlayer(idB).voiceMutedUntil.HasValue, "server mute: a moderator's mute is on and saved");
            VoiceService third = VoiceService.Reset();
            third.Persist = persist;
            StoredPlayer storedB = store.LoadPlayer(idB);
            third.Admit(21, idB, "voiceb", storedB.voiceMutes, storedB.voiceMutedUntil);
            Check(third.Router.Find(21).serverMuted, "server mute: it is still on after logging in again");
            third.ServerMute(idB, 0);
            Check(!third.Router.Find(21).serverMuted && !store.LoadPlayer(idB).voiceMutedUntil.HasValue, "server mute: voiceunmute takes it away, also in the store");

            VoicePeer peer = third.Router.Find(21);
            third.Heard(peer, false, 1f);
            third.Ended(peer);
            string marks = third.MarksOf(21);
            Check(marks.Contains("started talking") && marks.Contains("stopped talking"), "marks: only the start and the stop of talking are written down");
        }

        private static void Garbage()
        {
            VoiceEncoder encoder = new VoiceEncoder();
            VoiceTalker talker = new VoiceTalker();
            VoiceResampler resampler = new VoiceResampler();
            NoiseGate gate = new NoiseGate();
            VoiceGate vad = new VoiceGate();
            float[] frame = new float[VoiceFormat.FrameSamples];
            byte[] packet = new byte[VoiceFormat.MaxPacket];
            byte[] wire = new byte[VoiceFormat.MaxServerMessage + 32];
            byte[] read = new byte[VoiceFormat.MaxPacket];
            float[] chunk = new float[960];
            float[] audio = new float[1024];
            resampler.SetRate(48000);
            talker.Begin(5, VoiceKind.Near, 0, 0f);
            ushort seq = 0;
            Func<int, long> loop = frames =>
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int f = 0; f < frames; f++)
                {
                    for (int i = 0; i < chunk.Length; i++)
                    {
                        chunk[i] = (float)Math.Sin((f * chunk.Length + i) * 0.03) * 0.3f;
                    }
                    resampler.Push(chunk, chunk.Length);
                    while (resampler.TakeFrame(frame))
                    {
                        vad.Decide(MicMode.VoiceActivation, false, VoiceLevel.Rms(frame, 0, frame.Length), 0.3f);
                        gate.Process(frame, 0, frame.Length);
                        int length = encoder.Encode(frame, 0, packet);
                        int size = VoiceUp.Write(wire, 1, seq, packet, length);
                        VoiceUp.TryRead(wire, size, read, out _);
                        size = VoiceDown.Write(wire, VoiceKind.Near, 0, 5u, seq, 0u, packet, length);
                        VoiceDown.TryRead(wire, size, read, out _);
                        talker.Receive(seq, packet, length, seq * 0.02f);
                        seq++;
                        talker.Pump(seq * 0.02f);
                        talker.Read(audio);
                    }
                }
                return GC.GetAllocatedBytesForCurrentThread() - before;
            };
            loop(100);
            long made = loop(900);
            Check(made < 4096, "garbage: 900 frames of microphone, gate, Opus, packets, jitter buffer, decoding and playing make next to none (" + made + " bytes)");
        }

        private static void Microphone()
        {
            bool threw = false;
            string[] devices = null;
            bool started = false;
            try
            {
                MicSource mic = new MicSource();
                devices = MicSource.Devices();
                started = mic.Start("this microphone does not exist");
                mic.Pump(new VoiceResampler());
                mic.Stop();
            }
            catch (Exception)
            {
                threw = true;
            }
            Check(!threw && devices != null, "microphone: a missing microphone or a refused one does not throw");
            Check(devices == null || devices.Length > 0 || !started, "microphone: without any microphone nothing starts");
            Check(MicSource.ChooseRate(0, 0) == 16000 && MicSource.ChooseRate(8000, 48000) == 16000 && MicSource.ChooseRate(44100, 48000) == 48000 && MicSource.ChooseRate(44100, 44100) == 44100, "microphone: it asks for 16 kHz, else 48 kHz, else the highest it can");
            ToneSource tone = new ToneSource();
            double clock = 0d;
            tone.Clock = () => clock;
            VoiceResampler into = new VoiceResampler();
            tone.Start(null);
            float[] frame = new float[VoiceFormat.FrameSamples];
            int frames = 0;
            float peak = 0f;
            for (int step = 0; step < 50; step++)
            {
                clock += 0.02d;
                tone.Pump(into);
                while (into.TakeFrame(frame))
                {
                    frames++;
                    peak = Math.Max(peak, VoiceLevel.Rms(frame, 0, frame.Length));
                }
            }
            Check(tone.Running && frames >= 48 && frames <= 52 && peak > 0.1f, "test microphone: a generated tone makes 50 frames in a second, as a real microphone does (" + frames + ")");
        }
    }
}
