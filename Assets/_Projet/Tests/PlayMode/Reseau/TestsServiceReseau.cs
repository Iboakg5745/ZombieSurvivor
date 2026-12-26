using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvivor.Reseau;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>De vraies connexions UDP, entre un hôte et des invités du même PC.</summary>
    public sealed class TestsServiceReseau
    {
        readonly List<ServiceReseau> m_Services = new();
        readonly Dictionary<ServiceReseau, List<EvenementReseau>> m_Recus = new();
        ushort m_Port;
        ServiceReseau m_Hote;

        [SetUp]
        public void Ouvrir()
        {
            m_Port = PortLibre();
            m_Hote = Creer();
        }

        [UnityTearDown]
        public IEnumerator Fermer()
        {
            foreach (var service in m_Services)
                service.Fermer("Fin du test.");
            m_Services.Clear();
            m_Recus.Clear();
            yield return null;
            yield return null;
            Assert.IsNull(GameObject.Find("Réseau"), "Rien ne doit rester après la fermeture.");
        }

        static ushort PortLibre()
        {
            using var socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            return (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
        }

        ServiceReseau Creer()
        {
            var service = new ServiceReseau();
            m_Services.Add(service);
            m_Recus[service] = new List<EvenementReseau>();
            return service;
        }

        ServiceReseau Inviter(string adresse = "127.0.0.1", params byte[] demande)
        {
            var invite = Creer();
            invite.Rejoindre(adresse, m_Port, demande);
            return invite;
        }

        /// <summary>Avance jusqu'à ce que le service ait reçu cet événement, le garde dans m_Dernier et l'enlève.</summary>
        IEnumerator Attendre(ServiceReseau service, TypeEvenement type, float secondes = 5f)
        {
            for (var fin = Time.realtimeSinceStartup + secondes; Time.realtimeSinceStartup < fin;)
            {
                Lire();
                var place = m_Recus[service].FindIndex(e => e.Type == type);
                if (place >= 0)
                {
                    m_Dernier = m_Recus[service][place];
                    m_Recus[service].RemoveAt(place);
                    yield break;
                }
                yield return null;
            }
            Assert.Fail($"Événement {type} jamais reçu.");
        }

        EvenementReseau m_Dernier;

        void Lire()
        {
            foreach (var service in m_Services)
            {
                service.Actualiser(Time.realtimeSinceStartupAsDouble);
                while (service.Suivant(out var evenement))
                {
                    if (evenement.Octets != null)
                        evenement.Octets = evenement.Octets.AsSpan(0, evenement.Longueur).ToArray();
                    m_Recus[service].Add(evenement);
                }
            }
        }

        void OuvrirHote(Func<byte[], string> examiner = null) =>
            Assert.IsTrue(m_Hote.Ouvrir(m_Port, examiner ?? (_ => null), out var erreur), erreur);

        [UnityTest]
        public IEnumerator DeuxInvitesParlentAvecLHote()
        {
            OuvrirHote();
            var premier = Inviter("127.0.0.1", 1, 2, 3);
            yield return Attendre(premier, TypeEvenement.Connecte);
            yield return Attendre(m_Hote, TypeEvenement.Arrivee);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, m_Dernier.Octets);
            var numeroPremier = m_Dernier.Client;

            var second = Inviter("localhost", 9); // un nom de domaine
            yield return Attendre(second, TypeEvenement.Connecte);
            yield return Attendre(m_Hote, TypeEvenement.Arrivee);
            var numeroSecond = m_Dernier.Client;
            Assert.AreNotEqual(numeroPremier, numeroSecond);

            var long1 = new byte[20000]; // plus qu'un paquet : découpé puis recollé
            for (var i = 0; i < long1.Length; i++)
                long1[i] = (byte)(i * 7);
            m_Hote.Envoyer(numeroPremier, long1, long1.Length, true, 0d);
            yield return Attendre(premier, TypeEvenement.Message);
            CollectionAssert.AreEqual(long1, m_Dernier.Octets);

            second.Envoyer(0, new byte[] { 42 }, 1, false, 0d);
            yield return Attendre(m_Hote, TypeEvenement.Message);
            Assert.AreEqual(numeroSecond, m_Dernier.Client);
            CollectionAssert.AreEqual(new byte[] { 42 }, m_Dernier.Octets);
            Assert.IsEmpty(m_Recus[premier].FindAll(e => e.Type == TypeEvenement.Message));

            for (var i = 0; i < 300; i++)
                premier.Envoyer(0, BitConverter.GetBytes(i), 4, true, 0d);
            for (var i = 0; i < 300; i++)
            {
                yield return Attendre(m_Hote, TypeEvenement.Message);
                Assert.AreEqual(i, BitConverter.ToInt32(m_Dernier.Octets, 0), "Fiable : tout arrive, dans l'ordre.");
            }

            premier.Fermer(null);
            yield return Attendre(m_Hote, TypeEvenement.Depart);
            Assert.AreEqual(numeroPremier, m_Dernier.Client);
            second.Envoyer(0, new byte[] { 7 }, 1, true, 0d);
            yield return Attendre(m_Hote, TypeEvenement.Message);
            Assert.AreEqual(numeroSecond, m_Dernier.Client, "Le départ d'un invité ne gêne pas l'autre.");
        }

        [UnityTest]
        public IEnumerator UnRefusDonneSaRaison()
        {
            OuvrirHote(demande => demande[0] == 1 ? null : "La partie est pleine (8 joueurs).");
            var refuse = Inviter("127.0.0.1", 0);
            yield return Attendre(refuse, TypeEvenement.Coupure);
            Assert.AreEqual("La partie est pleine (8 joueurs).", m_Dernier.Raison);
            Assert.IsEmpty(m_Recus[m_Hote], "L'hôte ne voit pas un joueur refusé.");

            refuse.Rejoindre("127.0.0.1", m_Port, new byte[] { 1 }); // le même objet peut réessayer
            yield return Attendre(refuse, TypeEvenement.Connecte);
        }

        [UnityTest]
        public IEnumerator LHoteFermeEtLInviteSaitPourquoi()
        {
            OuvrirHote();
            var invite = Inviter();
            yield return Attendre(m_Hote, TypeEvenement.Arrivee);
            yield return Attendre(invite, TypeEvenement.Connecte);
            m_Hote.Fermer("L'hôte a fermé la partie.");
            yield return Attendre(invite, TypeEvenement.Coupure);
            Assert.AreEqual("L'hôte a fermé la partie.", m_Dernier.Raison);

            yield return null;
            OuvrirHote(); // le port est rendu
            invite.Rejoindre("127.0.0.1", m_Port, new byte[] { 1 });
            yield return Attendre(invite, TypeEvenement.Connecte);
        }

        [UnityTest]
        public IEnumerator LHoteRenvoieUnInvite()
        {
            OuvrirHote();
            var invite = Inviter();
            yield return Attendre(m_Hote, TypeEvenement.Arrivee);
            m_Hote.Deconnecter(m_Dernier.Client, "Ton identifiant est déjà dans la partie.");
            yield return Attendre(invite, TypeEvenement.Coupure);
            Assert.AreEqual("Ton identifiant est déjà dans la partie.", m_Dernier.Raison);
            yield return Attendre(m_Hote, TypeEvenement.Depart);
        }

        [UnityTest]
        public IEnumerator SansHoteLeMessageEstClair()
        {
            LogAssert.Expect(LogType.Error, new Regex("Failed to connect to server"));
            var invite = Creer();
            invite.DelaiConnexion = 1f;
            invite.Rejoindre("127.0.0.1", m_Port, new byte[] { 1 });
            yield return Attendre(invite, TypeEvenement.Coupure);
            StringAssert.StartsWith("Serveur injoignable : 127.0.0.1", m_Dernier.Raison);
        }

        [UnityTest]
        public IEnumerator UnDomaineInconnuEstSignale()
        {
            var invite = Inviter("ce-nom-n-existe-pas.invalid", 1);
            yield return Attendre(invite, TypeEvenement.Coupure, 10f);
            StringAssert.StartsWith("Adresse introuvable", m_Dernier.Raison);
        }

        [UnityTest]
        public IEnumerator UnPortPrisEstSignale()
        {
            using var occupe = new UdpClient(new IPEndPoint(IPAddress.Any, m_Port));
            Assert.IsFalse(m_Hote.Ouvrir(m_Port, _ => null, out var erreur));
            StringAssert.Contains($"{m_Port} (UDP) est déjà utilisé", erreur);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LesPertesSimuleesNeTouchentPasLesMessagesFiables()
        {
            OuvrirHote();
            var invite = Inviter();
            yield return Attendre(m_Hote, TypeEvenement.Arrivee);
            yield return Attendre(invite, TypeEvenement.Connecte);
            (invite.Retard, invite.Gigue, invite.Perte) = (0.05d, 0.03d, 0.5d);
            var debut = Time.realtimeSinceStartupAsDouble;
            for (var i = 0; i < 100; i++)
            {
                invite.Envoyer(0, new byte[] { 1, (byte)i }, 2, true, debut);
                invite.Envoyer(0, new byte[] { 0, (byte)i }, 2, false, debut);
            }
            for (var i = 0; i < 100; i++)
            {
                do
                    yield return Attendre(m_Hote, TypeEvenement.Message);
                while (m_Dernier.Octets[0] == 0);
                Assert.AreEqual(i, m_Dernier.Octets[1]);
                Assert.GreaterOrEqual(Time.realtimeSinceStartupAsDouble - debut, 0.05d);
            }
        }
    }
}
