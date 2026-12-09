using NUnit.Framework;

namespace PhysicsCharacterController.Tests
{
    public sealed class CharacterFlightTests
    {
        #region Public Methods

        [Test]
        public void DisabledFlight_PassesBothJumpPressesThrough()
        {
            var flight = new CharacterFlight();

            Assert.That(flight.TryConsumeJumpPress(0d), Is.False);
            Assert.That(flight.TryConsumeJumpPress(0.2d), Is.False);
            Assert.That(flight.IsRequested, Is.False);
        }

        [Test]
        public void EnabledFlight_DoubleTapStartsAndStopsFlight()
        {
            var flight = new CharacterFlight();
            flight.SetEnabled(true);

            Assert.That(flight.TryConsumeJumpPress(0d), Is.False);
            Assert.That(flight.TryConsumeJumpPress(0.3d), Is.True);
            Assert.That(flight.IsRequested, Is.True);
            flight.SetFlying(true);

            Assert.That(flight.TryConsumeJumpPress(1d), Is.True);
            Assert.That(flight.TryConsumeJumpPress(1.2d), Is.True);
            Assert.That(flight.IsRequested, Is.False);
        }

        [Test]
        public void SlowSecondPress_CanBeginANewDoubleTap()
        {
            var flight = new CharacterFlight();
            flight.SetEnabled(true);

            Assert.That(flight.TryConsumeJumpPress(0d), Is.False);
            Assert.That(flight.TryConsumeJumpPress(0.31d), Is.False);
            Assert.That(flight.IsRequested, Is.False);
            Assert.That(flight.TryConsumeJumpPress(0.5d), Is.True);
            Assert.That(flight.IsRequested, Is.True);
        }

        [Test]
        public void ResetJumpGesture_DiscardsPressBeforeMovementWasDisabled()
        {
            var flight = new CharacterFlight();
            flight.SetEnabled(true);
            flight.TryConsumeJumpPress(0d);

            flight.ResetJumpGesture();

            Assert.That(flight.TryConsumeJumpPress(0.2d), Is.False);
            Assert.That(flight.IsRequested, Is.False);
        }

        [Test]
        public void CancelRequest_DiscardsFirstExitTapOnLanding()
        {
            var flight = new CharacterFlight();
            flight.SetEnabled(true);
            flight.TryConsumeJumpPress(0d);
            flight.TryConsumeJumpPress(0.2d);
            flight.SetFlying(true);
            flight.TryConsumeJumpPress(1d);

            flight.CancelRequest();
            flight.SetFlying(false);

            Assert.That(flight.TryConsumeJumpPress(1.2d), Is.False);
            Assert.That(flight.IsRequested, Is.False);
        }

        #endregion
    }
}
