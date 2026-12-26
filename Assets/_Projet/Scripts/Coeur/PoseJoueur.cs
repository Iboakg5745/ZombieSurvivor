using System;
using UnityEngine;

namespace ZombieSurvivor.Coeur
{
    [Flags]
    public enum Posture : byte
    {
        Aucune = 0,
        EnVr = 1,
        Accroupi = 2,
        Course = 4,
        EnLAir = 8,
        Vise = 16,

        /// <summary>L'arme principale est dans la main gauche.</summary>
        Gaucher = 32,

        /// <summary>Lampe de poitrine allumée.</summary>
        Lampe = 64
    }

    /// <summary>
    /// Position complète d'un joueur, décidée par lui et montrée aux autres. La même pour la VR et l'écran plat :
    /// sur écran plat, les mains sont calculées d'après l'arme tenue.
    /// </summary>
    /// <remarks>
    /// Convention des mains, à gauche comme à droite : position au centre de la paume, +Z vers l'avant (direction
    /// du canon d'un pistolet tenu droit), +Y vers le haut. Tête : position entre les deux yeux, +Z vers l'avant.
    /// Toutes les rotations sont dans le repère du monde.
    /// </remarks>
    public struct PoseJoueur
    {
        /// <summary>Position des pieds dans le monde.</summary>
        public Vector3 Pieds;

        /// <summary>Direction du corps autour de la verticale, en degrés.</summary>
        public float Lacet;

        /// <summary>Écart entre les pieds et la tête, dans le monde.</summary>
        public Vector3 Tete;
        public Quaternion RotationTete;

        /// <summary>Écart entre les pieds et la main, dans le monde.</summary>
        public Vector3 MainGauche;
        public Quaternion RotationGauche;
        public Vector3 MainDroite;
        public Quaternion RotationDroite;

        /// <summary>
        /// Écart entre les pieds et l'origine de l'arme tenue, dans le monde. Envoyé à part des mains : pendant
        /// un rechargement, la main droite lâche la poignée et l'arme ne la suit plus. Sans arme en main, inutilisé.
        /// </summary>
        public Vector3 Arme;
        public Quaternion RotationArme;

        public Posture Posture;
        public ObjetTenu TenuGauche;
        public ObjetTenu TenuDroite;

        /// <summary>Doigts fermés, de 0 à 1 : index (gâchette), puis les autres (prise).</summary>
        public Vector2 DoigtsGauche;
        public Vector2 DoigtsDroite;

        public Vector3 Yeux => Pieds + Tete;

        public bool A(Posture posture) => (Posture & posture) != 0;

        public void Ecrire(TamponEcriture message)
        {
            message.Position(Pieds).Court((ushort)Mathf.RoundToInt(Mathf.Repeat(Lacet, 360f) / 360f * 65535f));
            message.Ecart(Tete).Rotation(RotationTete);
            message.Ecart(MainGauche).Rotation(RotationGauche);
            message.Ecart(MainDroite).Rotation(RotationDroite);
            message.Ecart(Arme).Rotation(RotationArme);
            message.Octet((byte)Posture).Octet((byte)TenuGauche).Octet((byte)TenuDroite);
            message.Octet(Doigts(DoigtsGauche)).Octet(Doigts(DoigtsDroite));
        }

        public static PoseJoueur Lire(TamponLecture message) => new()
        {
            Pieds = message.Position(),
            Lacet = message.Court() / 65535f * 360f,
            Tete = message.Ecart(),
            RotationTete = message.Rotation(),
            MainGauche = message.Ecart(),
            RotationGauche = message.Rotation(),
            MainDroite = message.Ecart(),
            RotationDroite = message.Rotation(),
            Arme = message.Ecart(),
            RotationArme = message.Rotation(),
            Posture = (Posture)message.Octet(),
            TenuGauche = (ObjetTenu)message.Octet(),
            TenuDroite = (ObjetTenu)message.Octet(),
            DoigtsGauche = Doigts(message.Octet()),
            DoigtsDroite = Doigts(message.Octet())
        };

        public static PoseJoueur Melanger(PoseJoueur a, PoseJoueur b, float part) => new()
        {
            Pieds = Vector3.Lerp(a.Pieds, b.Pieds, part),
            Lacet = Mathf.LerpAngle(a.Lacet, b.Lacet, part),
            Tete = Vector3.Lerp(a.Tete, b.Tete, part),
            RotationTete = Quaternion.Slerp(a.RotationTete, b.RotationTete, part),
            MainGauche = Vector3.Lerp(a.MainGauche, b.MainGauche, part),
            RotationGauche = Quaternion.Slerp(a.RotationGauche, b.RotationGauche, part),
            MainDroite = Vector3.Lerp(a.MainDroite, b.MainDroite, part),
            RotationDroite = Quaternion.Slerp(a.RotationDroite, b.RotationDroite, part),
            Arme = Vector3.Lerp(a.Arme, b.Arme, part),
            RotationArme = Quaternion.Slerp(a.RotationArme, b.RotationArme, part),
            Posture = part < 0.5f ? a.Posture : b.Posture,
            TenuGauche = part < 0.5f ? a.TenuGauche : b.TenuGauche,
            TenuDroite = part < 0.5f ? a.TenuDroite : b.TenuDroite,
            DoigtsGauche = Vector2.Lerp(a.DoigtsGauche, b.DoigtsGauche, part),
            DoigtsDroite = Vector2.Lerp(a.DoigtsDroite, b.DoigtsDroite, part)
        };

        static byte Doigts(Vector2 v) =>
            (byte)(Mathf.RoundToInt(Mathf.Clamp01(v.x) * 15f) << 4 | Mathf.RoundToInt(Mathf.Clamp01(v.y) * 15f));

        static Vector2 Doigts(byte v) => new((v >> 4) / 15f, (v & 15) / 15f);
    }
}
