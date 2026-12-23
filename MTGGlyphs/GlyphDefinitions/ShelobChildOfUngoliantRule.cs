namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Shelob, Child of Ungoliant, held whole with what it means.</summary>
/// <exampledoc>Shelob, Child of Ungoliant</exampledoc>
[Fallback]
public class ShelobChildOfUngoliantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another creature dealt damage this turn by a spider you controlled dies, create a token that's a copy of that creature, except it's a food artifact with \"{2}, {t}, sacrifice this token: you gain 3 life,\" and it loses all other card types"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.ActedOn(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [CreatureType.Spider], YouControl)),
                            "DealtDamageBy")]),
                Other: true,
                Binding: "#1"),
            ["Dies"]),
        new Ir.CreateTokens(
            new Ir.TokenCopy(
                new Ir.Reference("#1", "it"),
                Exceptions: [
                    new Ir.Animate(new Ir.Reference(null, "it"), Subtypes: ["Food"], Types: ["Artifact"]),
                    new Ir.GrantAbility(
                        new Ir.Reference(null, "it"),
                        new Ir.ActivatedAbility(
                            [new Ir.PayMana(["{2}"]), new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
                            new Ir.GainLife(You, 3)))]),
            1));
}
