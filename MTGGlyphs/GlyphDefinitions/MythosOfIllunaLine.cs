namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mythos of Illuna, held whole with what it means.</summary>
/// <exampledoc>Mythos of Illuna</exampledoc>
[WholeLine]
public class MythosOfIllunaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create a token that's a copy of target permanent. if {r}{g} was spent to cast this spell, instead create a token that's a copy of that permanent, except the token has \"when this token enters, if it's a creature, it fights up to one target creature you don't control"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.And([new Ir.ManaSpent(1, ThisCard, "Red"), new Ir.ManaSpent(1, ThisCard, "Green")]),
            new Ir.CreateTokens(
                new Ir.TokenCopy(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent]), Binding: "#1"),
                    Exceptions: [
                        new Ir.GrantAbility(
                            new Ir.Reference(null, "it"),
                            new Ir.TriggeredAbility(
                                new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
                                new Ir.Fight(
                                    ThisCard,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Target,
                                        new([CardType.Creature], Controller: new(You, Negated: true)),
                                        1,
                                        true,
                                        Binding: "#2"),
                                    true),
                                new Ir.IsKind(ThisCard, [CardType.Creature])))]),
                1),
            new Ir.CreateTokens(
                new Ir.TokenCopy(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent]), Binding: "#1")),
                1)));
}
