using CityGame.Companies;
using CityGame.Life;
using Unity.Collections;
using Unity.Netcode;

namespace CityGame.Farms
{
    /// <summary>What everybody sees of a field.</summary>
    public struct FieldLook : INetworkSerializable
    {
        public byte field;

        /// <summary>The number in the list of crops plus one; 0 for nothing.</summary>
        public byte crop;

        /// <summary>0 to 10; 10 is ripe.</summary>
        public byte step;
        public byte animals;
        public ulong low;
        public ulong high;
        public FixedString64Bytes renter;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref field);
            serializer.SerializeValue(ref crop);
            serializer.SerializeValue(ref step);
            serializer.SerializeValue(ref animals);
            serializer.SerializeValue(ref low);
            serializer.SerializeValue(ref high);
            serializer.SerializeValue(ref renter);
        }

        public CellState Cell(int i)
        {
            return (CellState)(i < 32 ? low >> i * 2 & 3UL : high >> (i - 32) * 2 & 3UL);
        }

        public bool Same(in FieldLook o)
        {
            return crop == o.crop && step == o.step && animals == o.animals && low == o.low && high == o.high && renter.Equals(o.renter);
        }
    }

    public sealed partial class FarmWorld
    {
        public FieldLook Look(int index)
        {
            FarmField f = fields[index];
            Company c = CompanyOf(f);
            FieldLook look = new FieldLook { field = (byte)index, step = (byte)Step(f), animals = (byte)f.animals };
            for (int i = 0; i < Rules.crops.Length; i++)
            {
                look.crop = Rules.crops[i].id == f.crop ? (byte)(i + 1) : look.crop;
            }
            for (int i = 0; i < f.cells.Length; i++)
            {
                ulong bits = (ulong)f.cells[i];
                if (i < 32)
                {
                    look.low |= bits << i * 2;
                }
                else
                {
                    look.high |= bits << (i - 32) * 2;
                }
            }
            look.renter.CopyFromTruncated(c != null ? c.name : string.Empty);
            return look;
        }
    }
}
