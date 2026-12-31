using System;
using CityGame.Characters;
using CityGame.Life;

namespace CityGame.Clothing
{
    /// <summary>Wearing out: every minute that somebody wears something costs a little of it, until it falls apart.</summary>
    public sealed partial class ClothingWorld
    {
        private const float WearEvery = 60f;
        private const float SaveEvery = 300f;

        /// <summary>Somebody who has not moved for this long is not playing now.</summary>
        private const float Idle = 120f;

        private float wearIn = WearEvery;
        private float saveIn = SaveEvery;

        public void Second()
        {
            wearIn -= 1f;
            if (wearIn > 0f)
            {
                return;
            }
            wearIn = WearEvery;
            saveIn -= WearEvery;
            LifeChange change = null;
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer player = life.Players[i];
                Wardrobe w = Of(player.owner);
                // Under work clothes the own ones hang in a locker.
                if (!w.started)
                {
                    Join(player);
                }
                if (player.uniform == 0 && player.idle < Idle && Rules.wear_speed > 0f)
                {
                    WearMinute(player, w, ref change);
                }
                if (saveIn <= 0f)
                {
                    SaveWear(change = change ?? new LifeChange(), w);
                }
            }
            saveIn = saveIn <= 0f ? SaveEvery : saveIn;
            if (change != null && !change.Empty)
            {
                life.Store(change);
            }
        }

        private void WearMinute(LifePlayer player, Wardrobe w, ref LifeChange change)
        {
            bool changed = false;
            for (int i = w.pieces.Count - 1; i >= 0; i--)
            {
                ClothesPiece piece = w.pieces[i];
                if (!piece.worn)
                {
                    continue;
                }
                int before = ClothesMark.State(piece.mark);
                piece.wear += ClothesMark.Gone / (60d * Rules.Of(piece.Kind).hours) * Rules.wear_speed;
                if (piece.wear >= ClothesMark.Gone)
                {
                    Remove(change = change ?? new LifeChange(), w, piece);
                    life.Tell(player.client, FallsApart(piece));
                    changed = true;
                    continue;
                }
                int mark = ClothesMark.WithWear(piece.mark, (int)piece.wear);
                int state = ClothesMark.State(mark);
                if (state == before)
                {
                    continue;
                }
                piece.mark = mark;
                Write(change = change ?? new LifeChange(), w, piece);
                changed = true;
                if (state >= 2)
                {
                    life.Tell(player.client, "Your clothes are getting old: " + Lower(piece.Name) + " is " + (state == 3 ? "torn. It will fall apart soon." : "shabby."));
                }
            }
            if (changed)
            {
                Show(player.client, Seen(player.client, w));
            }
        }

        private static string FallsApart(ClothesPiece piece)
        {
            ClothesSlot slot = piece.Kind.slot;
            return piece.Kind.name + ": worn out, it fell apart." + (slot == ClothesSlot.Top || slot == ClothesSlot.Bottom ? " You walk around in your underwear. Buy something new in a clothing shop." : " Clothing shops sell new ones.");
        }

        /// <summary>Puts the exact wear in the number that is stored. The part of a point that is left over is not lost on average.</summary>
        private void Round(ClothesPiece piece)
        {
            int whole = (int)piece.wear;
            piece.mark = ClothesMark.WithWear(piece.mark, Math.Min(ClothesMark.Gone - 1, whole + (life.random.NextDouble() < piece.wear - whole ? 1 : 0)));
            piece.wear = ClothesMark.Wear(piece.mark);
        }

        private void SaveWear(LifeChange change, Wardrobe w)
        {
            for (int i = 0; i < w.pieces.Count; i++)
            {
                ClothesPiece piece = w.pieces[i];
                if (piece.worn && piece.wear > ClothesMark.Wear(piece.mark))
                {
                    int before = piece.mark;
                    Round(piece);
                    if (piece.mark != before)
                    {
                        Write(change, w, piece);
                    }
                }
            }
        }

        private static string Lower(string name)
        {
            return name.StartsWith("T-", StringComparison.Ordinal) ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);
        }
    }
}
