using System;

namespace PhysicsCharacterController
{
    public sealed class CharacterFlight
    {
        private const double DOUBLE_TAP_WINDOW_SECONDS = 0.3d;

        private double? _lastJumpPressTimeSeconds;

        public bool IsEnabled { get; private set; }
        public bool IsRequested { get; private set; }
        public bool IsFlying { get; private set; }
        public event Action<bool> OnFlightChanged;

        #region Public Methods

        public void SetEnabled(bool isEnabled)
        {
            IsEnabled = isEnabled;
            if (!isEnabled)
            {
                CancelRequest();
            }
        }

        public bool TryConsumeJumpPress(double pressTimeSeconds)
        {
            if (!IsEnabled)
            {
                return false;
            }

            if (_lastJumpPressTimeSeconds is double lastPressTimeSeconds &&
                pressTimeSeconds - lastPressTimeSeconds <= DOUBLE_TAP_WINDOW_SECONDS)
            {
                IsRequested = !IsRequested;
                ResetJumpGesture();
                return true;
            }

            _lastJumpPressTimeSeconds = pressTimeSeconds;
            return IsRequested || IsFlying;
        }

        public void ResetJumpGesture() => _lastJumpPressTimeSeconds = null;

        public void CancelRequest()
        {
            IsRequested = false;
            ResetJumpGesture();
        }

        public void SetFlying(bool isFlying)
        {
            if (IsFlying == isFlying)
            {
                return;
            }

            IsFlying = isFlying;
            OnFlightChanged?.Invoke(isFlying);
        }

        #endregion
    }
}
