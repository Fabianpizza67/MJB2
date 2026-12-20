using System;

namespace CityGame.Radio
{
    /// <summary>
    /// Takes the song titles out of a radio stream. The game asks for none, but some servers send them anyway: after every N bytes of sound
    /// one byte that says how many times 16 bytes of text follow. Left in, they would be heard as clicks.
    /// </summary>
    public struct IcyFilter
    {
        private readonly int every;
        private int sound;
        private int text;
        private bool lengthNext;

        public IcyFilter(int every)
        {
            this.every = Math.Max(0, every);
            sound = this.every;
            text = 0;
            lengthNext = false;
        }

        /// <summary>Moves the sound to the front of the buffer and returns how many bytes of it there are.</summary>
        public int Clean(byte[] buffer, int count)
        {
            if (every == 0)
            {
                return count;
            }
            int kept = 0;
            int at = 0;
            while (at < count)
            {
                if (text > 0)
                {
                    int skip = Math.Min(text, count - at);
                    text -= skip;
                    at += skip;
                }
                else if (lengthNext)
                {
                    text = buffer[at++] * 16;
                    lengthNext = false;
                }
                else
                {
                    int take = Math.Min(sound, count - at);
                    Buffer.BlockCopy(buffer, at, buffer, kept, take);
                    kept += take;
                    at += take;
                    sound -= take;
                    if (sound == 0)
                    {
                        sound = every;
                        lengthNext = true;
                    }
                }
            }
            return kept;
        }
    }
}
