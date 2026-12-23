namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Solar Array, held whole with what it means.</summary>
/// <exampledoc>Solar Array</exampledoc>
[WholeLine]
public class SolarArrayLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: add one mana of any color. when you next cast an artifact spell this turn, that spell gains sunburst. (if it's a creature, it enters with a +1/+1 counter on it for each color of mana spent to cast it. otherwise, it enters with that many charge counters on it"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        Steps(
            new Ir.AddMana([new Ir.ManaChoice(1, "AnyColor")]),
            new Ir.Delayed(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CardType.Artifact])),
                    NextThisTurn: true),
                new Ir.Pump(new Ir.Reference(null, "it"), Keywords: [new("Sunburst")]))));
}
