namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Puresteel Angel, held whole with what it means.</summary>
/// <exampledoc>Puresteel Angel</exampledoc>
[Fallback]
public class PuresteelAngelSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " deals combat damage to a player, you get an emblem with \"if you would lose the game, instead your life total becomes 20, shuffle your graveyard into your library, you lose all poison counters, and you lose this emblem"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        new Ir.CreateEmblem(
            You,
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.WouldHappen(You, new Ir.GameOutcome(You, "Lose")),
                    new Ir.Instead(
                        Steps(
                            new Ir.SetLifeTotal(You, 20),
                            new Ir.ShuffleInto(
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You))),
                                new("Library")),
                            new Ir.RemoveCounters(You, new("poison", new Ir.Special("All"))),
                            new Ir.Exile(ThisCard)))))));
}
