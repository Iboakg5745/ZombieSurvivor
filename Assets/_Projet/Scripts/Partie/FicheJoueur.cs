using ZombieSurvivor.Armes;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Partie
{
    public enum SituationJoueur : byte
    {
        /// <summary>Spectateur jusqu'au prochain round : vient d'arriver ou de revenir.</summary>
        Attente,
        Debout,
        ATerre,

        /// <summary>Revient au prochain round avec l'équipement de départ.</summary>
        Mort
    }

    /// <summary>État d'un joueur connu de tous. Décidé par le serveur, envoyé en entier à chaque changement.</summary>
    public sealed class FicheJoueur
    {
        /// <summary>Emplacements d'arme possibles. Le troisième s'ouvre avec un atout.</summary>
        public const int Emplacements = 3;

        /// <summary>Numéro dans la partie, le même après une reconnexion.</summary>
        public byte Numero;
        public string Pseudo = string.Empty;
        public bool Connecte;
        public SituationJoueur Situation;
        public ushort Vie;
        public ushort VieMaximale;
        public int Points;
        public readonly EtatArme[] Armes = { EtatArme.Aucune, EtatArme.Aucune, EtatArme.Aucune };
        public byte EmplacementsOuverts = 2;

        /// <summary>Un bit par <see cref="Atout"/> possédé. Tous perdus à la mort.</summary>
        public byte Atouts;
        public byte Grenades;
        public GenreEquipement Equipement;
        public byte NombreEquipement;

        /// <summary>Dernier round où le joueur a pris un équipement à un établi : un seul par round.</summary>
        public ushort DernierRetrait;

        /// <summary>Dernier geste traité par le serveur : ceux d'après sont encore en route.</summary>
        public ushort DernierGeste;

        /// <summary>Fois où un joueur seul peut encore se relever sans aide.</summary>
        public byte ReanimationsSeul;

        /// <summary>
        /// Heure de la mort sans aide, ou du relèvement automatique si <see cref="SeReleveSeul"/>.
        /// Pendant une réanimation, le compte s'arrête : c'est alors la durée qui restait.
        /// </summary>
        public double FinATerre;
        public bool SeReleveSeul;

        /// <summary>Joueur en train de réanimer celui-ci, ou -1.</summary>
        public int Reanimateur = -1;
        public double FinReanimation;

        public ushort Eliminations;
        public ushort TirsTete;
        public ushort Chutes;
        public ushort Reanimations;

        public bool EnVie => Connecte && Situation is SituationJoueur.Debout or SituationJoueur.ATerre;

        /// <summary>Vrai si le joueur a cet atout.</summary>
        public bool A(Atout atout) => (Atouts & 1 << (int)atout) != 0;

        public int NombreAtouts
        {
            get
            {
                var nombre = 0;
                for (int reste = Atouts; reste != 0; reste &= reste - 1)
                    nombre++;
                return nombre;
            }
        }

        /// <summary>Secondes avant la mort sans aide, ou avant de se relever seul.</summary>
        public double AgonieRestante(double heureServeur) => Reanimateur >= 0 ? FinATerre : FinATerre - heureServeur;

        /// <summary>Premier emplacement libre, ou -1.</summary>
        public int EmplacementLibre()
        {
            for (var i = 0; i < EmplacementsOuverts; i++)
            {
                if (Armes[i].EstVide)
                    return i;
            }
            return -1;
        }

        /// <summary>Emplacement qui contient cette arme, ou -1.</summary>
        public int EmplacementDe(int arme)
        {
            for (var i = 0; i < Emplacements; i++)
            {
                if (!Armes[i].EstVide && Armes[i].Arme == arme)
                    return i;
            }
            return -1;
        }

        public void Ecrire(TamponEcriture message)
        {
            message.Octet(Numero).Texte(Pseudo)
                .Octet((byte)((byte)Situation | (Connecte ? 8 : 0) | (SeReleveSeul ? 16 : 0) | EmplacementsOuverts << 5))
                .Court(Vie).Court(VieMaximale).Entier(Points).Court(DernierGeste).Octet(ReanimationsSeul)
                .Temps(FinATerre).Octet((byte)(Reanimateur + 1)).Temps(FinReanimation)
                .Court(Eliminations).Court(TirsTete).Court(Chutes).Court(Reanimations)
                .Octet(Atouts).Octet(Grenades).Octet((byte)Equipement).Octet(NombreEquipement).Court(DernierRetrait);
            foreach (var arme in Armes)
                arme.Ecrire(message);
        }

        public void Copier(FicheJoueur autre)
        {
            Numero = autre.Numero;
            Pseudo = autre.Pseudo;
            Connecte = autre.Connecte;
            Situation = autre.Situation;
            Vie = autre.Vie;
            VieMaximale = autre.VieMaximale;
            Points = autre.Points;
            System.Array.Copy(autre.Armes, Armes, Emplacements);
            EmplacementsOuverts = autre.EmplacementsOuverts;
            DernierGeste = autre.DernierGeste;
            ReanimationsSeul = autre.ReanimationsSeul;
            FinATerre = autre.FinATerre;
            SeReleveSeul = autre.SeReleveSeul;
            Reanimateur = autre.Reanimateur;
            FinReanimation = autre.FinReanimation;
            Eliminations = autre.Eliminations;
            TirsTete = autre.TirsTete;
            Chutes = autre.Chutes;
            Reanimations = autre.Reanimations;
            Atouts = autre.Atouts;
            Grenades = autre.Grenades;
            Equipement = autre.Equipement;
            NombreEquipement = autre.NombreEquipement;
            DernierRetrait = autre.DernierRetrait;
        }

        /// <summary>Remplace tout le contenu par celui du message.</summary>
        public void Lire(TamponLecture message)
        {
            Numero = message.Octet();
            Pseudo = message.Texte();
            var drapeaux = message.Octet();
            Situation = (SituationJoueur)(drapeaux & 7);
            Connecte = (drapeaux & 8) != 0;
            SeReleveSeul = (drapeaux & 16) != 0;
            EmplacementsOuverts = (byte)(drapeaux >> 5);
            Vie = message.Court();
            VieMaximale = message.Court();
            Points = message.Entier();
            DernierGeste = message.Court();
            ReanimationsSeul = message.Octet();
            FinATerre = message.Temps();
            Reanimateur = message.Octet() - 1;
            FinReanimation = message.Temps();
            Eliminations = message.Court();
            TirsTete = message.Court();
            Chutes = message.Court();
            Reanimations = message.Court();
            Atouts = message.Octet();
            Grenades = message.Octet();
            Equipement = (GenreEquipement)message.Octet();
            NombreEquipement = message.Octet();
            DernierRetrait = message.Court();
            for (var i = 0; i < Emplacements; i++)
                Armes[i] = EtatArme.Lire(message);
        }
    }
}
