using Edgar.Geometry;
using Edgar.Legacy.GeneralAlgorithms.DataStructures.Common;

namespace Edgar.GraphBasedGenerator.Common.Configurations
{
    /// <summary>
    /// Legacy 2-parameter configuration interface. Used by SimulatedAnnealingEvolver
    /// and other v1-typed plumbing that predates the v2 segmentation into
    /// IConfiguration<TRoomShape, TPosition, TRoom>. Will be folded into v2 types.
    /// </summary>
    public interface ILegacyConfiguration<out TShapeContainer, out TNode>
    {
        PolygonGrid2D Shape { get; }
        TShapeContainer ShapeContainer { get; }
        Vector2Int Position { get; }
        bool IsValid { get; }
    }
}
