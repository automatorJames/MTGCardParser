namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Anafenza, the Foremost, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Anafenza, the Foremost</exampledoc>
/// <examplecapture>if a nontoken creature an opponent owns would die or a creature card not on the battlefield would be put into an opponent's graveyard, exile that card instead</examplecapture>
[Fallback]
public class AnafenzaTheForemostRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a nontoken creature an opponent owns would die or a creature card not on the battlefield would be put into an opponent's graveyard, exile that card instead"];

    // Two replacements: an opponent's nontoken creature that would die, and a creature card going to an opponent's graveyard from elsewhere.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Creature], [Not(TokenWord.Token)], new(Player(Ir.PlayerKind.AnyOpponent), "Own")),
                            Binding: "#1"),
                        ["Dies"]),
                    new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new())))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Creature], [Ir.Distinction.NotOnTheBattlefield]),
                            Binding: "#2"),
                        ["IsPutIntoAGraveyard"],
                        ZoneOwner: Player(Ir.PlayerKind.AnyOpponent)),
                    new Ir.Exile(new Ir.Reference(null, "it"))))]);
}
