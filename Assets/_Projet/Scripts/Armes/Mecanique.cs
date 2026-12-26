using UnityEngine;

namespace ZombieSurvivor.Armes
{
    /// <summary>Gestes possibles sur une arme. L'ordre part sur le réseau : ajouter à la fin.</summary>
    public enum ActionArme : byte
    {
        Tirer,
        EjecterChargeur,
        InsererChargeur,

        /// <summary>Glissière ou verrou tiré en arrière. Éjecte ce que contient la chambre.</summary>
        OuvrirCulasse,

        /// <summary>Glissière relâchée ou verrou refermé. Fait monter une cartouche.</summary>
        FermerCulasse,

        /// <summary>Cartouches poussées d'une lame-chargeur dans le magasin fixe.</summary>
        GarnirMagasin
    }

    /// <summary>
    /// Règles de fonctionnement des armes. Le joueur les applique tout de suite, le serveur les applique
    /// de son côté : comme le code est le même, les deux arrivent au même résultat.
    /// En VR, chaque geste est fait à la main. Sur écran plat, l'animation de rechargement les enchaîne.
    /// </summary>
    public static class Mecanique
    {
        /// <summary>Applique un geste. Renvoie faux, sans rien changer, si l'arme ne le permet pas.</summary>
        public static bool Appliquer(ref EtatArme etat, ActionArme action, DonneesArme arme)
        {
            if (etat.EstVide || arme == null)
                return false;

            return action switch
            {
                ActionArme.Tirer => Tirer(ref etat, arme),
                ActionArme.EjecterChargeur => EjecterChargeur(ref etat, arme),
                ActionArme.InsererChargeur => InsererChargeur(ref etat, arme),
                ActionArme.OuvrirCulasse => OuvrirCulasse(ref etat),
                ActionArme.FermerCulasse => FermerCulasse(ref etat),
                ActionArme.GarnirMagasin => GarnirMagasin(ref etat, arme),
                _ => false
            };
        }

        public static bool PeutTirer(in EtatArme etat) =>
            !etat.EstVide && etat.Chambre == Chambre.Cartouche && !etat.CulasseOuverte;

        /// <summary>Arme neuve : une cartouche dans la chambre et le magasin plein, réserve en plus.</summary>
        public static EtatArme Neuve(byte numero, DonneesArme arme) => new()
        {
            Arme = numero,
            Magasin = (byte)(arme.mecanisme == Mecanisme.VerrouLameChargeur ? arme.capacite - 1 : arme.capacite),
            Reserve = (ushort)arme.reserveDepart,
            Chambre = Chambre.Cartouche,
            ChargeurEnPlace = true
        };

        /// <summary>Cartouches qu'une arme peut contenir, chambre comprise.</summary>
        public static int ChargeMaximale(DonneesArme arme) =>
            arme.mecanisme == Mecanisme.VerrouLameChargeur ? arme.capacite : arme.capacite + 1;

        /// <summary>
        /// Prochain geste pour rendre l'arme prête et pleine, ou null si elle l'est déjà ou s'il n'y a plus de munitions.
        /// Sert à l'animation sur écran plat et aux aides affichées en VR.
        /// </summary>
        public static ActionArme? ProchainGeste(in EtatArme etat, DonneesArme arme)
        {
            if (etat.EstVide)
                return null;

            if (arme.mecanisme == Mecanisme.ChargeurAmovible)
            {
                if (!etat.ChargeurEnPlace)
                    return etat.Reserve > 0 ? ActionArme.InsererChargeur : null;
                // Chambre comprise : sinon, après un rechargement à vide, le chargeur à peine remis ressortirait aussitôt.
                if (etat.Reserve > 0 && (etat.Magasin == 0 || PeutTirer(etat)) && etat.Chargees < arme.capacite)
                    return ActionArme.EjecterChargeur;
                if (etat.Chambre != Chambre.Cartouche && etat.Magasin > 0)
                    return etat.CulasseOuverte ? ActionArme.FermerCulasse : ActionArme.OuvrirCulasse;
                return etat.CulasseOuverte && etat.Magasin > 0 ? ActionArme.FermerCulasse : null;
            }

            if (etat.CulasseOuverte)
                return etat.Magasin < arme.capacite && etat.Reserve > 0 ? ActionArme.GarnirMagasin : ActionArme.FermerCulasse;
            if (etat.Chargees >= arme.capacite || etat.Reserve == 0 && (PeutTirer(etat) || etat.Magasin == 0))
                return null;
            return ActionArme.OuvrirCulasse;
        }

        static bool Tirer(ref EtatArme etat, DonneesArme arme)
        {
            if (!PeutTirer(etat))
                return false;

            if (arme.mecanisme == Mecanisme.VerrouLameChargeur)
            {
                etat.Chambre = Chambre.Douille; // reste là tant que le verrou n'est pas manœuvré
                return true;
            }

            etat.Chambre = Chambre.Vide;
            if (etat.ChargeurEnPlace && etat.Magasin > 0)
                Chambrer(ref etat);
            else
                etat.CulasseOuverte = etat.ChargeurEnPlace; // un chargeur vide retient la glissière en arrière
            return true;
        }

        static bool EjecterChargeur(ref EtatArme etat, DonneesArme arme)
        {
            if (arme.mecanisme != Mecanisme.ChargeurAmovible || !etat.ChargeurEnPlace)
                return false;

            Rendre(ref etat, etat.Magasin); // les cartouches restantes ne sont pas perdues
            etat.Magasin = 0;
            etat.ChargeurEnPlace = false;
            return true;
        }

        static bool InsererChargeur(ref EtatArme etat, DonneesArme arme)
        {
            if (arme.mecanisme != Mecanisme.ChargeurAmovible || etat.ChargeurEnPlace || etat.Reserve == 0)
                return false;

            etat.ChargeurEnPlace = true;
            Garnir(ref etat, arme.capacite);
            return true;
        }

        static bool OuvrirCulasse(ref EtatArme etat)
        {
            if (etat.CulasseOuverte)
                return false;

            if (etat.Chambre == Chambre.Cartouche)
                Rendre(ref etat, 1);
            etat.Chambre = Chambre.Vide;
            etat.CulasseOuverte = true;
            return true;
        }

        static bool FermerCulasse(ref EtatArme etat)
        {
            if (!etat.CulasseOuverte)
                return false;

            etat.CulasseOuverte = false;
            if (etat.ChargeurEnPlace && etat.Magasin > 0)
                Chambrer(ref etat);
            return true;
        }

        static bool GarnirMagasin(ref EtatArme etat, DonneesArme arme)
        {
            if (arme.mecanisme != Mecanisme.VerrouLameChargeur || !etat.CulasseOuverte
                || etat.Reserve == 0 || etat.Magasin >= arme.capacite)
                return false;

            Garnir(ref etat, Mathf.Min(arme.capacite - etat.Magasin, arme.cartouchesParLame));
            return true;
        }

        static void Garnir(ref EtatArme etat, int voulues)
        {
            var nombre = Mathf.Min(voulues, etat.Reserve);
            etat.Magasin += (byte)nombre;
            etat.Reserve -= (ushort)nombre;
        }

        static void Chambrer(ref EtatArme etat)
        {
            etat.Magasin--;
            etat.Chambre = Chambre.Cartouche;
        }

        static void Rendre(ref EtatArme etat, int nombre) =>
            etat.Reserve = (ushort)Mathf.Min(etat.Reserve + nombre, ushort.MaxValue);
    }
}
