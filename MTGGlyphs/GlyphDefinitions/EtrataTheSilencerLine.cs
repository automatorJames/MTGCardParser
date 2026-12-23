namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Etrata, the Silencer, held whole with what it means.</summary>
/// <exampledoc>Etrata, the Silencer</exampledoc>
[WholeLine]
public class EtrataTheSilencerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever etrata deals combat damage to a player, exile target creature that player controls and put a hit counter on that card. that player loses the game if they own three or more exiled cards with hit counters on them. etrata's owner shuffles etrata into their library"];

    // Exile and hit-counter a creature of the damaged player; they lose with three hit cards of theirs in exile; Etrata shuffles into its owner's library.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(new Ir.Reference(null, "that player"))),
                    Binding: "#2")),
            new Ir.PutCounters(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), new("hit", 1)),
            new Ir.Conditional(
                new Ir.CountCondition(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.WithCounters(new("hit", 1))],
                            Zone: new("Exile", new Ir.Reference(null, "that player")))),
                    Ir.Comparison.GreaterOrEqual,
                    3),
                new Ir.GameOutcome(new Ir.Reference(null, "that player"), "Lose")),
            new Ir.ShuffleInto(ThisCard, new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard)))));
}
