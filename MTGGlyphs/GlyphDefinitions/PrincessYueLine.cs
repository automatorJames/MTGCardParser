namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Princess Yue, held whole with what it means.</summary>
/// <exampledoc>Princess Yue</exampledoc>
[WholeLine]
public class PrincessYueLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " dies, if she was a nonland creature, return this card to the battlefield tapped under your control. she's a land named moon. she gains \"{t}: add {c}.\" (she's still legendary"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        Steps(
            new Ir.ChangeZone(ThisCard, new("Battlefield"), true, You),
            new Ir.BecomeCopy(ThisCard, ThisCard, "Becomes", Exceptions: [new Ir.KeepsName("Moon")]),
            new Ir.Animate(ThisCard, Types: ["Land"]),
            new Ir.GrantAbility(
                ThisCard,
                new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaAmount(["{c}"])])))),
        new Ir.ObjectIs(ThisCard, [CardType.Land], true, "Was"));
}
