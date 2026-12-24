namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Helm of Kaldra, held whole with what it means.</summary>
/// <exampledoc>Helm of Kaldra</exampledoc>
[WholeLine]
public class HelmOfKaldraLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}: if you control equipment named ", Nib.This, ", sword of kaldra, and shield of kaldra, create kaldra, a legendary 4/4 colorless avatar creature token. attach those equipment to it"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}"])],
        new Ir.Conditional(
            new Ir.And(
                [
                    new Ir.Controls(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CreatureType.Equipment], With: [new Ir.Named("Helm of Kaldra")]))),
                    new Ir.Controls(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CreatureType.Equipment], With: [new Ir.Named("Sword of Kaldra")]))),
                    new Ir.Controls(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CreatureType.Equipment], With: [new Ir.Named("Shield of Kaldra")])))]),
            Steps(
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Avatar"], ["Colorless"], 4, 4, "Kaldra", Legendary: true), 1),
                new Ir.Attach(
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([CreatureType.Equipment], Controller: YouControl, With: [new Ir.Named("Helm of Kaldra")])),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([CreatureType.Equipment], Controller: YouControl, With: [new Ir.Named("Sword of Kaldra")])),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([CreatureType.Equipment], Controller: YouControl, With: [new Ir.Named("Shield of Kaldra")]))]),
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token]))))));
}
