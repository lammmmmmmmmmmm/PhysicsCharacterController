using HSM;

namespace PhysicsCharacterController.CharacterStateMachine.States
{
    public sealed class CharacterFlyingState : State
    {
        private const float VERTICAL_SPEED_METERS_PER_SECOND = 7f;

        private readonly CharacterStateContext _context;
        private bool _wasDescending;

        public CharacterFlyingState(StateMachine machine, CharacterRootState parent, CharacterStateContext context)
            : base(machine, parent)
        {
            _context = context;
        }

        protected override void OnEnter()
        {
            _wasDescending = false;
            _context.Input.SetTerrestrialActionsEnabled(false);
            _context.CharacterJump.CancelJump();
            _context.CharacterGravity.SetVerticalVelocity(0f);
            _context.Animator.SetBase(_context.AirborneAnimationData, true, _context.AirborneStateId,
                _context.CharacterMove.CommandedSpeedMetersPerSecond);
            _context.Input.Flight.SetFlying(true);
        }

        protected override State GetTransition()
        {
            bool hasLanded = _context.IsGrounded && (_wasDescending || _context.Input.GetFlightVerticalInput() < 0f);
            if (_context.Input.Flight.IsRequested && !hasLanded)
            {
                return null;
            }

            var root = (CharacterRootState)Parent;
            return _context.SwimmingMovement.CanEnterSwimming ? root.Swimming : root.Terrestrial;
        }

        protected override void OnFixedUpdate(float fixedDeltaTime)
        {
            if (_context.CharacterCrouch.IsCrouching && !_context.CharacterCrouch.ShouldStayCrouched())
            {
                _context.CharacterCrouch.ApplyStandState();
            }

            if (_context.CharacterMove.HasMovementInput)
            {
                _context.CharacterMove.MoveWithInput(canResolveSteps: false);
            }
            else
            {
                _context.CharacterMove.Decelerate();
            }

            float verticalInput = _context.Input.GetFlightVerticalInput();
            _wasDescending = verticalInput < 0f;
            _context.CharacterGravity.SetVerticalVelocity(verticalInput * VERTICAL_SPEED_METERS_PER_SECOND);
            _context.Animator.UpdateTransitionMixerParameter(_context.CharacterMove.CommandedSpeedMetersPerSecond);
        }

        protected override void OnExit()
        {
            _context.Input.Flight.CancelRequest();
            _context.CharacterGravity.SetVerticalVelocity(0f);
            _context.Input.SetTerrestrialActionsEnabled(true);
            _context.Input.Flight.SetFlying(false);
        }
    }
}
