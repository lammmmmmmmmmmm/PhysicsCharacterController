namespace PhysicsCharacterController
{
    /// <summary>
    /// Caps how fast a character moves on foot, whatever its own walk and sprint speeds are.
    /// Use <see cref="IMovementModifier"/> for changes that scale with the character's speed.
    /// </summary>
    public interface IMovementSpeedLimit
    {
        /// <returns>The cap, or positive infinity when nothing limits the character.</returns>
        float GetMaximumSpeedMetersPerSecond(bool isSprinting);
    }
}
