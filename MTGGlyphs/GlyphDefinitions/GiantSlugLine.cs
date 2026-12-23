namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Giant Slug, held whole with what it means.</summary>
/// <exampledoc>Giant Slug</exampledoc>
[WholeLine]
public class GiantSlugLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{5}: at the beginning of your next upkeep, choose a basic land type. this creature gains landwalk of the chosen type until the end of that turn. (it can't be blocked as long as defending player controls a land of that type"];

    // The delayed upkeep trigger chooses a basic land type, then grants landwalk of the chosen type until end of turn.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{5}"])],
        new Ir.Delayed(
            new Ir.PhaseEvent(new("Upkeep", "Beginning", You, true)),
            Steps(
                new Ir.ChooseEffect(You, ["BasicLandType"]),
                new Ir.Pump(
                    ThisCard,
                    Keywords: [new("Landwalk", Parameter: "chosen type")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn"))))));
}
