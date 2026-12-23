namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Power Sink, held whole with what it means.</summary>
/// <exampledoc>Power Sink</exampledoc>
[WholeLine]
public class PowerSinkLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target spell unless its controller pays {x}. if that player doesn't, they tap all lands with mana abilities they control and lose all unspent mana"];

    // 'with mana abilities' and the loss of unspent mana are not represented.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.UnlessPaid(
                new Ir.CounterSpell(new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1")),
                new(new Ir.PayMana(["{x}"]), new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")),
                    "DidNot"),
                Steps(
                    new Ir.Tap(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Land],
                                [new("ManaAbility", Vocabulary: "AbilityPresence")],
                                new(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")))))),
                    new Ir.LoseUnspentMana(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")))))));
}
