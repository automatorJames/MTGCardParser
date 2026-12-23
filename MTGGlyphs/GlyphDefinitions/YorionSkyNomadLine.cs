namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Yorion, Sky Nomad, held whole with what it means.</summary>
/// <exampledoc>Yorion, Sky Nomad</exampledoc>
[WholeLine]
public class YorionSkyNomadLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when yorion enters, exile any number of other nonland permanents you own and control. return those cards to the battlefield at the beginning of the next end step"];

    // 'you own and control' as controlled.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([CardType.Permanent], [Not(CardType.Land)], YouControl),
                    new Ir.Special("AnyNumber"),
                    Other: true,
                    Binding: "#1")),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                new Ir.ChangeZone(new Ir.Reference("#1", "those cards", "permanent"), new("Battlefield")))));
}
