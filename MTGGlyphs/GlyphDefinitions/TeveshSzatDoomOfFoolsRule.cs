namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Tevesh Szat, Doom of Fools, held whole with what it means.</summary>
/// <exampledoc>Tevesh Szat, Doom of Fools</exampledoc>
[Fallback]
public class TeveshSzatDoomOfFoolsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you do, draw two cards, then draw another card if the sacrificed permanent was a commander"];

    // Without a commander: read as "[+1]: you may sacrifice another creature or planeswalker. if you do, draw two cards.".
    public Ir.IrNode Means => new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.Draw(You, 2));
}
