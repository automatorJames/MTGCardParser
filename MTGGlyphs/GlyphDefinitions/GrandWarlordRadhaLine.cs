namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grand Warlord Radha, held whole with what it means.</summary>
/// <exampledoc>Grand Warlord Radha</exampledoc>
[WholeLine]
public class GrandWarlordRadhaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures you control attack, add that much mana in any combination of {r} and/or {g}. until end of turn, you don't lose this mana as steps and phases end"];

    // The mana may be any combination of colors, not only red and green.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([CardType.Creature], Controller: YouControl),
                new Ir.Special("OneOrMore")),
            ["Attacks"]),
        Steps(
            new Ir.AddMana([new Ir.ManaChoice(new Ir.Special("ThatMuch"), "AnyCombination")]),
            new Ir.ManaDoesntEmpty(new Ir.UntilPhase(new("EndOfTurn")))));
}
