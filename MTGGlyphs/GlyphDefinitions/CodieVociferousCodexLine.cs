namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Codie, Vociferous Codex, held whole with what it means.</summary>
/// <exampledoc>Codie, Vociferous Codex</exampledoc>
[WholeLine]
public class CodieVociferousCodexLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}, {t}: add {w}{u}{b}{r}{g}. when you next cast a spell this turn, exile cards from the top of your library until you exile an instant or sorcery card with lesser mana value. until end of turn, you may cast that card without paying its mana cost. put each other card exiled this way on the bottom of your library in a random order"];

    // The other cards exiled go to the bottom in a random order (as Treasure Keeper), the one found (those exiled matching what was sought, not every card exiled) staying castable.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{4}"]), new Ir.TapSelf()],
        Steps(
            new Ir.AddMana([new Ir.ManaAmount(["{w}", "{u}", "{b}", "{r}", "{g}"])]),
            new Ir.Delayed(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell])),
                    NextThisTurn: true),
                Steps(
                    new Ir.RevealUntil(
                        You,
                        "Exile",
                        new("Library", You),
                        new Ir.PlayerAction(
                            You,
                            "Exile",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [
                                        new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                                        new Ir.RelativeCharacteristic("ManaValue", Ir.Comparison.Less)])))),
                    new Ir.Lasting(
                        new Ir.Optional(
                            new Ir.PlayCard(
                                You,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [
                                            new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                                            new Ir.RelativeCharacteristic("ManaValue", Ir.Comparison.Less)])),
                                Free: true),
                            You),
                        new Ir.UntilPhase(new("EndOfTurn"))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay, Ir.Distinction.Other])),
                        new("Library", You, "Bottom", "RandomOrder"))))));
}
