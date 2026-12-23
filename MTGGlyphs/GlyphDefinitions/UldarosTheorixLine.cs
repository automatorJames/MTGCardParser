namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Uldaros Theorix, held whole with what it means.</summary>
/// <exampledoc>Uldaros Theorix</exampledoc>
[WholeLine]
public class UldarosTheorixLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " enters, if you cast him, exile up to one target nonland card of each card type from your graveyard. copy those cards. you may cast any number of spells with total mana value 6 or less from among the copies without paying their mana costs. (permanent spells cast this way become tokens"];

    // If cast: exile up to one card of each nonland type from your graveyard, copy them, cast copies totaling MV 6 or less free.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.Conditional(
            new Ir.WasCast(new Ir.Reference(null, "it"), You),
            Steps(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Artifact], Zone: new("Graveyard", You)),
                        1,
                        true,
                        Binding: "#1")),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Battle], Zone: new("Graveyard", You)),
                        1,
                        true,
                        Binding: "#2")),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                        1,
                        true,
                        Binding: "#3")),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Enchantment], Zone: new("Graveyard", You)),
                        1,
                        true,
                        Binding: "#4")),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Instant], Zone: new("Graveyard", You)),
                        1,
                        true,
                        Binding: "#5")),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [new("Kindred", Vocabulary: "CardType")], Zone: new("Graveyard", You)),
                        1,
                        true,
                        Binding: "#6")),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Planeswalker], Zone: new("Graveyard", You)),
                        1,
                        true,
                        Binding: "#7")),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Sorcery], Zone: new("Graveyard", You)),
                        1,
                        true,
                        Binding: "#8")),
                new Ir.CopySpell(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]))),
                new Ir.ChooseCards(
                    You,
                    new Ir.Special("AnyNumber"),
                    new(With: [new Ir.CharacteristicBound(["ManaValue"], 6, Ir.Comparison.LessOrEqual, true)]),
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])),
                    true),
                new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new()), Free: true))));
}
