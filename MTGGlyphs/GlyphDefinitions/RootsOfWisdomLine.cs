namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Roots of Wisdom, held whole with what it means.</summary>
/// <exampledoc>Roots of Wisdom</exampledoc>
[WholeLine]
public class RootsOfWisdomLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["mill three cards, then return a land card or elf card from your graveyard to your hand. if you can't, draw a card. (to mill a card, put the top card of your library into your graveyard"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Mill(You, 3),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.QualifierChoice([CardType.Land, CreatureType.Elf])],
                        Zone: new("Graveyard", You)),
                    1),
                new("Hand", You)),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Cannot"), new Ir.Draw(You, 1))));
}
