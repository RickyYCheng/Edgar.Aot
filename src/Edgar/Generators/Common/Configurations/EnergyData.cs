using Edgar.Generators.Common.Constraints.BasicConstraint;
using Edgar.Generators.Common.Constraints.CorridorConstraint;
using Edgar.Generators.Common.Constraints.MinimumDistanceConstraint;

using Edgar.Common.Interfaces;

namespace Edgar.Generators.Common.Configurations
{
    /// <inheritdoc cref="ICorridorsData" />
    /// <summary>
    /// Basic implementation of an IEnergyDataCorridors interface.
    /// </summary>
    public struct EnergyData : IEnergyData, ISmartCloneable<EnergyData>
    {
        /// <inheritdoc />
        public float Energy { get; set; }

        /// <inheritdoc />
        public bool IsValid { get; set; }

        public BasicConstraintData BasicConstraintData { get; set; }

        public CorridorConstraintData CorridorConstraintData { get; set; }

        public MinimumDistanceConstraintData MinimumDistanceConstraintData { get; set; }

        public EnergyData(float energy, bool isValid, BasicConstraintData basicConstraintData,
            CorridorConstraintData corridorConstraintData, MinimumDistanceConstraintData minimumDistanceConstraintData)
        {
            Energy = energy;
            IsValid = isValid;
            BasicConstraintData = basicConstraintData;
            CorridorConstraintData = corridorConstraintData;
            MinimumDistanceConstraintData = minimumDistanceConstraintData;
        }

        public EnergyData SmartClone()
        {
            return new EnergyData(
                Energy,
                IsValid,
                BasicConstraintData,
                CorridorConstraintData,
                MinimumDistanceConstraintData
            );
        }
    }
}