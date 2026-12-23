namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Queen Kayla bin-Kroog, held whole with what it means.</summary>
/// <exampledoc>Queen Kayla bin-Kroog</exampledoc>
[WholeLine]
public class QueenKaylaBinKroogLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}, {t}: discard all the cards in your hand, then draw that many cards. you may choose an artifact or creature card with mana value 1 you discarded this way, then do the same for artifact or creature cards with mana values 2 and 3. return those cards to the battlefield. activate only as a sorcery"];

    // Wheel the hand; a discarded 1-, 2- and 3-drop come back.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{4}"]), new Ir.TapSelf()],
                Steps(
                    new Ir.Discard(You, new Ir.Special("All")),
                    new Ir.NoteNumber(new Ir.Special("ThatMany")),
                    new Ir.ChooseEffect(
                        You,
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Artifact, CardType.Creature],
                                    [Ir.AffectedThisWay.DiscardedThisWay],
                                    With: [new Ir.CharacteristicBound(["ManaValue"], 1, Ir.Comparison.Equal)]),
                                1,
                                true,
                                Binding: "#chosen"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Artifact, CardType.Creature],
                                    [Ir.AffectedThisWay.DiscardedThisWay],
                                    With: [new Ir.CharacteristicBound(["ManaValue"], 2, Ir.Comparison.Equal)]),
                                1,
                                true),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Artifact, CardType.Creature],
                                    [Ir.AffectedThisWay.DiscardedThisWay],
                                    With: [new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.Equal)]),
                                1,
                                true)]),
                    new Ir.Draw(You, new Ir.Special("ChosenNumber")),
                    new Ir.ChangeZone(new Ir.Reference("#chosen", "those cards"), new("Battlefield")))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
