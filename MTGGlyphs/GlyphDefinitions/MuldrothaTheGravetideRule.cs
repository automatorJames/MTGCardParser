namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Muldrotha, the Gravetide, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Muldrotha, the Gravetide</exampledoc>
[Fallback]
public class MuldrothaTheGravetideRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during each of your turns, you may play a land and cast a permanent spell of each permanent type from your graveyard"];

    // The one-per-permanent-type limit is not enforced.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [new("Play", new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land])))],
                    new("Graveyard", You),
                    Duration: new Ir.DuringPhase(new("Turn", Whose: You)))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true),
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CardType.Permanent])))],
                    new("Graveyard", You),
                    Duration: new Ir.DuringPhase(new("Turn", Whose: You)),
                    OnePerPermanentType: true))]);
}
