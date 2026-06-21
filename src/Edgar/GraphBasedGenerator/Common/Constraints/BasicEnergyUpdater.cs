using System;
using Edgar.GraphBasedGenerator.Common.Configurations;
using Edgar.GraphBasedGenerator.Common.Layouts;

namespace Edgar.GraphBasedGenerator.Common.Constraints
{
    public sealed class BasicEnergyUpdater<TNode, TConfiguration>
    {
        private readonly float energySigma;

        public BasicEnergyUpdater(float energySigma)
        {
            this.energySigma = energySigma;
        }

        public void Update(ILayout<TNode, TConfiguration> layout, TConfiguration configuration,
            ref EnergyData energyData)
        {
            energyData.Energy = 0;
            energyData.Energy += ComputeEnergy(energyData.BasicConstraintData.Overlap,
                energyData.BasicConstraintData.MoveDistance);
            energyData.Energy += ComputeEnergy(0, energyData.CorridorConstraintData.CorridorDistance);
            energyData.Energy += energyData.MinimumDistanceConstraintData.WrongDistanceCount;
        }

        public EnergyUpdater<TNode, TConfiguration, EnergyData> AsDelegate() => Update;

        private float ComputeEnergy(int overlap, int distance)
        {
            return (float) (Math.Pow(Math.E, overlap / (energySigma * 625f)) *
                Math.Pow(Math.E, distance / (energySigma * 50f)) - 1);
        }
    }
}
