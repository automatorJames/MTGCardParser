namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Savage Summoning, held whole with what it means.</summary>
/// <exampledoc>Savage Summoning</exampledoc>
[WholeLine]
public class SavageSummoningLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the next creature spell you cast this turn can be cast as though it had flash. that spell can't be countered. that creature enters with an additional +1/+1 counter on it"];

    // 'the next' written as one creature spell this turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CastAsThoughFlash(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Spell], [CardType.Creature], YouControl),
                    1,
                    Binding: "#1"),
                new Ir.ThisTurn()),
            new Ir.CantBeTargeted(new Ir.Reference("#1", "that spell"), ["Countered"]),
            new Ir.EntersBattlefield(
                new Ir.Reference("#1", "that creature"),
                With: [new Ir.PutCounters(null, new("+1/+1", 1, true))])));
}
