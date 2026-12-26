namespace ZombieSurvivor.Maps
{
    /// <summary>Une map lue sur le disque, voir <see cref="BibliothequeMaps"/>.</summary>
    public sealed class FichierMap
    {
        public MapDefinition Definition { get; }

        /// <summary>SHA-256 du contenu : deux joueurs avec la même empreinte ont exactement la même map.</summary>
        public string Empreinte { get; }

        public string Chemin { get; }

        public FichierMap(MapDefinition definition, string empreinte, string chemin)
        {
            Definition = definition;
            Empreinte = empreinte;
            Chemin = chemin;
        }
    }
}
