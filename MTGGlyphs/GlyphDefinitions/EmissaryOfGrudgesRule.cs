namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Emissary of Grudges, held whole with what it means.</summary>
/// <exampledoc>Emissary of Grudges</exampledoc>
[Fallback]
public class EmissaryOfGrudgesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the player you chose: choose new targets for target spell or ability if it's controlled by the chosen player and if it targets you or a permanent you control"];

    // The player whose spell or ability it is must be the one chosen: whoever has the Emissary without having chosen has nobody to reveal.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [],
        new Ir.ChangeTargets(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [StackAbilityKind.SpellActivatedOrTriggeredAbility],
                    Controller: new(Player(Ir.PlayerKind.Chosen)),
                    With: [
                        new Ir.Targeting(
                            new Ir.Union(
                                [You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], Controller: YouControl))],
                                Ir.Connective.Or))]),
                Binding: "#1")));
}
