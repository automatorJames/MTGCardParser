namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bigger on the Inside, held whole with what it means.</summary>
/// <exampledoc>Bigger on the Inside</exampledoc>
[WholeLine]
public class BiggerOnTheInsideLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted permanent has \"{t}: target player adds two mana of any one color. the next spell they cast this turn has cascade.\" (when they cast their next spell, they exile cards from the top of their library until they exile a nonland card that costs less. they may cast it without paying its mana cost. they put the exiled cards on the bottom in a random order"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Permanent], [AttachedBy.Enchanted]), Binding: "#1"),
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.PlayerDoes(
                        new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                        new Ir.AddMana([new Ir.ManaChoice(2, "AnyOneColor")])),
                    new Ir.Pump(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [Ir.ObjectKind.Spell],
                                [SpellOrdinal.Next, SpellTurnScope.ThisTurn],
                                With: [
                                    new Ir.CastBy(
                                        new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                                        "Cast",
                                        ThisTurn: true)])),
                        Keywords: [new("Cascade")])))));
}
