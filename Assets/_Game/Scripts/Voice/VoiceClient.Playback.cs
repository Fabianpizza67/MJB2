using CityGame.Player;
using CityGame.Settings;
using CityGame.Vehicles;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Voice
{
    public sealed partial class VoiceClient
    {
        private const float IdleSeconds = 2.5f;
        private const float HeadHeight = 1.6f;
        private const float PhoneHeight = 1.3f;

        private Vector3 listenerPosition;
        private bool hasListener;

        // ---------------------------------------------------------------- receiving

        private void OnDown(ulong sender, FastBufferReader reader)
        {
            int count = reader.Length - reader.Position;
            if (count <= 0 || count > VoiceFormat.MaxServerMessage)
            {
                return;
            }
            byte[] message = downBuffer;
            reader.ReadBytesSafe(ref message, count);
            Receive(message, count);
        }

        /// <summary>A packet from the server (or from the host's own server code).</summary>
        public void Receive(byte[] message, int count)
        {
            if (!VoiceDown.TryRead(message, count, downPayload, out VoiceDown down))
            {
                return;
            }
            PacketsReceived++;
            if (VoiceSettings.OutputVolume <= 0.001f || down.length == 0)
            {
                return;
            }
            float now = Time.unscaledTime;
            VoiceTalker talker = Find(VoiceTalker.KeyOf(down.talker, down.kind));
            if (talker == null)
            {
                talker = Take(down, now);
                if (talker == null)
                {
                    return;
                }
            }
            talker.Receive(down.sequence, downPayload, down.length, now);
        }

        private VoiceTalker Find(ulong key)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null && pool[i].Active && pool[i].Key == key)
                {
                    return pool[i];
                }
            }
            return null;
        }

        /// <summary>A talker for a new voice: a free one, else take the place of the farthest if the new one is nearer.</summary>
        private VoiceTalker Take(in VoiceDown down, float now)
        {
            int limit = Mathf.Min(pool.Length, VoiceAcoustics.MaxTalkers(QualityTier.Current));
            int active = 0;
            int free = -1;
            int farthest = -1;
            for (int i = 0; i < limit; i++)
            {
                if (pool[i] == null || !pool[i].Active)
                {
                    free = free < 0 ? i : free;
                    continue;
                }
                active++;
                if (farthest < 0 || pool[i].Distance > pool[farthest].Distance)
                {
                    farthest = i;
                }
            }
            float distance = down.kind == VoiceKind.Call ? 0f : DistanceTo(down.kind == VoiceKind.Speaker ? down.holder : down.talker);
            int slot = free;
            if (slot < 0)
            {
                if (farthest < 0 || distance >= pool[farthest].Distance)
                {
                    return null;
                }
                slot = farthest;
            }
            // Slots above the limit (after a switch to Low) are cleaned up by UpdateTalkers.
            VoiceTalker talker = pool[slot] ?? (pool[slot] = NewTalker());
            talker.Begin(down.talker, down.kind, down.holder, now);
            VoiceDiag.Info("voice of " + down.talker + " (" + down.kind + ") started");
            talker.Distance = distance;
            talker.source.spatialBlend = down.kind == VoiceKind.Call ? 0f : 1f;
            talker.source.maxDistance = range;
            talker.lowPass.enabled = QualityTier.Current != GraphicsPreset.Low && down.kind != VoiceKind.Call;
            talker.source.Play();
            return talker;
        }

        private VoiceTalker NewTalker()
        {
            VoiceTalker talker = new VoiceTalker();
            GameObject go = new GameObject("Voice");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            AudioSource audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = true;
            audio.spatialBlend = 1f;
            audio.dopplerLevel = 0f;
            audio.rolloffMode = AudioRolloffMode.Custom;
            audio.minDistance = 1f;
            audio.maxDistance = range;
            audio.SetCustomCurve(AudioSourceCurveType.CustomRolloff, rolloff);
            audio.priority = 40;
            audio.clip = AudioClip.Create("voice", VoiceFormat.SampleRate, 1, VoiceFormat.SampleRate, true, talker.Read);
            AudioLowPassFilter filter = go.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = VoiceAcoustics.Clear;
            talker.root = go;
            talker.source = audio;
            talker.lowPass = filter;
            return talker;
        }

        // ---------------------------------------------------------------- playing

        private void StopAllTalkers()
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null && pool[i].Active)
                {
                    Release(pool[i]);
                }
            }
        }

        private static void Release(VoiceTalker talker)
        {
            VoiceDiag.Info("voice of " + talker.Sender + " (" + talker.Kind + ") stopped: received " + talker.Jitter.Received + ", lost " + talker.Jitter.Lost + ", late " + talker.Jitter.Late
                + ", dry " + talker.Jitter.Starved + ", underruns " + talker.Underruns);
            talker.End();
            talker.source.Stop();
        }

        private void UpdateTalkers()
        {
            Camera cam = Camera.main;
            hasListener = cam != null;
            if (hasListener)
            {
                listenerPosition = cam.transform.position;
            }
            else if (TestMic && PlayerRegistry.Get(NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0UL) is NetworkObject self)
            {
                // No screen, no camera: the ears are where the head of the player is.
                hasListener = true;
                listenerPosition = self.transform.position + Vector3.up * HeadHeight;
            }
            float now = Time.unscaledTime;
            GraphicsPreset preset = QualityTier.Current;
            int limit = VoiceAcoustics.MaxTalkers(preset);
            float volume = VoiceSettings.OutputVolume;
            range = Mathf.Max(3f, Info.range);
            int index = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                VoiceTalker talker = pool[i];
                if (talker != null && talker.Active)
                {
                    UpdateTalker(talker, i, i >= limit, now, preset, volume, index++);
                }
            }
            if (loopTalker != null && loopTalker.Active)
            {
                loopTalker.Pump(Time.unscaledTime);
                loopTalker.source.volume = Mathf.Min(1f, volume);
            }
        }

        private void UpdateTalker(VoiceTalker talker, int slot, bool overLimit, float now, GraphicsPreset preset, float volume, int order)
        {
            if (overLimit || talker.Idle(now) || now - talker.LastPacket > IdleSeconds && talker.Jitter.Count == 0)
            {
                Release(talker);
                return;
            }
            if (talker.Kind != VoiceKind.Call)
            {
                Vector3 at;
                if (Position(talker, out at))
                {
                    talker.root.transform.position = at;
                    talker.Distance = hasListener ? (at - listenerPosition).magnitude : 0f;
                }
                if (now >= talker.NextMuffleCheck)
                {
                    talker.NextMuffleCheck = now + VoiceAcoustics.CheckSeconds + order * 0.013f;
                    Muffle(talker, preset);
                }
            }
            talker.Gain = Mathf.MoveTowards(talker.Gain, talker.TargetGain, 6f * Time.unscaledDeltaTime);
            talker.Cutoff = Mathf.MoveTowards(talker.Cutoff, talker.TargetCutoff, 40000f * Time.unscaledDeltaTime);
            talker.source.volume = Mathf.Clamp01(volume * talker.Gain);
            if (talker.lowPass.enabled)
            {
                talker.lowPass.cutoffFrequency = talker.Cutoff;
            }
            talker.Pump(now);
            if (TestMic && CityGame.Core.HeadlessMode.Active)
            {
                talker.SimulateAudio(Time.unscaledDeltaTime);
            }
        }

        private bool Position(VoiceTalker talker, out Vector3 at)
        {
            uint who = talker.Kind == VoiceKind.Speaker ? talker.Holder : talker.Sender;
            NetworkObject player = PlayerRegistry.Get(who);
            if (player == null)
            {
                at = default;
                return false;
            }
            at = player.transform.position + Vector3.up * (talker.Kind == VoiceKind.Speaker ? PhoneHeight : HeadHeight);
            return true;
        }

        private float DistanceTo(uint client)
        {
            NetworkObject player = PlayerRegistry.Get(client);
            Camera cam = Camera.main;
            return player == null || cam == null ? 0f : (player.transform.position + Vector3.up * HeadHeight - cam.transform.position).magnitude;
        }

        // ---------------------------------------------------------------- muffling

        private void Muffle(VoiceTalker talker, GraphicsPreset preset)
        {
            if (!hasListener)
            {
                return;
            }
            Vector3 at = talker.root.transform.position;
            VehicleNet mine = VehicleNet.LocalVehicle;
            VehicleNet theirs = CarOf(talker.Kind == VoiceKind.Speaker ? talker.Holder : talker.Sender);
            bool sameCar = mine != null && mine == theirs;
            bool wall = !sameCar && Blocked(listenerPosition, at);
            bool listenerShut = mine != null && mine != theirs && mine.Cabin.windows == 0;
            bool talkerShut = theirs != null && theirs != mine && theirs.Cabin.windows == 0;
            VoiceAcoustics.Muffle(preset, sameCar, wall, listenerShut, talkerShut, out float gain, out float cutoff, out bool blocked);
            talker.TargetGain = gain;
            talker.TargetCutoff = cutoff;
            talker.Blocked = blocked;
            if (blocked)
            {
                talker.Gain = 0f;
            }
        }

        /// <summary>The car a player sits in, or null.</summary>
        private static VehicleNet CarOf(uint client)
        {
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                VehicleNet car = VehicleNet.All[i];
                if (car != null && car.IsSpawned && car.Seats.SeatOf(client) >= 0)
                {
                    return car;
                }
            }
            return null;
        }

        /// <summary>A building (anything solid that is not a player or a car) between the two points. One cheap ray with a short list of hits.</summary>
        private bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float distance = way.magnitude;
            if (distance < 0.5f)
            {
                return false;
            }
            int count = Physics.RaycastNonAlloc(from, way / distance, hits, distance - 0.3f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = hits[i].collider;
                if (hit != null && hit.GetComponentInParent<NetworkObject>() == null)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- answers from the server

        private void OnTellMessage(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out string json);
            OnTold(json);
        }

        private void OnTold(string json)
        {
            VoiceInfoView info = JsonUtility.FromJson<VoiceInfoView>(json);
            if (info == null)
            {
                return;
            }
            Info = info;
            if (info.mutes == null)
            {
                info.mutes = new VoiceMuteView[0];
            }
            if (!string.IsNullOrEmpty(info.text))
            {
                CityGame.Core.GameMessages.Show(info.text);
            }
        }

        /// <summary>Asks the server for a mute, an unmute, a block or a report. The server checks everything.</summary>
        public void Ask(VoiceAsk op, long id)
        {
            if (!Connected)
            {
                return;
            }
            if (hooked.IsServer)
            {
                VoiceServerRunner.Instance?.Ask(NetworkManager.ServerClientId, op, id);
                return;
            }
            using (FastBufferWriter ask = new FastBufferWriter(16, Unity.Collections.Allocator.Temp))
            {
                ask.WriteValueSafe((byte)op);
                ask.WriteValueSafe(id);
                hooked.CustomMessagingManager.SendNamedMessage(VoiceCommands.Ask, NetworkManager.ServerClientId, ask, NetworkDelivery.ReliableSequenced);
            }
        }
    }
}
