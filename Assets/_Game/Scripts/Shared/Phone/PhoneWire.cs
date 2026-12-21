using System;

namespace CityGame.Phones
{
    /// <summary>What a client can ask of its phone. The server checks every one.</summary>
    public enum PhoneOp : byte
    {
        Open = 1,
        EnterPin = 2,
        SetPin = 3,
        ClearPin = 4,
        SetSilent = 5,
        AddContact = 6,
        RemoveContact = 7,
        ShareNumber = 8,
        SendText = 9,
        OpenChat = 10,
        CreateGroup = 11,
        AddMember = 12,
        LeaveGroup = 13,
        DeleteMessage = 14,
        Block = 15,
        Unblock = 16,
        Report = 17,
        Call = 18,
        Answer = 19,
        HangUp = 20,
        SaveNote = 21,
        DeleteNote = 22,
        InstallApp = 23,
        RemoveApp = 24,
        Bank = 25,
        Cars = 26,
        /// <summary>text = the brand app.</summary>
        BrandCars = 27,
        /// <summary>text = the brand app, id = the car, text2 = lock, find, heat or auto, on = the new state.</summary>
        CarCommand = 28,

        /// <summary>number = the person to add to the call you are in.</summary>
        AddToCall = 29,

        /// <summary>on = the speaker of the call is on.</summary>
        CallSpeaker = 30,

        /// <summary>on = the microphone is off for the call.</summary>
        CallMic = 31
    }

    /// <summary>What the server tells a phone.</summary>
    public enum PhoneSection : byte
    {
        Me = 1,
        Contacts = 2,
        Blocks = 3,
        Chats = 4,
        Messages = 5,
        Calls = 6,
        Notes = 7,
        Apps = 8,
        Bank = 9,
        Cars = 10,
        Call = 11,
        Card = 12,
        Result = 13,
        BrandCars = 14
    }

    /// <summary>One request. Only the fields an op needs are filled in.</summary>
    [Serializable]
    public sealed class PhoneRequest
    {
        public const int MaxBytes = 20000;

        /// <summary>A new group starts with at most this many people; more can be added one by one, without a limit.</summary>
        public const int MaxNumbers = 100;

        public long id;
        public long id2;
        public string number = string.Empty;
        public string text = string.Empty;
        public string text2 = string.Empty;
        public bool on;
        public string[] numbers = new string[0];
    }

    [Serializable]
    public sealed class PhoneMeView
    {
        public string number;
        public bool hasPin;

        /// <summary>The PIN was not entered yet since logging in: nothing private is sent.</summary>
        public bool needPin;
        public bool locked;
        public bool silent;
        public int maxText;
        public int maxNotes;
        public int maxNoteLength;
        public int unread;
    }

    [Serializable]
    public struct PhoneContactView
    {
        public long id;
        public string number;
        public string name;
    }

    [Serializable]
    public sealed class PhoneContactsView
    {
        public PhoneContactView[] items;
    }

    [Serializable]
    public sealed class PhoneBlocksView
    {
        public string[] numbers;
    }

    [Serializable]
    public sealed class PhoneChatView
    {
        public long id;
        public bool group;
        public string title;

        /// <summary>Everybody else in the chat.</summary>
        public string[] members;
        public int unread;
        public string lastText;
        public long lastAt;
    }

    [Serializable]
    public sealed class PhoneChatsView
    {
        public PhoneChatView[] items;
    }

    [Serializable]
    public sealed class PhoneMessageView
    {
        public long id;

        /// <summary>The sender's number, empty for your own messages.</summary>
        public string sender;
        public string text;
        public bool deleted;

        /// <summary>Unix seconds.</summary>
        public long at;

        /// <summary>Your own messages: 0 sent, 1 delivered, 2 read (by everybody in the chat).</summary>
        public int state;
    }

    [Serializable]
    public sealed class PhoneMessagesView
    {
        public long chat;

        /// <summary>First part of the complete list (forget what was there); otherwise add, or replace by id.</summary>
        public bool fresh;
        public PhoneMessageView[] items;
    }

    [Serializable]
    public struct PhoneCallView
    {
        public string number;
        public bool incoming;
        public int outcome;
        public int seconds;
        public long at;
    }

    [Serializable]
    public sealed class PhoneCallsView
    {
        public PhoneCallView[] items;
    }

    [Serializable]
    public struct PhoneNoteView
    {
        public long id;
        public string text;
        public long at;
    }

    [Serializable]
    public sealed class PhoneNotesView
    {
        public PhoneNoteView[] items;
    }

    [Serializable]
    public sealed class PhoneAppsView
    {
        public string[] installed;

        /// <summary>The car brand apps that fit the owner's cars, installed or not.</summary>
        public string[] fitting;
    }

    [Serializable]
    public struct PhoneBankRow
    {
        public long at;
        public string text;
        public long cents;
    }

    [Serializable]
    public sealed class PhoneBankView
    {
        public long balance;
        public PhoneBankRow[] rows;
    }

    [Serializable]
    public struct PhoneCarView
    {
        public string name;
        public string plate;
        public float x;
        public float z;
    }

    [Serializable]
    public sealed class PhoneCarsView
    {
        public PhoneCarView[] cars;

        /// <summary>Your cars without a tracker.</summary>
        public int untracked;
    }

    [Serializable]
    public struct PhoneBrandCarView
    {
        public long id;
        public string name;
        public string plate;
        public float x;
        public float z;
        public bool locked;
        public bool heating;
        public bool autoUnlock;
    }

    [Serializable]
    public sealed class PhoneBrandCarsView
    {
        public string app;
        public PhoneBrandCarView[] cars;
    }

    public enum CallPhase : byte
    {
        None = 0,
        Outgoing = 1,
        Incoming = 2,
        Connected = 3,
        Ended = 4
    }

    [Serializable]
    public sealed class PhoneCallStateView
    {
        public int phase;
        public string number;

        /// <summary>The numbers of the other people who are connected (a call of three or more).</summary>
        public string[] others = new string[0];
        public int ringing;
        public bool speaker;
        public bool micOff;

        /// <summary>How many people may be in one call.</summary>
        public int max;

        /// <summary>Why it ended, ready to show.</summary>
        public string text;
    }

    [Serializable]
    public sealed class PhoneCardView
    {
        public string number;
        public string name;
    }

    [Serializable]
    public sealed class PhoneResultView
    {
        public int op;
        public bool ok;
        public string text;

        /// <summary>The chat or note it was about.</summary>
        public long id;
    }
}
