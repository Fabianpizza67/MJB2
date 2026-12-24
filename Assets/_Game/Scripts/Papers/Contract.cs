using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Papers
{
    public enum ContractState
    {
        /// <summary>Only its author can read and change it.</summary>
        Draft = 0,

        /// <summary>Put before the people who have to sign. The text does not change any more.</summary>
        Open = 1,

        /// <summary>Everybody signed. Nothing of it ever changes.</summary>
        Signed = 2
    }

    public sealed class ContractSigner
    {
        public long account;
        public int place;

        /// <summary>The company they sign for, or 0 for themselves.</summary>
        public long company;

        /// <summary>How it was signed: the name of that moment.</summary>
        public string name = string.Empty;
        public string strokes = string.Empty;
        public DateTime? at;

        /// <summary>Got the first paper copy, or fetched it.</summary>
        public bool copied;
    }

    public sealed class Contract
    {
        public long id;
        public string kind = string.Empty;
        public string title = string.Empty;
        public string text = string.Empty;
        public long author;
        public ContractState state;

        /// <summary>Goes up each time it is put before somebody.</summary>
        public int version = 1;
        public DateTime made;
        public DateTime changed;
        public readonly List<ContractSigner> signers = new List<ContractSigner>();

        public ContractSigner SignerOf(long account)
        {
            return signers.Find(s => s.account == account);
        }

        public bool NobodySigned => !signers.Exists(s => s.at.HasValue);
    }

    /// <summary>What a player asks about a contract.</summary>
    public enum PaperAsk : byte
    {
        Save = 0,

        /// <summary>Saves it and puts it before the person in front.</summary>
        Offer = 1,
        Sign = 2,
        Refuse = 3,
        Withdraw = 4,

        /// <summary>Holds a paper copy up to the person in front.</summary>
        Show = 5,
        Discard = 6,

        /// <summary>Only draws the own signature, for the ID card and the next contract.</summary>
        Signature = 7
    }

    /// <summary>What comes with it.</summary>
    [Serializable]
    public sealed class PaperRequest
    {
        public long id;
        public int version;
        public long company;
        public string title = string.Empty;
        public string text = string.Empty;
        public string strokes = string.Empty;
    }

    [Flags]
    public enum PaperCan
    {
        Read = 0,
        Edit = 1,
        Offer = 2,
        Sign = 4,
        Refuse = 8,
        Withdraw = 16,
        Show = 32,
        Discard = 64,

        /// <summary>No contract at all: only the pad for the own signature.</summary>
        Draw = 128
    }

    /// <summary>One contract as one player may see it. Made by the server; the window only shows it.</summary>
    [Serializable]
    public sealed class PaperView
    {
        public long id;
        public int version;
        public string title = string.Empty;
        public string text = string.Empty;
        public string status = string.Empty;
        public int can;

        public const int No = 0;
        public const int Asked = 1;
        public const int FromSomebody = 2;

        /// <summary>
        /// No: only a window that shows this contract already is brought up to date. Asked: opens the window. FromSomebody: another player holds it up;
        /// it opens when nothing else is open.
        /// </summary>
        public int open;

        /// <summary>This contract is not to be seen any more: the window closes.</summary>
        public bool close;
        public int letters = 2000;
        public string[] names = new string[0];
        public string[] dates = new string[0];
        public string[] strokes = new string[0];

        /// <summary>The companies this player can sign for.</summary>
        public long[] companies = new long[0];
        public string[] companyNames = new string[0];

        public bool Can(PaperCan what)
        {
            return (can & (int)what) != 0;
        }
    }

    [Serializable]
    public sealed class PaperTemplate
    {
        public string id = string.Empty;
        public string name = string.Empty;
        public string title = string.Empty;
        public string text = string.Empty;
    }

    /// <summary>The texts to start from, in Resources/Papers/Templates.json. "{me}" and "{date}" are filled in; the dots are for the writer.</summary>
    public static class PaperTemplates
    {
        public const string Dots = "......";

        [Serializable]
        private sealed class File
        {
            public PaperTemplate[] templates = new PaperTemplate[0];
        }

        private static PaperTemplate[] all;

        public static PaperTemplate[] All => all ?? (all = JsonUtility.FromJson<File>(Resources.Load<TextAsset>("Papers/Templates").text).templates);

        public static PaperTemplate Find(string id)
        {
            return Array.Find(All, t => t.id == id);
        }
    }
}
