using NUnit.Framework;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Tests.EditMode
{
    public sealed class TestsArguments
    {
        [Test]
        public void LitLesValeursEtLesDrapeaux()
        {
            var arguments = new ArgumentsLancement(new[] { "jeu.exe", "-playerId", "joueur2", "-testDemarrage", "-testVr" });

            Assert.IsTrue(arguments.TryValeur("PLAYERID", out var id));
            Assert.AreEqual("joueur2", id);
            Assert.IsTrue(arguments.Contient(ArgumentsLancement.TestDemarrage));
            Assert.IsFalse(arguments.TryValeur(ArgumentsLancement.TestDemarrage, out _));
            Assert.IsFalse(arguments.Contient("absent"));
        }

        [TestCase("-playerId=joueur2", "joueur2")]
        [TestCase("-playerId=", "")]
        [TestCase("-playerId=a=b", "a=b")]
        public void AccepteLeSigneEgal(string argument, string attendu)
        {
            var arguments = new ArgumentsLancement(new[] { "jeu.exe", argument, "suite" });

            arguments.TryValeur(ArgumentsLancement.IdJoueur, out var id);
            Assert.IsTrue(arguments.Contient(ArgumentsLancement.IdJoueur));
            Assert.AreEqual(attendu, id);
        }

        [Test]
        public void AccepteUneValeurNegative()
        {
            Assert.IsTrue(new ArgumentsLancement(new[] { "-decalage", "-5" }).TryValeur("decalage", out var valeur));
            Assert.AreEqual("-5", valeur);
        }
    }
}
