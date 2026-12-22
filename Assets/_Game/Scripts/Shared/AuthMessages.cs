using System;

namespace CityGame.Net
{
    /// <summary>Result codes of the auth API (the client picks its behaviour by code, the text is for the player).</summary>
    public static class AuthCodes
    {
        public const string Ok = "ok";
        public const string BadRequest = "bad_request";
        public const string Invalid = "invalid";
        public const string WrongLogin = "wrong_login";
        public const string NameTaken = "name_taken";
        public const string Banned = "banned";
        public const string BadInvite = "bad_invite";
        public const string RulesRequired = "rules_required";
        public const string AlreadyOnline = "already_online";
        public const string ServerFull = "server_full";
        public const string TooMany = "too_many";
        public const string UpdateGame = "update_game";
        public const string Unavailable = "unavailable";
    }

    /// <summary>Texts used by both the auth API and the game connection.</summary>
    public static class AuthTexts
    {
        public const string UpdateGame = "Update the game: your version does not match the server.";
        public const string ServerFull = "Server is full. Try again later.";
        public const string AlreadyOnline = "This account is already in the game on another computer. Log out there first.";
        public const string WrongLogin = "Wrong username or password.";
        public const string Unavailable = "The server is temporarily unavailable. Try again in a minute.";
        /// <summary>The same for every reason, so nobody can find out which codes exist.</summary>
        public const string BadInvite = "That invite code is not valid or has expired.";
        public const string LoginExpired = "Your login expired. Log in again.";
    }

    /// <summary>Body of POST /register and POST /login (login ignores the email and the invite code).</summary>
    [Serializable]
    public class AuthRequest
    {
        public int protocol;
        public string username;
        public string password;
        public string email;

        /// <summary>Register only: who makes a new account needs an invite.</summary>
        public string invite_code;

        /// <summary>Rules version the player ticked the box for; 0 = not accepted now.</summary>
        public int accept_rules;
    }

    /// <summary>Answer of the auth API.</summary>
    [Serializable]
    public class AuthResponse
    {
        public bool ok;
        public string code;
        public string message;

        /// <summary>Single-use ticket for the game connection (login only).</summary>
        public string token;

        public string username;
        public int retry_seconds;
    }
}
