namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Curse of Fenric, held whole with what it means.</summary>
/// <exampledoc>The Curse of Fenric</exampledoc>
[Fallback]
public class TheCurseOfFenricRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["ii — target nontoken creature becomes a 6/6 legendary horror creature named fenric and loses all abilities"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [2],
        Steps(
            new Ir.BecomeCopy(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [Not(TokenWord.Token)]), Binding: "#1"),
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [Not(TokenWord.Token)]), Binding: "#1"),
                "Becomes",
                Exceptions: [new Ir.KeepsName("Fenric")]),
            new Ir.LoseAllAbilities(new Ir.Reference("#1", "it")),
            new Ir.Animate(new Ir.Reference("#1", "it"), 6, 6, Subtypes: ["Horror"], Types: ["Creature"]),
            new Ir.BecomesAspect(new Ir.Reference("#1", "it"), [Supertype.Legendary], true)));
}
