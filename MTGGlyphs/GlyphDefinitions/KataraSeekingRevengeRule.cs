namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Katara, Seeking Revenge, held whole with what it means.</summary>
/// <exampledoc>Katara, Seeking Revenge</exampledoc>
[Fallback]
public class KataraSeekingRevengeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when katara enters, draw a card, then discard a card unless her additional cost was paid"];

    // The discard only if the optional waterbend wasn't paid as she was cast.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Draw(You, 1),
            new Ir.Conditional(new Ir.WasCastWith(ThisCard, "AdditionalCost", true), new Ir.Discard(You, 1))));
}
