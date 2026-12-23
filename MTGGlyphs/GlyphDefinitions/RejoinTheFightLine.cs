namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rejoin the Fight, held whole with what it means.</summary>
/// <exampledoc>Rejoin the Fight</exampledoc>
[WholeLine]
public class RejoinTheFightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["mill three cards. then starting with the next opponent in turn order, each opponent chooses a creature card in your graveyard that hasn't been chosen. return each card chosen this way to the battlefield under your control"];

    // One opponent, one card.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Mill(You, 3),
            new Ir.ChooseCards(
                Player(Ir.PlayerKind.EachOpponent),
                1,
                new([Ir.ObjectKind.Card], [CardType.Creature]),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                new("Battlefield"),
                UnderControlOf: You)));
}
