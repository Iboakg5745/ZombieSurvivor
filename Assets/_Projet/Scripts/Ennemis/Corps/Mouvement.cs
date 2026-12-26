namespace ZombieSurvivor.Ennemis
{
    /// <summary>Animations cuites dans <see cref="BanqueAnimations"/>. L'ordre est celui du tableau : ajouter à la fin.</summary>
    public enum Mouvement
    {
        Attente,
        Marche, MarcheArriere, PasGauche, PasDroite,
        Course, CourseArriere, CourseGauche, CourseDroite,
        AccroupiAvant, AccroupiArriere, AccroupiGauche, AccroupiDroite,
        MarcheLourde, MarchePressee,
        Saut, AssisAuSol,
        MortArriere, MortAvant
    }
}
