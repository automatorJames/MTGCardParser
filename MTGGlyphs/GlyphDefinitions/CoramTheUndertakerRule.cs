namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Coram, the Undertaker, held whole with what it means.</summary>
/// <exampledoc>Coram, the Undertaker</exampledoc>
[Fallback]
public class CoramTheUndertakerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during each of your turns, you may play a land and cast a spell from among cards in graveyards that were put there from libraries this turn"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [
                        new(
                            "Play",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [CardType.Land],
                                    With: [
                                        new Ir.Satisfying(
                                            new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheLibrary"]), "ThisTurn"))])))],
                    new("Graveyard", Player(Ir.PlayerKind.EachPlayer)),
                    Duration: new Ir.DuringPhase(new("Turn", Whose: You)))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true),
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [
                        new(
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    With: [
                                        new Ir.Satisfying(
                                            new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheLibrary"]), "ThisTurn"))])))],
                    new("Graveyard", Player(Ir.PlayerKind.EachPlayer)),
                    Duration: new Ir.DuringPhase(new("Turn", Whose: You)))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true)]);
}
