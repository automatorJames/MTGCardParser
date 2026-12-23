namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rosie Cotton of South Lane, held whole with what it means.</summary>
/// <exampledoc>Rosie Cotton of South Lane</exampledoc>
[Fallback]
public class RosieCottonOfSouthLaneRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you create a token, put a +1/+1 counter on target creature you control other than rosie cotton"];

    // "Rosie cotton" is the card's short name: other than this creature.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([TokenWord.Token], Controller: YouControl), Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.PutCounters(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], Controller: YouControl, With: [new Ir.Related(Ir.Relation.OtherThan, ThisCard)]),
                Binding: "#2"),
            new("+1/+1", 1)));
}
