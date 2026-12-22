namespace Mutagen.Bethesda.Starfield;

partial class Relationship
{
    public enum RankType
    {
        Lover,
        Ally,
        Confidant,
        Friend,
        Acquaintance,
        Rival,
        Foe,
        Enemy,
        Archnemesis,
    }

    // Starfield has no association type class here, so AssociationType links any record
    [Flags]
    public enum Flag
    {
        Secret = 0x80
    }
}
