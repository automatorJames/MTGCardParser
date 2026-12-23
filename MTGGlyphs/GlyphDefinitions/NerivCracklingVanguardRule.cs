namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Neriv, Crackling Vanguard, held whole with what it means.</summary>
/// <exampledoc>Neriv, Crackling Vanguard</exampledoc>
[Fallback]
public class NerivCracklingVanguardRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during any turn you attacked with a commander, you may play those cards"];

    // Without a commander: read as "whenever neriv attacks, exile a number of cards from the top of your library equal to the number of differently named tokens you control.".
    public Ir.IrNode Means => Nothing;
}
