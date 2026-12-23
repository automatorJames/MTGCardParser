namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Maralen, Fae Ascendant, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Maralen, Fae Ascendant</exampledoc>
/// <examplecapture>once each turn, you may cast a spell with mana value less than or equal to the number of elves and faeries you control from among cards exiled with maralen this turn without paying its mana cost</examplecapture>
[Fallback]
public class MaralenFaeAscendantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["once each turn, you may cast a spell with mana value less than or equal to the number of elves and faeries you control from among cards exiled with maralen this turn without paying its mana cost"];

    // Once each turn, cast a spell exiled with it this turn free, mana value up to your elves and faeries.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [
                        new(
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    With: [
                                        new Ir.CharacteristicBound(
                                            ["ManaValue"],
                                            new Ir.CountOf(
                                                new Ir.ObjectSelector(
                                                    Ir.Quantifier.All,
                                                    new([CreatureType.Elf, CreatureType.Faerie], Controller: YouControl))),
                                            Ir.Comparison.LessOrEqual)])))],
                    null,
                    true,
                    Among: new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            [new("ExiledThisTurn", Vocabulary: "History")],
                            With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true)]);
}
