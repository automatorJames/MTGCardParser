namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kindred Summons, held whole with what it means.</summary>
/// <exampledoc>Kindred Summons</exampledoc>
[WholeLine]
public class KindredSummonsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a creature type. reveal cards from the top of your library until you reveal x creature cards of the chosen type, where x is the number of creatures you control of that type. put those cards onto the battlefield, then shuffle the rest of the revealed cards into your library"];

    // As Mass Polymorph.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, ["CreatureType"]),
            new Ir.RevealUntil(
                You,
                "Reveal",
                new("Library", You),
                new Ir.PlayerAction(
                    You,
                    "Reveal",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [CardType.Creature], With: [new Ir.OfChosen("OfTheChosenType")])),
                    Count: new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Creature], Controller: YouControl, With: [new Ir.OfChosen("OfTheChosenType")]))))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature, Ir.AffectedThisWay.RevealedThisWay],
                        With: [new Ir.OfChosen("OfTheChosenType")])),
                new("Battlefield")),
            new Ir.ShuffleInto(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Library", You))));
}
