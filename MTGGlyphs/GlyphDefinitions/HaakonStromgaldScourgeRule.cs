namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Haakon, Stromgald Scourge, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Haakon, Stromgald Scourge</exampledoc>
[Fallback]
public class HaakonStromgaldScourgeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast this card from your graveyard, but not from anywhere else"];

    // "Not from anywhere else": it can't be cast while it's anywhere but in the graveyard, whatever would allow it.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(new Ir.MayPlayFrom(You, [new("Cast", ThisCard)], new("Graveyard", You))),
            new Ir.StaticAbility(
                new Ir.CantPlay(You, "Cast", ThisCard),
                new Ir.Not(new Ir.IsInZone(ThisCard, new("Graveyard"))))]);
}
