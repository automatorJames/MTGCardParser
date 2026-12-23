namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ichormoon Gauntlet, held whole with what it means.</summary>
/// <exampledoc>Ichormoon Gauntlet</exampledoc>
[WholeLine]
public class IchormoonGauntletLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a noncreature spell, choose a counter on target permanent. put an additional counter of that kind on that permanent"];

    // A counter of a kind chosen among those on the target, then another of that kind (ChooseEffect CounterKind).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [Not(CardType.Creature)]))),
        Steps(
            new Ir.ChooseEffect(
                You,
                ["CounterKind"],
                [new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Permanent]), Binding: "#1")]),
            new Ir.PutCounters(new Ir.Reference("#1", "that permanent"), new("OfTheChosenKind", 1))));
}
