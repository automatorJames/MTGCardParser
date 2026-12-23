namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Riptide Shapeshifter, held whole with what it means.</summary>
/// <exampledoc>Riptide Shapeshifter</exampledoc>
[WholeLine]
public class RiptideShapeshifterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{u}{u}, sacrifice this creature: choose a creature type. reveal cards from the top of your library until you reveal a creature card of that type. put that card onto the battlefield and shuffle the rest into your library"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}", "{u}", "{u}"]), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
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
                        new([Ir.ObjectKind.Card], [CardType.Creature], With: [new Ir.OfChosen("OfTheChosenType")])))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Those,
                    new([Ir.ObjectKind.Card], [CardType.Creature], With: [new Ir.OfChosen("OfTheChosenType")])),
                new("Battlefield")),
            new Ir.ShuffleInto(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Library", You))));
}
