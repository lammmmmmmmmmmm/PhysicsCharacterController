using UnityEngine;

namespace PhysicsCharacterController
{
    public interface ICharacterWaterMotion
    {
        Vector3 GetWadingDriftMetersPerSecond(Bounds boundsMeters);
        Vector3 CalculateVelocity(Bounds boundsMeters, Vector3 velocityMetersPerSecond, Vector3 input01,
            float verticalTargetMetersPerSecond, bool isSprinting, float deltaSeconds);
    }

    public interface ICharacterWaterQuery
    {
        bool TryGetSurfaceHeight(Bounds characterBoundsMeters, out float surfaceHeightMeters);
    }
}
