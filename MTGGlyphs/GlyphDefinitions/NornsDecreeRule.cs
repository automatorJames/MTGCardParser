namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Norn's Decree, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Norn's Decree</exampledoc>
/// <examplecapture>whenever a player attacks, if one or more players being attacked are poisoned, the attacking player draws a card</examplecapture>
[Fallback]
public class NornsDecreeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player attacks, if one or more players being attacked are poisoned, the attacking player draws a card"];

    // One opponent in a two-player game; the player is attacked, not only a planeswalker of theirs.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.PlayerEvent(You, "AttacksOneOfYourOpponents"),
                new Ir.Draw(You, 1),
                new Ir.HasCountersCondition(
                    Player(Ir.PlayerKind.AnyOpponent),
                    new("poison", new Ir.Bound(1, Ir.Comparison.GreaterOrEqual)))),
            new Ir.TriggeredAbility(
                new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "AttacksYou"),
                new Ir.Draw(new Ir.Reference(null, "that player"), 1),
                new Ir.HasCountersCondition(You, new("poison", new Ir.Bound(1, Ir.Comparison.GreaterOrEqual))))]);
}
