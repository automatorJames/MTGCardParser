namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Paying life or energy as a cost, with the verb: "pay 1 life", "pay {e}", "pay eight {e}", "pay {e}{e} (two energy counters)", "pay half your life, rounded up", or as a gerund after "by": "paying 3 life".</summary>
/// <exampledoc>Mana Confluence</exampledoc>
/// <examplecapture>pay 1 life</examplecapture>
[Dependent]
[YieldsTo(typeof(Cost))]
public class PayLifeOrEnergy : Glyph
{
    public override Nib[] Nibs => [Alt("pay", "paying"), Prop(Amount), Prop(Note), Prop(PerEach)];

    public OneOf<LifeQuantity, ManaCost, EnergyAmount, HalfLifeTotal> Amount { get; set; }
    [Optional]
    public EnergyNote Note { get; set; }

    /// <summary>"Pay {1} for each +1/+1 counter on this creature".</summary>
    [Optional]
    public ForEach PerEach { get; set; }
}
