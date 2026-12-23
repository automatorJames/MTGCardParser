namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Captain America, First Avenger, held whole with what it means.</summary>
/// <exampledoc>Captain America, First Avenger</exampledoc>
[Fallback]
public class CaptainAmericaFirstAvengerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["throw ... — {3}, unattach an equipment from captain america: he deals damage equal to that equipment's mana value divided as you choose among one, two, or three targets"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Throw",
        new Ir.ActivatedAbility(
            [
                new Ir.PayMana(["{3}"]),
                new Ir.ActionCost(
                    new Ir.Attach(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CreatureType.Equipment], With: [new Ir.Related(Ir.Relation.AttachedTo, ThisCard)]),
                            Binding: "#1"),
                        null))],
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.CharacteristicOf(new Ir.Reference("#1", "that equipment"), "ManaValue"),
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), new Ir.Special("OneTwoOrThree")))],
                "AsYouChoose")));
}
