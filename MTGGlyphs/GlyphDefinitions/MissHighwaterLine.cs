namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Miss Highwater, held whole with what it means.</summary>
/// <exampledoc>Miss Highwater</exampledoc>
[WholeLine]
public class MissHighwaterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " deals combat damage to a player who doesn't have a contract counter, they may discard their hand. if they do, they draw seven cards and get a contract counter. for as long as they have a contract counter, when they lose the game, for each artifact and creature they controlled, create a token that's a copy of it"];

    // With two players the game is over once they have lost.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            Steps(),
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.ThatPlayer),
                Steps(
                    new Ir.Optional(new Ir.Discard(You, new Ir.Special("All")), You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "Did"),
                        Steps(new Ir.Draw(You, 7), new Ir.PutCounters(You, new("contract", 1))))))),
        new Ir.HasCountersCondition(Player(Ir.PlayerKind.ThatPlayer), new("contract", null), true));
}
