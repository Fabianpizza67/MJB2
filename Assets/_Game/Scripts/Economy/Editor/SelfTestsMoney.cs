using CityGame.Core.EditorTools;

namespace CityGame.Economy.EditorTools
{
    /// <summary>Money math and the test wallet: card fee, formatting, parsing and transfers.</summary>
    public static class SelfTestsMoney
    {
        public static void Run()
        {
            SelfTests.Check(Money.CardFee(0) == 0, "card fee of nothing is 0");
            SelfTests.Check(Money.CardFee(49) == 0, "card fee of 0,49 rounds to 0");
            SelfTests.Check(Money.CardFee(50) == 1, "card fee of 0,50 rounds half up to 1 cent");
            SelfTests.Check(Money.CardFee(1000) == 10, "card fee of 10,00 is 0,10");
            SelfTests.Check(Money.CardFee(1549) == 15, "card fee of 15,49 is 0,15");
            SelfTests.Check(Money.CardFee(5000) == 50, "card fee of 50,00 is exactly the 0,50 cap");
            SelfTests.Check(Money.CardFee(250000) == 50, "card fee never exceeds 0,50");

            SelfTests.Check(Money.Format(129) == "€ 1,29", "format 129 cents");
            SelfTests.Check(Money.Format(123456) == "€ 1.234,56", "format with thousands separator");
            SelfTests.Check(Money.Format(-5) == "-€ 0,05", "format negative");
            SelfTests.Check(Money.TryParseEuros("1,29", out long a) && a == 129, "parse 1,29");
            SelfTests.Check(Money.TryParseEuros("€ 2.5", out long b) && b == 250, "parse € 2.5");
            SelfTests.Check(Money.TryParseEuros("3", out long c) && c == 300, "parse 3");
            SelfTests.Check(!Money.TryParseEuros("1,2,3", out _) && !Money.TryParseEuros("abc", out _) &&
                            !Money.TryParseEuros("-1", out _) && !Money.TryParseEuros("1,234", out _), "parse rejects junk");

            TestWalletService wallet = new TestWalletService();
            SelfTests.Check(wallet.Open("player:1", Wallets.StartCashCents, Wallets.StartBankCents), "open a player account");
            SelfTests.Check(!wallet.Open("player:1", 1, 1), "an account opens only once");
            SelfTests.Check(wallet.GetCash("player:1") == 50000 && wallet.GetBank("player:1") == 50000, "players start with 500,00 cash and 500,00 bank");
            wallet.Open("shop:test", 0, 0);

            SelfTests.Check(wallet.TryTransfer("player:1", MoneyKind.Bank, "shop:test", MoneyKind.Bank, 1234, "test"), "bank transfer succeeds");
            SelfTests.Check(wallet.GetBank("player:1") == 48766 && wallet.GetBank("shop:test") == 1234, "bank transfer moves exactly the amount");
            SelfTests.Check(!wallet.TryTransfer("player:1", MoneyKind.Cash, "shop:test", MoneyKind.Bank, 50001, "test"), "cannot pay more cash than you have");
            SelfTests.Check(wallet.GetCash("player:1") == 50000, "a failed transfer changes nothing");
            SelfTests.Check(!wallet.TryTransfer("player:1", MoneyKind.Cash, "shop:test", MoneyKind.Bank, 0, "test") &&
                            !wallet.TryTransfer("player:1", MoneyKind.Cash, "shop:test", MoneyKind.Bank, -5, "test"), "zero and negative amounts are refused");
            SelfTests.Check(!wallet.TryTransfer("player:1", MoneyKind.Cash, "nobody", MoneyKind.Cash, 10, "test"), "unknown accounts are refused");
            SelfTests.Check(wallet.TryTransfer("player:1", MoneyKind.Cash, "player:1", MoneyKind.Bank, 100, "deposit") &&
                            wallet.GetCash("player:1") == 49900 && wallet.GetBank("player:1") == 48866, "cash to own bank works");
            SelfTests.Check(wallet.TryTransfer("shop:test", MoneyKind.Bank, Wallets.External, MoneyKind.Bank, 34, "fee") &&
                            wallet.GetBank("shop:test") == 1200, "paying the outside world removes money");
            SelfTests.Check(wallet.AddCash("player:1", 100, "gift") && wallet.GetCash("player:1") == 50000, "AddCash adds cash");
            SelfTests.Check(!wallet.AddCash("player:1", -100, "steal"), "AddCash refuses negative amounts");
        }
    }
}
