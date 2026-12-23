namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Synthesis Pod, held whole with what it means.</summary>
/// <exampledoc>Synthesis Pod</exampledoc>
[WholeLine]
public class SynthesisPodLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{u/p}, {t}, exile a spell you control: target opponent reveals cards from the top of their library until they reveal a card with mana value equal to 1 plus the exiled spell's mana value. exile that card, then that player shuffles. you may cast that exiled card without paying its mana cost"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.PayMana(["{1}", "{u/p}"]),
            new Ir.TapSelf(),
            new Ir.ActionCost(
                new Ir.Exile(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], Controller: YouControl), Binding: "#2")))],
        Steps(
            new Ir.RevealUntil(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                "Reveal",
                new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                new Ir.PlayerAction(
                    Player(Ir.PlayerKind.ThatPlayer),
                    "Reveal",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.CharacteristicBound(
                                    ["ManaValue"],
                                    new Ir.Adjusted(
                                        new Ir.CharacteristicOf(new Ir.Reference("#2", "its"), "ManaValue"),
                                        Adjustment: 1),
                                    Ir.Comparison.Equal)]),
                        Binding: "#3"))),
            new Ir.Exile(new Ir.Reference("#3", "that card")),
            new Ir.Shuffle(Player(Ir.PlayerKind.ThatPlayer)),
            new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#3", "it"), Free: true), You)));
}
