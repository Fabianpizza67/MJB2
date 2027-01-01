using System;
using Unity.Collections;
using Unity.Netcode;

namespace CityGame.Characters
{
    /// <summary>
    /// The look of a character as everyone receives it: 36 bytes (two packed numbers, the uniform, the width and the clothes), and 24 more with own designs. Late joiners get it
    /// with the player object, like every NetworkVariable.
    /// </summary>
    public struct LooksState : INetworkSerializable, IEquatable<LooksState>
    {
        public ulong body;
        public ulong outfit;
        public byte uniform;
        public byte width;
        public WornClothes clothes;
        /// <summary>False until the character exists; others see nobody until then (the player waits below the city anyway).</summary>
        public bool made;

        public static LooksState From(CharacterLooks looks, bool made)
        {
            return new LooksState { body = looks.PackBody(), outfit = looks.PackOutfit(), uniform = looks.uniform, width = looks.width, clothes = looks.clothes, made = made };
        }

        public CharacterLooks Looks
        {
            get
            {
                CharacterLooks looks = CharacterLooks.Unpack(body, outfit, uniform, width);
                looks.clothes = clothes;
                return looks;
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref body);
            serializer.SerializeValue(ref outfit);
            serializer.SerializeValue(ref uniform);
            serializer.SerializeValue(ref width);
            LooksState.Send(serializer, ref clothes);
            serializer.SerializeValue(ref made);
        }

        /// <summary>The designs only go along when there are any.</summary>
        public static void Send<T>(BufferSerializer<T> serializer, ref WornClothes clothes) where T : IReaderWriter
        {
            serializer.SerializeValue(ref clothes.first);
            serializer.SerializeValue(ref clothes.second);
            bool own = clothes.HasDesign;
            serializer.SerializeValue(ref own);
            if (own)
            {
                serializer.SerializeValue(ref clothes.designsA);
                serializer.SerializeValue(ref clothes.designsB);
                serializer.SerializeValue(ref clothes.designsC);
            }
        }

        public bool Equals(LooksState other)
        {
            return body == other.body && outfit == other.outfit && uniform == other.uniform && width == other.width && clothes.Equals(other.clothes) && made == other.made;
        }
    }

    /// <summary>What only the owner needs to know about their own character: mode, names, the card and the free-redo state.</summary>
    public struct OwnCharacterState : INetworkSerializable, IEquatable<OwnCharacterState>
    {
        public const byte NoCard = 255;

        public CharacterMode mode;
        public bool freeRedo;
        public bool arrivalDone;
        public bool inWorld;
        public FixedString128Bytes firstName;
        public FixedString128Bytes lastName;
        public FixedString32Bytes citizenNumber;
        /// <summary>The card's <see cref="IdCardStatus"/>, or <see cref="NoCard"/>.</summary>
        public byte cardStatus;
        public int cardVersion;
        public byte cardPose;
        public byte cardGender;
        public FixedString128Bytes cardFirstName;
        public FixedString128Bytes cardLastName;
        public long cardIssuedTicks;

        /// <summary>When the driving licence was given, or 0.</summary>
        public long licenceTicks;

        public bool HasValidCard => cardStatus == (byte)IdCardStatus.Valid;

        public static OwnCharacterState From(CharacterEntry entry)
        {
            CharacterRecord record = entry.record;
            OwnCharacterState state = new OwnCharacterState
            {
                mode = entry.Mode, freeRedo = entry.FreeRedo, arrivalDone = record.arrivalDone, inWorld = entry.inWorld,
                firstName = Fit(record.firstName), lastName = Fit(record.lastName), citizenNumber = record.citizenNumber ?? string.Empty,
                cardStatus = NoCard, licenceTicks = CharacterLicences.Of(entry.clientId)
            };
            if (record.card != null)
            {
                state.cardStatus = (byte)record.card.status;
                state.cardVersion = record.card.version;
                state.cardPose = record.card.pose;
                state.cardGender = record.card.gender;
                state.cardFirstName = Fit(record.card.firstName);
                state.cardLastName = Fit(record.card.lastName);
                state.cardIssuedTicks = record.card.issuedAtUtc.Ticks;
            }
            return state;
        }

