using NUnit.Framework;

/// How sums of money are written.
public class WalletTests
{
    [Test]
    public void ButtonsShowMoneyShort()
    {
        Assert.AreEqual("0", Wallet.Short(0)); Assert.AreEqual("700", Wallet.Short(700));
        Assert.AreEqual("90 ming", Wallet.Short(90000)); Assert.AreEqual("6,5 ming", Wallet.Short(6500)); Assert.AreEqual("990 ming", Wallet.Short(990000));
        Assert.AreEqual("1 mln", Wallet.Short(1000000)); Assert.AreEqual("12,73 mln", Wallet.Short(12730000)); Assert.AreEqual("350 mln", Wallet.Short(350000000)); Assert.AreEqual("62,9 mln", Wallet.Short(62900000));
        Assert.AreEqual("1,05 mlrd", Wallet.Short(1050000000)); Assert.AreEqual("10 mlrd", Wallet.Short(10000000000));
    }

    [Test]
    public void AShortSumIsNeverMoreThanTheRealOne() { Assert.AreEqual("12,73 mln", Wallet.Short(12739999)); Assert.AreEqual("999,99 mln", Wallet.Short(999999999)); }

    [Test]
    public void ALongSumHasSpaces() => Assert.AreEqual("1 500 000 so‘m", Wallet.Som(1500000));
}
