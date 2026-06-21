using Edgar.GraphBasedGenerator.Common.Layouts;

namespace Edgar.GraphBasedGenerator.Common.Constraints
{
    public interface IEnergyUpdater<TNode, TConfiguration, TEnergyData>
    {
        void UpdateEnergy(ILayout<TNode, TConfiguration> layout, TConfiguration configuration,
            ref TEnergyData energyData);
    }
}