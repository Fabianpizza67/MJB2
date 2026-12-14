using System;
using System.Globalization;
using CityGame.Economy;

namespace CityGame.Server
{
    /// <summary>How log rows look in the admin panel (the same for both stores).</summary>
    public static class LogLines
    {
        public static string Login(DateTime at, string name, string ip, string result)
        {
            return Time(at) + name + "  " + ip + "  " + result;
        }

        public static string Money(DateTime at, string from, string fromKind, string to, string toKind, long amountCents, string reason)
        {
            return Time(at) + from + " (" + fromKind + ") -> " + to + " (" + toKind + ")  "
                + (amountCents / 100m).ToString("0.00", CultureInfo.InvariantCulture) + " EUR  " + reason;
        }

        public static string Admin(DateTime at, string admin, string action)
        {
            return Time(at) + admin + ": " + action;
        }

        public static string KindName(MoneyKind kind)
        {
            return kind == MoneyKind.Cash ? "cash" : "bank";
        }

        private static string Time(DateTime at)
        {
            return at.ToString("MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  ";
        }
    }
}
