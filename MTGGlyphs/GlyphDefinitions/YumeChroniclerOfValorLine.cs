namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Yume, Chronicler of Valor, held whole with what it means.</summary>
/// <exampledoc>Yume, Chronicler of Valor</exampledoc>
[WholeLine]
public class YumeChroniclerOfValorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the first spell you cast during each of your turns has assist. when you cast that spell, if another player spent mana to cast it, you and that player each draw a card. (as you cast a spell with assist, you may choose another player. they may pay some or all of the generic mana in the spell's cost"];

    // With two players the only other player is the opponent, who isn't asked to pay (as for every card with assist), so no one draws.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [SpellOrdinal.First, SpellCountPeriod.EachTurn],
                    With: [new Ir.CastBy(You, "Cast"), new Ir.CastDuring(new("Turn", Whose: You))])),
            Keywords: [new("Assist")]));
}
