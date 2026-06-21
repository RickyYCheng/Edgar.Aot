using Edgar.GraphBasedGenerator.Common.Layouts;

namespace Edgar.GraphBasedGenerator.Common.Constraints
{
    public delegate void EnergyUpdater<TNode, TConfiguration, TEnergyData>(
        ILayout<TNode, TConfiguration> layout, TConfiguration configuration, ref TEnergyData energyData);
}
