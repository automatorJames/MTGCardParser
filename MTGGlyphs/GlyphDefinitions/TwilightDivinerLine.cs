namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Twilight Diviner, held whole with what it means.</summary>
/// <exampledoc>Twilight Diviner</exampledoc>
[WholeLine]
public class TwilightDivinerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more other creatures you control enter, if they entered or were cast from a graveyard, create a token that's a copy of one of them. this ability triggers only once each turn"];

    // Entering from a graveyard, or having been cast from one: a token copy of that creature, once each turn.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.EitherEvent(
                    [
                        new Ir.ObjectEvent(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([CardType.Creature], Controller: YouControl),
                                Other: true,
                                Binding: "#1"),
                            ["EntersFromAGraveyard"]),
                        new Ir.ObjectEvent(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([CardType.Creature], [CastFrom.Graveyard], YouControl),
                                Other: true,
                                Binding: "#1"),
                            ["EntersTheBattlefield"])]),
                new Ir.CreateTokens(new Ir.TokenCopy(new Ir.Reference("#1", "one of them", "creature")))),
            new Ir.ActivationLimits([new("OnceEachTurn")])]);
}
