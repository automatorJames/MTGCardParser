namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Myriad Pools, held whole with what it means.</summary>
/// <exampledoc>The Myriad Pools</exampledoc>
[Fallback]
public class TheMyriadPoolsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a permanent spell using mana produced by ", Nib.This, ", up to one other target permanent you control becomes a copy of that spell until end of turn"];

    // Up to one other permanent you control becomes a copy of a permanent spell this land's mana paid for, until end of turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CardType.Permanent]))),
        new Ir.BecomeCopy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Permanent], Controller: YouControl),
                UpTo: true,
                Other: true,
                Binding: "#1"),
            new Ir.Reference(null, "that spell"),
            "Becomes",
            new Ir.UntilPhase(new("EndOfTurn"))),
        new Ir.CompareCount(
            new Ir.AmountOfManaSpent(new Ir.Reference(null, "that spell"), From: ThisCard),
            Ir.Comparison.GreaterOrEqual,
            1));
}
