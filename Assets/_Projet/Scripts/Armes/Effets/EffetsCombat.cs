using UnityEngine;

namespace ZombieSurvivor.Armes
{
    /// <summary>Signatures en attendant les effets de l'agent « armes ». Ne jamais livrer ce fichier.</summary>
    public sealed class EffetsCombat : MonoBehaviour
    {
        public void Tir(DonneesArme arme, Vector3 bouche, Vector3 direction, float distance) { }
        public void ImpactDecor(Vector3 point, Vector3 normale) { }
        public void ImpactChair(Vector3 point, Vector3 direction, bool tete) { }
        public void Douille(ModeleArme arme, Vector3 vitesseDuTireur) { }
        public void Effacer() { }
    }
}
