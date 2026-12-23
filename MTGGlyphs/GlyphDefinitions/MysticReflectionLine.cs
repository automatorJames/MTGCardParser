namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mystic Reflection, held whole with what it means.</summary>
/// <exampledoc>Mystic Reflection</exampledoc>
[WholeLine]
public class MysticReflectionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target nonlegendary creature. the next time one or more creatures or planeswalkers enter this turn, they enter as copies of the chosen creature"];

    // The next creatures or planeswalkers to enter this turn enter as copies of the chosen creature.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [Not(Supertype.Legendary)]), Binding: "#1")]),
            new Ir.EntersBattlefield(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature, CardType.Planeswalker])),
                With: [new Ir.BecomeCopy(ThisCard, new Ir.Reference("#1", "the chosen creature"), "EntersAs")],
                Duration: new Ir.ThisTurn(),
                NextTime: true)));
}
