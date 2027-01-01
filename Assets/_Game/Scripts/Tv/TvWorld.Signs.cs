using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Life;
using CityGame.Voice;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Tv
{
    /// <summary>What a player has to know about cameras and microphones near them. The numbers are sent.</summary>
    [Flags]
    public enum TvSign : byte
    {
        None = 0,

        /// <summary>A camera that is on air is near.</summary>
        Camera = 1,

        /// <summary>A microphone hears this player.</summary>
        Microphone = 2,
        Live = 4,
        Recorded = 8
    }

    /// <summary>
    /// The sign ON AIR, the red lights, and what microphones hear. A voice only goes along when that player has had the sign with the microphone on it for a moment: who
    /// walks in is told first and heard after that.
    /// </summary>
    public sealed partial class TvWorld
    {
        /// <summary>This long somebody must have had the sign before a microphone picks them up.</summary>
        public const double WarnSeconds = 1.5d;

        private struct Place
        {
            public Vector3 at;
            public int number;
        }

        private struct Mic
        {
            public Vector3 at;
            public int place;
            public float metres;
        }

        private sealed class Sign
        {
            public TvSign what;
            public string channel = string.Empty;
        }

        private readonly Dictionary<ulong, Place> places = new Dictionary<ulong, Place>();
        private readonly Dictionary<ulong, Sign> signs = new Dictionary<ulong, Sign>();
        private readonly List<Mic> mics = new List<Mic>();
        private readonly List<long> lights = new List<long>();
        private readonly List<ulong> lenses = new List<ulong>();
        private readonly Dictionary<ulong, Sign> wanted = new Dictionary<ulong, Sign>();
        private readonly List<ulong> quiet = new List<ulong>();
        private string lightText = string.Empty;

        /// <summary>A player gets another sign: which one, and the name of the channel.</summary>
        public event Action<ulong, TvSign, string> SignChanged;

        /// <summary>Other cameras and microphones have their red light on: the pieces of furniture, the places where a show is, and the players who hold one.</summary>
        public event Action LightsChanged;

        /// <summary>Furniture with a red light now. A number below zero is a home or business where the signs on the wall are lit.</summary>
        public IReadOnlyList<long> Lights => lights;

        /// <summary>Players whose video camera or microphone has its red light on.</summary>
        public IReadOnlyList<ulong> Lenses => lenses;

        /// <summary>The home or business that a player is in, 0 outside. Worked out again when they have moved.</summary>
        internal int PlaceOf(ulong client, Vector3 at)
        {
            if (!places.TryGetValue(client, out Place p) || (p.at - at).sqrMagnitude > 0.09f)
            {
                places[client] = p = new Place { at = at, number = PlaceAt(at) };
            }
            return p.number;
        }

        /// <summary>Replaceable for the self-tests.</summary>
        internal Func<Vector3, int> PlaceAt = HomeBook.PlaceAt;

        private void ForgetSigns(ulong client)
        {
            places.Remove(client);
            signs.Remove(client);
            for (int i = 0; i < order.Count; i++)
            {
                order[i].show?.heard.Remove(client);
            }
        }

        public TvSign SignOf(ulong client, out string channel)
        {
            bool has = signs.TryGetValue(client, out Sign s);
            channel = has ? s.channel : string.Empty;
            return has ? s.what : TvSign.None;
        }

        // ---------------------------------------------------------------- four times a second

        /// <summary>Who is near a camera or a microphone of every show. Called before a show starts to send, so nobody is on air without a sign.</summary>
        internal void CheckSigns()
        {
            wanted.Clear();
            List<long> lit = new List<long>();
            List<ulong> held = new List<ulong>();
            for (int i = 0; i < order.Count; i++)
            {
                TvShow show = order[i].show;
                if (show != null && show.OnAir && EyeOf(show, out TvEye eye))
                {
                    Look(show, eye, lit, held);
                }
                else if (show != null)
                {
                    show.heard.Clear();
                }
            }
            quiet.Clear();
            foreach (KeyValuePair<ulong, Sign> pair in signs)
            {
                if (!wanted.ContainsKey(pair.Key))
                {
                    quiet.Add(pair.Key);
                }
            }
            for (int i = 0; i < quiet.Count; i++)
            {
                signs.Remove(quiet[i]);
                SignChanged?.Invoke(quiet[i], TvSign.None, string.Empty);
            }
            foreach (KeyValuePair<ulong, Sign> pair in wanted)
            {
                if (!signs.TryGetValue(pair.Key, out Sign now) || now.what != pair.Value.what || now.channel != pair.Value.channel)
                {
                    signs[pair.Key] = pair.Value;
                    SignChanged?.Invoke(pair.Key, pair.Value.what, pair.Value.channel);
                }
            }
            string text = string.Join(",", lit) + "/" + string.Join(",", held);
            if (text != lightText)
            {
                lightText = text;
                lights.Clear();
                lights.AddRange(lit);
                lenses.Clear();
                lenses.AddRange(held);
                LightsChanged?.Invoke();
            }
        }

        private void Look(TvShow show, TvEye eye, List<long> lit, List<ulong> held)
        {
            double now = life.Clock();
            FindMics(show, eye, lit, held);
            if (show.camera.piece != 0)
            {
                lit.Add(show.camera.piece);
            }
            else
            {
                held.Add(eye.carrier);
            }
            if (eye.place != 0)
            {
                lit.Add(-eye.place);
            }
            TvSign mode = (show.live ? TvSign.Live : TvSign.None) | (show.Recording ? TvSign.Recorded : TvSign.None);
            float near = Rules.sign_metres * Rules.sign_metres;
            for (int i = 0; i < life.Players.Count; i++)
            {
                ulong client = life.Players[i].client;
                Vector3? at = life.Where(client);
                if (!at.HasValue)
                {
                    show.heard.Remove(client);
                    continue;
                }
                int place = PlaceOf(client, at.Value);
                // A camera in a room warns everybody in that room, also in the corner behind it.
                bool seen = show.seen.Contains(client) || place == eye.place && (place != 0 || (at.Value - eye.at).sqrMagnitude < near);
                bool heard = show.sound && Hears(at.Value, place);
                if (!heard)
                {
                    show.heard.Remove(client);
                }
                else if (!show.heard.ContainsKey(client))
                {
                    show.heard.Add(client, now);
                }
                if (!seen && !heard)
                {
                    continue;
                }
                if (!wanted.TryGetValue(client, out Sign sign))
                {
                    wanted.Add(client, sign = new Sign { channel = show.channel.name });
                }
                sign.what |= mode | (seen ? TvSign.Camera : TvSign.None) | (heard ? TvSign.Microphone : TvSign.None);
            }
        }

        private bool Hears(Vector3 at, int place)
        {
            for (int i = 0; i < mics.Count; i++)
            {
                if (mics[i].place == place && (mics[i].at - at).sqrMagnitude < mics[i].metres * mics[i].metres)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The microphones of a show: the one in a video camera, the ones in the hands of people near the camera, and the ones on a stand in the same room.</summary>
        private void FindMics(TvShow show, TvEye eye, List<long> lit, List<ulong> held)
        {
            mics.Clear();
            if (!show.sound)
            {
                return;
            }
            if (show.camera.holder != 0)
            {
                mics.Add(new Mic { at = life.Where(eye.carrier) ?? eye.at, place = eye.place, metres = Rules.camera_mic_metres });
            }
            float far = Rules.film_metres * Rules.film_metres;
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                Vector3? at = Shows(p, MicItem) ? life.Where(p.client) : null;
                if (at.HasValue && (at.Value - eye.at).sqrMagnitude < far && PlaceOf(p.client, at.Value) == eye.place)
                {
                    mics.Add(new Mic { at = at.Value, place = eye.place, metres = Rules.hand_mic_metres });
                    held.Add(p.client);
                }
            }
            HomeSpot spot = eye.place != 0 ? HomeBook.Of(eye.place) : null;
            if (spot == null)
            {
                return;
            }
            List<HomePiece> pieces = life.Housing.HomeAt(eye.place).pieces;
            for (int i = 0; i < pieces.Count; i++)
            {
                HomePiece p = pieces[i];
                // Only the ones of the maker of the show: somebody else's microphone never listens for it.
                if (p.state == PieceState.Placed && p.on && FurnitureBook.Of(p.item).kind == "mic" && life.Housing.MayBroadcast(show.owner, p))
                {
                    mics.Add(new Mic { at = spot.building.World(new Vector3(p.x, p.y, p.z)), place = eye.place, metres = Rules.stand_mic_metres });
                    lit.Add(p.id);
                }
            }
        }

        // ---------------------------------------------------------------- voices

        private readonly TvWriter voice = new TvWriter();

        /// <summary>Somebody speaks out loud (not only in their phone). Every show whose microphone hears them, and who told them so, gets the voice.</summary>
        public void Hear(ulong client, long account, ushort sequence, byte[] packet, int length)
        {
            for (int i = 0; i < order.Count; i++)
            {
                TvShow show = order[i].show;
                if (length <= 0 || show == null || !show.OnAir || !show.sound || show.scene == null || !show.heard.TryGetValue(client, out double since) || life.Clock() - since < WarnSeconds)
                {
                    continue;
                }
                ushort number = show.NumberOf(TvSampler.KeyOf(client));
                TellWho(show, number, account);
                voice.Begin();
                voice.U16(number);
                voice.U16(sequence);
                voice.Bytes(packet, length);
                show.hub.Part(TvPart.Voice, voice.Copy());
            }
        }

        /// <summary>Once for everybody in a show: which account it is. Only the server keeps this.</summary>
        internal static void TellWho(TvShow show, ushort number, long account)
        {
            if (show.told.Add(number))
            {
                TvWriter w = new TvWriter();
                w.U16(number);
                w.I64(account);
                show.hub.Part(TvPart.Who, w.Copy());
            }
        }

        /// <summary>A viewer does not hear who they muted, and not somebody who talks near them anyway.</summary>
        private bool Skips(ulong client, long account)
        {
            if (!VoiceService.Exists || account == 0)
            {
                return false;
            }
            VoicePeer me = VoiceService.Current.Router.Find(client);
            if (me == null)
            {
                return false;
            }
            if (me.muted.Contains(account) || !heardLive)
            {
                return me.muted.Contains(account);
            }
            if (me.accountId == account)
            {
                return true;
            }
            VoicePeer other = VoiceService.Current.PeerOfAccount(account);
            float range = VoiceService.Settings.rangeMetres;
            return other != null && (other.head - me.head).sqrMagnitude < range * range;
        }

        /// <summary>The voice that is sent now comes from a show that is live, and not from a recording.</summary>
        private bool heardLive = true;
    }
}
