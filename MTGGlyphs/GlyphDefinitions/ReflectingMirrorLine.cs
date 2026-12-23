namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Reflecting Mirror, held whole with what it means.</summary>
/// <exampledoc>Reflecting Mirror</exampledoc>
[WholeLine]
public class ReflectingMirrorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}, {t}: change the target of target spell with a single target if that target is you. the new target must be a player. x is twice the mana value of that spell"];

    // Redirect a spell targeting only you to a player; X twice its mana value.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{x}"]), new Ir.TapSelf()],
        new Ir.LetVariable(
            new Ir.ChangeTargets(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Spell], With: [new Ir.Targeting(You, "OnlyASingle")]),
                    Binding: "#1"),
                Player(Ir.PlayerKind.EachPlayer)),
            "X",
            new Ir.Scaled(new Ir.CharacteristicOf(new Ir.Reference(null, "ThatSpell"), "ManaValue"), "Twice")));
}
