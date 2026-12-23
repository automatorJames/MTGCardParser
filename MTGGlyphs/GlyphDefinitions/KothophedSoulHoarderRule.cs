namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Kothophed, Soul Hoarder, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Kothophed, Soul Hoarder</exampledoc>
[Fallback]
public class KothophedSoulHoarderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a permanent owned by another player is put into a graveyard from the battlefield, you draw a card and you lose 1 life"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Permanent], Controller: new(You, "Own", true))),
            ["IsPutIntoAGraveyardFromTheBattlefield"]),
        Steps(new Ir.Draw(You, 1), new Ir.LoseLife(You, 1)));
}
