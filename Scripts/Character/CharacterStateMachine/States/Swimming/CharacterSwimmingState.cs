using System;
using HSM;
using UnityEngine;

namespace PhysicsCharacterController.CharacterStateMachine.States
{
    public sealed class CharacterSwimmingState : State
    {
        private const float BLOCKED_EXIT_WARNING_INTERVAL_SECONDS = 2f;

        public readonly CharacterSurfaceSwimmingState Surface;
        public readonly CharacterUnderwaterSwimmingState Underwater;

        public event Action<bool> OnSwimmingStateChanged;

        private readonly CharacterStateContext _context;
        private float _nextBlockedExitWarningTimeSeconds;
        private bool _isShallowWaterExitRecoveryActive;

        public CharacterSwimmingState(StateMachine machine, State parent, CharacterStateContext context)
            : base(machine, parent)
        {
            _context = context;
            Surface = new CharacterSurfaceSwimmingState(machine, this, context);
            Underwater = new CharacterUnderwaterSwimmingState(machine, this, context);
        }

        protected override State GetInitialState()
        {
            bool shouldBeginUnderwater = _context.Input.SupportsDiving && !_context.SwimmingMovement.ShouldReturnToSurface();
            if (shouldBeginUnderwater && _context.SwimmingMovement.TryEnterUnderwater())
            {
                return Underwater;
            }

            return Surface;
        }

        protected override State GetTransition()
        {
            var root = (CharacterRootState)Parent;
            if (_context.Input.Flight.IsRequested)
            {
                if (_context.SwimmingMovement.TryExitUnderwater())
                {
                    return root.Flying;
                }

                _context.Input.Flight.CancelRequest();
            }

            bool isGroundedInShallowWater = _context.IsGroundedInShallowWater;
            bool shouldContinueShallowWaterRecovery = _isShallowWaterExitRecoveryActive && _context.SwimmingMovement.IsTerrestrialExitRecoveryActive;
            bool shouldExitSwimming = !_context.WaterSensor.IsSufficientlyImmersed
                || isGroundedInShallowWater
                || shouldContinueShallowWaterRecovery;
            if (!shouldExitSwimming)
            {
                _isShallowWaterExitRecoveryActive = false;
                _context.SwimmingMovement.CancelTerrestrialExitRecovery();
                return null;
            }

            if (!TryPrepareTerrestrialExit())
            {
                _isShallowWaterExitRecoveryActive = (isGroundedInShallowWater || _isShallowWaterExitRecoveryActive)
                    && _context.SwimmingMovement.IsTerrestrialExitRecoveryActive;
                return null;
            }

            return root.Terrestrial;
        }

        protected override void OnEnter()
        {
            _isShallowWaterExitRecoveryActive = false;
            _context.SwimmingMovement.BeginSwimmingEntryVelocityDamping();
            _context.Input.SetTerrestrialActionsEnabled(false);
            _context.Input.SetDiveActionEnabled(_context.Input.SupportsDiving && _context.SwimmingMovement.UsesDiveButtonControl);
            _context.CharacterCrouch.ApplyStandState();
            OnSwimmingStateChanged?.Invoke(true);
        }

        protected override void OnExit()
        {
            _isShallowWaterExitRecoveryActive = false;
            _context.Input.SetWaterSurfaceJumpsEnabled(false);
            _context.Input.SetDiveActionEnabled(false);
            _context.Input.SetTerrestrialActionsEnabled(true);
            _context.CharacterRotationPolicy.SetAutomaticRotationEnabled(true);
            _context.SwimmingMovement.ResetMovement();
            OnSwimmingStateChanged?.Invoke(false);
        }

        private bool TryPrepareTerrestrialExit()
        {
            if (_context.SwimmingMovement.TryExitUnderwater())
            {
                return true;
            }

            if (_context.SwimmingMovement.IsTerrestrialExitRecoveryActive
                || _context.SwimmingMovement.TryBeginTerrestrialExitRecovery())
            {
                return false;
            }

            if (Time.time >= _nextBlockedExitWarningTimeSeconds)
            {
                Debug.LogWarning(
                    "Swimming exit recovery could not find a nearby collision-free upright pose. " +
                    "Swimming remains active until space becomes available.");
                _nextBlockedExitWarningTimeSeconds = Time.time + BLOCKED_EXIT_WARNING_INTERVAL_SECONDS;
            }

            return false;
        }
    }
}
