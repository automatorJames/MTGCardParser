namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Evil's Thrall, held whole with what it means.</summary>
/// <exampledoc>Evil's Thrall</exampledoc>
[WholeLine]
public class EvilsThrallLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of target creature until end of turn. if you control a villain with greater mana value than that creature, gain control of that creature until the end of your next turn instead. untap that creature. it gains haste until end of turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CreatureType.Villain],
                            With: [
                                new Ir.CharacteristicCompared(
                                    "ManaValue",
                                    Ir.Comparison.Greater,
                                    new Ir.Reference("#1", "that creature"),
                                    "ManaValue")]))),
                new Ir.GainControl(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                    new Ir.UntilPhase(new("Turn", "End", You, true))),
                new Ir.GainControl(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                    new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Untap(new Ir.Reference("#1", "that creature")),
            new Ir.Pump(new Ir.Reference("#1", "it"), Keywords: [new("Haste")], Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
