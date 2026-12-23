namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Darkblade Agent, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Darkblade Agent</exampledoc>
/// <examplecapture>as long as you've surveilled this turn, this creature has deathtouch and "whenever this creature deals combat damage to a player, you draw a card</examplecapture>
[Fallback]
public class DarkbladeAgentRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as you've surveilled this turn, this creature has deathtouch and \"whenever this creature deals combat damage to a player, you draw a card"];

    // Scrying this turn also switches the abilities on.
    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(ThisCard, Keywords: [new("Deathtouch")]),
            new Ir.GrantAbility(
                ThisCard,
                new Ir.TriggeredAbility(new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]), new Ir.Draw(You, 1)))),
        new Ir.Happened(new Ir.NamedEvent("YouScriedOrSurveilled"), "ThisTurn"));
}
