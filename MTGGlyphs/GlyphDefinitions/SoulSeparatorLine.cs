namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Soul Separator, held whole with what it means.</summary>
/// <exampledoc>Soul Separator</exampledoc>
[WholeLine]
public class SoulSeparatorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{5}, {t}, sacrifice this artifact: exile target creature card from your graveyard. create a token that's a copy of that card, except it's 1/1, it's a spirit in addition to its other types, and it has flying. create a black zombie creature token with power equal to that card's power and toughness equal to that card's toughness"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{5}"]), new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                    Binding: "#1")),
            new Ir.CreateTokens(
                new Ir.TokenCopy(
                    new Ir.Reference("#1", "that card"),
                    Exceptions: [
                        new Ir.Animate(new Ir.Reference(null, "it"), Subtypes: ["Spirit"], BaseStats: new(1, 1), InAddition: true),
                        new Ir.Pump(new Ir.Reference(null, "it"), Keywords: [new("Flying")])]),
                1),
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Creature"],
                    ["Zombie"],
                    ["Black"],
                    new Ir.CharacteristicOf(new Ir.Reference("#1", "that card"), "Power"),
                    new Ir.CharacteristicOf(new Ir.Reference("#1", "that card"), "Toughness")),
                1)));
}
