namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Setting a player's life total to a value: "target player's life total becomes 10", "each player's life total becomes the number of creatures they control", "your life total becomes 15", "your life total becomes equal to your starting life total", "each player's life total becomes the lowest life total among all players", "your life total becomes that number".</summary>
/// <exampledoc>Magister Sphinx</exampledoc>
/// <examplecapture>target player's life total becomes 10</examplecapture>
public class LifeTotalBecomes : Glyph, IPredicate
{
    public override Nib[] Nibs => [Prop(Player), Alt("life total becomes", "life total become"), Prop(NewTotal)];

    public Owner Player { get; set; }
    public OneOf<Quantity?, EqualTo, Amount, LifeTotalValue?, ScaledAmount> NewTotal { get; set; }
}
