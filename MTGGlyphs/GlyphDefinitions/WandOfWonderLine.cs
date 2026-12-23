namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wand of Wonder, held whole with what it means.</summary>
/// <exampledoc>Wand of Wonder</exampledoc>
[WholeLine]
public class WandOfWonderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}, {t}: roll a d20. each opponent exiles cards from the top of their library until they exile an instant or sorcery card, then shuffles the rest into their library. you may cast up to x instant and/or sorcery spells from among cards exiled this way without paying their mana costs"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{4}"]), new Ir.TapSelf()],
        Steps(
            new Ir.RollDice(You, 1, 20),
            new Ir.RevealUntil(
                Player(Ir.PlayerKind.EachOpponent),
                "Exile",
                new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                new Ir.PlayerAction(
                    Player(Ir.PlayerKind.ThatPlayer),
                    "Exile",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]),
                        Binding: "#found"))),
            new Ir.ShuffleInto(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                new("Library", Player(Ir.PlayerKind.ThatPlayer))),
            new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#found", "it"), Free: true), You)));
}
