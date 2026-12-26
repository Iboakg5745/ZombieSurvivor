using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Ennemis;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Zombie sans modèle : une capsule pour le torse et une pour la tête.</summary>
    public sealed class ZombieDeTest : CorpsEnnemi
    {
        bool m_Mort;

        public override bool Libre => m_Mort;

        public override void Preparer(byte variante)
        {
            m_Mort = false;
            m_Volumes = new[]
            {
                new VolumeTouche { os = transform, debut = Vector3.up * 0.3f, fin = Vector3.up * 1.3f, rayon = 0.22f, zone = ZoneCorps.Torse },
                new VolumeTouche { os = transform, debut = Vector3.up * 1.6f, fin = Vector3.up * 1.68f, rayon = 0.13f, zone = ZoneCorps.Tete }
            };
        }

        public override void Animer(AllureEnnemi allure, float tempsAllure, float vitesse, float distance, float dt) { }
        public override void Tressaillir(ZoneCorps zone, Vector3 direction) { }
        public override void Mourir(ZoneCorps zone, Vector3 direction) => m_Mort = true;
    }
}
