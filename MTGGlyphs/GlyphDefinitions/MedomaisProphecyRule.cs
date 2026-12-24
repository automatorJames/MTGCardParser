namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Medomai's Prophecy, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Medomai's Prophecy</exampledoc>
[Fallback]
public class MedomaisProphecyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — when you cast a spell with the chosen name for the first time this turn, draw two cards"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [3],
        // The first time this turn: not where one was cast before.
        new Ir.Conditional(
            new Ir.Not(new Ir.Happened(new Ir.PlayerAction(You, "Cast", new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], With: [new Ir.OfChosen("Name")]))), "ThisTurn")),
            new Ir.Delayed(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], With: [new Ir.OfChosen("Name")])),
                    NextThisTurn: true),
                new Ir.Draw(You, 2))));
}
