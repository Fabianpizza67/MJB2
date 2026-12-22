using System;

namespace CityGame.Life
{
    /// <summary>
    /// What one person carries: six pockets, and twelve more places while a backpack is worn. Only counting, no rules about who may do what. Every
    /// change goes through here and is written down in the change that is handed in, so what is stored is always what is in memory.
    /// </summary>
    public sealed class Pack
    {
        public const int Pockets = 6;
        public const int InBackpack = 12;
        public const int Most = Pockets + InBackpack;

        public readonly long owner;
        private readonly string[] item = new string[Most];
        private readonly int[] count = new int[Most];

        public Pack(long owner)
        {
            this.owner = owner;
        }

        private bool backpack;

        /// <summary>Counts up with every change. A request that was made for an older one is not done: a double click asks only one thing.</summary>
        public int Serial { get; private set; } = 1;

        public bool Backpack
        {
            get => backpack;
            set
            {
                backpack = value;
                Serial++;
            }
        }

        public int Size => Backpack ? Most : Pockets;

        public string ItemAt(int slot) => slot >= 0 && slot < Most ? item[slot] : null;
        public int CountAt(int slot) => slot >= 0 && slot < Most ? count[slot] : 0;

        /// <summary>From the store. An item that does not exist any more, or an impossible number, is left out.</summary>
        public void Load(int slot, string id, int number)
        {
            ItemDef def = Items.Find(id);
            if (slot >= 0 && slot < Most && def != null && number > 0)
            {
                item[slot] = id;
                count[slot] = Math.Min(number, def.stack);
            }
        }

        private void Set(int slot, string id, int number, LifeChange change)
        {
            item[slot] = number > 0 ? id : null;
            count[slot] = number > 0 ? number : 0;
            Serial++;
            if (number > 0)
            {
                change.Write(LifeTables.Slots, owner, slot, id, number);
            }
            else
            {
                change.Delete(LifeTables.Slots, owner, slot);
            }
        }

        public int Count(string id)
        {
            int n = 0;
            for (int i = 0; i < Most; i++)
            {
                n += item[i] == id ? count[i] : 0;
            }
            return n;
        }

        /// <summary>How many more of this fit.</summary>
        public int Room(ItemDef def)
        {
            int room = 0;
            for (int i = 0; i < Size; i++)
            {
                room += item[i] == null ? def.stack : item[i] == def.id ? def.stack - count[i] : 0;
            }
            return room;
        }

        /// <summary>Puts all of it in, first on stacks that are there. False (and nothing done) when it does not fit.</summary>
        public bool Put(ItemDef def, int number, LifeChange change)
        {
            if (number <= 0 || Room(def) < number)
            {
                return false;
            }
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < Size && number > 0; i++)
                {
                    if (pass == 0 ? item[i] == def.id && count[i] < def.stack : item[i] == null)
                    {
                        int part = Math.Min(number, def.stack - count[i]);
                        Set(i, def.id, count[i] + part, change);
                        number -= part;
                    }
                }
            }
            return true;
        }

        /// <summary>Takes this many away, wherever they are. False (and nothing done) when there are not enough.</summary>
        public bool Take(string id, int number, LifeChange change)
        {
            if (number <= 0 || Count(id) < number)
            {
                return false;
            }
            for (int i = Most - 1; i >= 0 && number > 0; i--)
            {
                if (item[i] == id)
                {
                    int part = Math.Min(number, count[i]);
                    Set(i, id, count[i] - part, change);
                    number -= part;
                }
            }
            return true;
        }

        public bool TakeFrom(int slot, int number, LifeChange change)
        {
            if (slot < 0 || slot >= Size || item[slot] == null || number <= 0 || number > count[slot])
            {
                return false;
            }
            Set(slot, item[slot], count[slot] - number, change);
            return true;
        }

        /// <summary>Moves a number of things from one place to another: on the same kind they are stacked, on another kind the two change places.</summary>
        public bool Move(int from, int to, int number, LifeChange change)
        {
            if (from == to || from < 0 || to < 0 || from >= Size || to >= Size || item[from] == null || number <= 0 || number > count[from])
            {
                return false;
            }
            string id = item[from];
            if (item[to] == null || item[to] == id)
            {
                int part = Math.Min(number, Items.Find(id).stack - count[to]);
                if (part <= 0)
                {
                    return false;
                }
                int left = count[from] - part;
                Set(to, id, count[to] + part, change);
                Set(from, id, left, change);
                return true;
            }
            if (number != count[from])
            {
                return false;
            }
            string other = item[to];
            int others = count[to];
            Set(to, id, number, change);
            Set(from, other, others, change);
            return true;
        }

        /// <summary>True when nothing is in the places of the backpack.</summary>
        public bool BackpackEmpty
        {
            get
            {
                for (int i = Pockets; i < Most; i++)
                {
                    if (item[i] != null)
                    {
                        return false;
                    }
                }
                return true;
            }
        }
    }
}
