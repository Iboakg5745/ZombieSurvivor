using NUnit.Framework;
using ZombieSurvivor.Reseau;

namespace ZombieSurvivor.Tests.EditMode
{
    public sealed class TestsAdresses
    {
        [TestCase("192.168.1.20", "192.168.1.20", 7777)]
        [TestCase("  192.168.1.20:7800 ", "192.168.1.20", 7800)]
        [TestCase("monserveur.fr", "monserveur.fr", 7777)]
        [TestCase("monserveur.fr:9000", "monserveur.fr", 9000)]
        [TestCase("localhost", "localhost", 7777)]
        [TestCase("2a01:e0a:1::5", "2a01:e0a:1::5", 7777)]
        [TestCase("[2a01:e0a:1::5]:7778", "2a01:e0a:1::5", 7778)]
        public void UneAdresseCorrecteEstLue(string texte, string adresse, int port)
        {
            Assert.IsTrue(AdressesReseau.Lire(texte, AdressesReseau.PortParDefaut, out var lue, out var portLu));
            Assert.AreEqual(adresse, lue);
            Assert.AreEqual(port, portLu);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("192.168.1.20:")]
        [TestCase("192.168.1.20:0")]
        [TestCase("192.168.1.20:99999")]
        [TestCase("mon serveur")]
        [TestCase("http://monserveur.fr")]
        public void UneAdresseFausseEstRefusee(string texte) =>
            Assert.IsFalse(AdressesReseau.Lire(texte, AdressesReseau.PortParDefaut, out _, out _));

        [Test]
        public void LesAdressesDuPcSontEnIpv4() =>
            Assert.That(AdressesReseau.Locales(), Is.All.Matches(@"^\d+\.\d+\.\d+\.\d+$"));
    }
}
