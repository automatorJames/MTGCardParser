namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Killian, Decisive Mentor, held whole with what it means.</summary>
/// <exampledoc>Killian, Decisive Mentor</exampledoc>
[Fallback]
public class KillianDecisiveMentorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures that are enchanted by an aura you control attack, draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.Related(
                            Ir.Relation.HostOf,
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Aura], Controller: YouControl)))]),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["Attacks"]),
        new Ir.Draw(You, 1));
}
