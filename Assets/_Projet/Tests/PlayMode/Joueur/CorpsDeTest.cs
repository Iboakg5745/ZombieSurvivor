using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;

namespace ZombieSurvivor.Tests.PlayMode
{
    /// <summary>Corps de joueur sans modèle : garde la dernière pose reçue.</summary>
    public sealed class CorpsDeTest : CorpsJoueur
    {
        public PoseJoueur Pose;

        public override Transform Sommet => transform;
        public override Transform Paume(bool gauche) => transform;
        public override void Preparer(bool soi, int apparence) { }
        public override void Appliquer(in PoseJoueur pose, bool aTerre, float dt) => Pose = pose;
    }
}
