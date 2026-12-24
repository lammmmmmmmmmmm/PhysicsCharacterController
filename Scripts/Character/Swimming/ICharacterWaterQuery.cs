using UnityEngine;

namespace PhysicsCharacterController
{
    public interface ICharacterWaterMotion
    {
        /// <summary>Fluid no deeper than this slows walking but leaves jumping and falling alone.</summary>
        float ShallowDepthMeters { get; }

        Vector3 GetWadingDriftMetersPerSecond(Bounds boundsMeters);

        /// <summary>The fastest a character can walk while any part of it is in the fluid.</summary>
        float GetMaximumWadingSpeedMetersPerSecond(bool isSprinting);

        /// <summary>Slows rising and falling while a character stands or jumps in fluid too low to swim in.</summary>
        float DampWadingVerticalSpeed(float verticalSpeedMetersPerSecond, float deltaSeconds);

        Vector3 CalculateVelocity(Bounds boundsMeters, Vector3 velocityMetersPerSecond, Vector3 input01,
            float verticalTargetMetersPerSecond, bool isSprinting, float deltaSeconds);
    }

    public interface ICharacterWaterQuery
    {
        bool TryGetSurfaceHeight(Bounds characterBoundsMeters, out float surfaceHeightMeters);
    }
}
