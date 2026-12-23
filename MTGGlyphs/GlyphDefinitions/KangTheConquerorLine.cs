namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kang the Conqueror, held whole with what it means.</summary>
/// <exampledoc>Kang the Conqueror</exampledoc>
[WholeLine]
public class KangTheConquerorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["power-up — {5}{u}{u}{u}: put a +1/+1 counter on kang. take an extra turn after this one. during that turn, power-up abilities can't be activated. (activate each power-up ability only once. reduce the cost by his mana cost if he entered this turn"];

    // An extra turn in which power-up abilities can't be activated.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "PowerUp",
        new Ir.ActivatedAbility(
            [new Ir.PayMana(["{5}", "{u}", "{u}", "{u}"])],
            Steps(
                new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
                new Ir.ExtraTurn(You, true),
                new Ir.Delayed(
                    new Ir.PhaseEvent(new("Upkeep", "Beginning", You, true)),
                    new Ir.PlayerCant(Player(Ir.PlayerKind.EachPlayer), "ActivatePowerUpAbilities", new Ir.ThisTurn())))));
}