        /// <summary>Names are at most 20 letters, so they always fit; this only guards against odd data in the store.</summary>
        public static FixedString128Bytes Fit(string text)
        {
            FixedString128Bytes fixedText = default;
            if (string.IsNullOrEmpty(text))
            {
                return fixedText;
            }
            if (fixedText.CopyFromTruncated(text) != CopyError.None)
            {
                fixedText = default;
            }
            return fixedText;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref mode);
            serializer.SerializeValue(ref freeRedo);
            serializer.SerializeValue(ref arrivalDone);
            serializer.SerializeValue(ref inWorld);
            serializer.SerializeValue(ref firstName);
            serializer.SerializeValue(ref lastName);
            serializer.SerializeValue(ref citizenNumber);
            serializer.SerializeValue(ref cardStatus);
            serializer.SerializeValue(ref cardVersion);
            serializer.SerializeValue(ref cardPose);
            serializer.SerializeValue(ref cardGender);
            serializer.SerializeValue(ref cardFirstName);
            serializer.SerializeValue(ref cardLastName);
            serializer.SerializeValue(ref cardIssuedTicks);
            serializer.SerializeValue(ref licenceTicks);
        }

        public bool Equals(OwnCharacterState other)
        {
            return mode == other.mode && freeRedo == other.freeRedo && arrivalDone == other.arrivalDone && inWorld == other.inWorld
                && firstName.Equals(other.firstName) && lastName.Equals(other.lastName) && citizenNumber.Equals(other.citizenNumber)
                && cardStatus == other.cardStatus && cardVersion == other.cardVersion && cardPose == other.cardPose && cardGender == other.cardGender
                && cardFirstName.Equals(other.cardFirstName) && cardLastName.Equals(other.cardLastName) && cardIssuedTicks == other.cardIssuedTicks
                && licenceTicks == other.licenceTicks;
        }
    }

    /// <summary>An ID card as it is shown to someone: everything printed on it plus the look for the portrait.</summary>
    public struct ShownCard : INetworkSerializable
    {
        public FixedString128Bytes firstName;
        public FixedString128Bytes lastName;
        public FixedString32Bytes citizenNumber;
        public byte gender;
        public byte pose;
        public int version;
        public long issuedTicks;
        public long licenceTicks;
        public ulong body;
        public ulong outfit;
        public byte width;
        public WornClothes clothes;

        /// <summary>The drawn signature, or "" when they never drew one: then the card shows one made from the name.</summary>
        public string signature;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            signature = signature ?? string.Empty;
            serializer.SerializeValue(ref signature, true);
            serializer.SerializeValue(ref firstName);
            serializer.SerializeValue(ref lastName);
            serializer.SerializeValue(ref citizenNumber);
            serializer.SerializeValue(ref gender);
            serializer.SerializeValue(ref pose);
            serializer.SerializeValue(ref version);
            serializer.SerializeValue(ref issuedTicks);
            serializer.SerializeValue(ref licenceTicks);
            serializer.SerializeValue(ref body);
            serializer.SerializeValue(ref outfit);
            serializer.SerializeValue(ref width);
            LooksState.Send(serializer, ref clothes);
        }

        public static ShownCard From(CharacterRecord record, long licence, string signature)
        {
            IdCardRecord card = record.card;
            CharacterLooks looks = record.looks;
            looks.gender = card.gender;
            return new ShownCard
            {
                firstName = OwnCharacterState.Fit(card.firstName), lastName = OwnCharacterState.Fit(card.lastName), citizenNumber = card.citizenNumber ?? string.Empty,
                gender = card.gender, pose = card.pose, version = card.version, issuedTicks = card.issuedAtUtc.Ticks, licenceTicks = licence, body = looks.PackBody(), outfit = looks.PackOutfit(), width = looks.width, clothes = looks.clothes, signature = signature
            };
        }

        public CharacterLooks Looks
        {
            get
            {
                CharacterLooks looks = CharacterLooks.Unpack(body, outfit, 0, width);
                looks.clothes = clothes;
                return looks;
            }
        }
    }
}
