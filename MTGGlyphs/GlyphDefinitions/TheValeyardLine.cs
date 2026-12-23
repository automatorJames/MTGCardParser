namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Valeyard, held whole with what it means.</summary>
/// <exampledoc>The Valeyard</exampledoc>
[WholeLine]
public class TheValeyardLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if an opponent would face a villainous choice, they face that choice an additional time. (they can make the same or different choices"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.FacesChoicesAgain(Player(Ir.PlayerKind.AnyOpponent)));
}
