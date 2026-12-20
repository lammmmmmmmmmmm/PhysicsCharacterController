using System;
using Pathfinding;
using UnityEngine;

namespace PhysicsCharacterController
{
    public enum NavigationStatus { Stopped, Pending, Moving, Arrived, Unreachable }

    public class AICharacterInput : BaseCharacterInput
    {
        [SerializeField] private Seeker _seeker;
        [SerializeField, Min(0.01f)] private float _nextWaypointDistance = 3f;
        [SerializeField, Min(0.01f)] private float _stoppingDistanceMeters = 0.3f;
        [Tooltip("Maximum horizontal offset accepted when A* projects the requested destination onto the graph.")]
        [SerializeField, Min(0f)] private float _pathEndpointToleranceMeters = 0.75f;
        [Tooltip("Optional local avoidance. Without it the character follows its path straight through other agents.")]
        [SerializeField] private AICharacterAvoidance _avoidance;

        private Path _currentPath;
        private Path _requestedPath;
        private int _currentWaypointIndex;
        private ulong _requestVersion;
        private Vector3 _destinationMeters;
        private Vector3 _pathDestinationMeters;
        private Vector3 _waypointMeters;
        private Func<float> _getNavigationHeightMeters;
        private Func<Path, bool> _isPathUsable;
        private StepChecker _swimExitStepChecker;
        private float _arrivalHeightToleranceMeters = SURFACE_ARRIVAL_TOLERANCE_METERS;
        private const float SURFACE_ARRIVAL_TOLERANCE_METERS = 0.55f;
        private const float SURFACE_WAYPOINT_TOLERANCE_METERS = 0.35f;

        public override bool SupportsDiving => false;
        public override bool UsesWorldSpaceSwimDirection => true;
        public Path CurrentPath => _currentPath;
        public Vector3 NavigationPositionMeters
        {
            get
            {
                Vector3 positionMeters = transform.position;
                if (_getNavigationHeightMeters != null) positionMeters.y = _getNavigationHeightMeters();
                return positionMeters;
            }
        }
        public NavigationStatus Status { get; private set; }
        /// <summary>A path is being calculated. The character may still be moving along an earlier one, see <see cref="RedirectTo"/>.</summary>
        public bool IsPathPending => _requestedPath != null;
        // Preserve the legacy idle/completed flag; Status distinguishes failure from arrival.
        public bool HasReachedDestination => Status != NavigationStatus.Pending && Status != NavigationStatus.Moving;
        public Vector3 CurrentTargetPositionMeters => _destinationMeters;

        #region Unity Lifecycle

        private void Update()
        {
            AdvanceWaypoint();
            if (_avoidance)
            {
                _avoidance.SetDesiredTarget(_waypointMeters, _destinationMeters, AreNormalActionsEnabled && Status == NavigationStatus.Moving);
            }
        }

        private void OnDisable()
        {
            Stop();
        }

        #endregion

        #region Public Methods

        public void ConfigurePathSurface(ITraversalProvider traversalProvider, Func<Path, bool> isPathUsable, float groundStepHeightMeters)
        {
            _seeker.traversalProvider = traversalProvider;
            _isPathUsable = isPathUsable;
            _arrivalHeightToleranceMeters = Mathf.Max(SURFACE_ARRIVAL_TOLERANCE_METERS, groundStepHeightMeters);
        }

        public void SetNavigationHeightSource(Func<float> getNavigationHeightMeters) => _getNavigationHeightMeters = getNavigationHeightMeters;

        public void SetSwimExitStepChecker(StepChecker stepChecker) => _swimExitStepChecker = stepChecker;

        public override bool TryApplySwimExitStep(Vector3 velocityMetersPerSecond, float deltaSeconds, float surfaceHeightMeters)
        {
            return _swimExitStepChecker && _swimExitStepChecker.TryApplySwimExitStep(velocityMetersPerSecond, deltaSeconds, surfaceHeightMeters);
        }

        public void SetTraversableTags(int tagMask) => _seeker.traversableTags = tagMask;

        public void SetSprinting(bool isSprinting)
        {
            if (IsSprintRequested != isSprinting)
            {
                InvokeSprint(isSprinting);
            }
        }

        public override float GetMoveAngle()
        {
            if (!AreNormalActionsEnabled || Status != NavigationStatus.Moving)
            {
                return transform.eulerAngles.y;
            }

            Vector3 direction = _waypointMeters - transform.position;
            if (_avoidance)
            {
                direction = _avoidance.GetSteeredDirection(direction);
            }

            return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }

        public override Vector2 GetMoveInput()
        {
            return AreNormalActionsEnabled && Status == NavigationStatus.Moving ? Vector2.one : Vector2.zero;
        }

        public void SetTarget(Vector3 targetPosition)
        {
            SetDestination(targetPosition, _stoppingDistanceMeters);
        }

        /// <summary>Stops, then sets off once the path to the destination is calculated. See <see cref="RedirectTo"/> to keep moving meanwhile.</summary>
        public void SetDestination(Vector3 positionMeters, float stoppingDistanceMeters)
        {
            Stop();
            _destinationMeters = positionMeters;
            _stoppingDistanceMeters = Mathf.Max(0.01f, stoppingDistanceMeters);
            if (!isActiveAndEnabled)
            {
                Debug.LogWarning("AI navigation request ignored because the input is disabled.", this);
                return;
            }
            if (IsAtDestination())
            {
                Status = NavigationStatus.Arrived;
                return;
            }
            Status = NavigationStatus.Pending;
            RequestPathToDestination();
        }

        /// <summary>Changes the destination or refreshes the path without pausing: the current path is followed until the new one replaces it.</summary>
        /// <remarks>
        /// Characters that repath on a game-time interval need this. Stopping for every refresh costs them whole frames of movement, and once
        /// one sped-up frame spans the interval they never move at all.
        /// </remarks>
        public void RedirectTo(Vector3 positionMeters, float stoppingDistanceMeters)
        {
            if (_currentPath == null)
            {
                SetDestination(positionMeters, stoppingDistanceMeters);
                return;
            }

            CancelPendingPath();
            _destinationMeters = positionMeters;
            _stoppingDistanceMeters = Mathf.Max(0.01f, stoppingDistanceMeters);
            if (IsAtDestination())
            {
                CompleteMovement();
                return;
            }

            RequestPathToDestination();
        }

        public void Stop()
        {
            bool wasMoving = Status == NavigationStatus.Moving;
            CancelPendingPath();
            ReleasePath();
            _currentWaypointIndex = 0;
            _destinationMeters = transform.position;
            _waypointMeters = transform.position;
            Status = NavigationStatus.Stopped;
            if (wasMoving) InvokeMoveStop();
        }

        #endregion

        #region Private Methods

        private void RequestPathToDestination()
        {
            var request = new PathRequest(this, _requestVersion);
            _requestedPath = ABPath.Construct(NavigationPositionMeters, _destinationMeters, null);
            _requestedPath.Claim(this);
            // Seeker callbacks run after endpoint projection and the other path modifiers.
            _seeker.StartPath(_requestedPath, request.AcceptPath);
        }

        private void CompleteMovement()
        {
            CancelPendingPath();
            ReleasePath();
            Status = NavigationStatus.Arrived;
            InvokeMoveStop();
        }

        private void CancelPendingPath()
        {
            _requestVersion++;
            Path pendingPath = _requestedPath;
            _requestedPath = null;
            _seeker.CancelCurrentPathRequest();
            if (pendingPath != null) pendingPath.Release(this);
        }

        private void AcceptPath(Path path, ulong requestVersion)
        {
            if (requestVersion != _requestVersion || path != _requestedPath || !isActiveAndEnabled)
            {
                Debug.Log("Discarded a superseded AI path result.", this);
                return;
            }

            _requestedPath = null;
            if (!path.error && _isPathUsable != null && !_isPathUsable(path))
            {
                path.Release(this);
                ReleasePath();
                Status = NavigationStatus.Unreachable;
                InvokeMoveStop();
                return;
            }

            if (path.error || path.vectorPath == null || path.vectorPath.Count == 0 || !IsAcceptableEndpoint(path.vectorPath[^1]))
            {
                string failure = path.errorLog;
                if (!path.error)
                {
                    failure = path.vectorPath == null || path.vectorPath.Count == 0
                        ? "A* returned no waypoints."
                        : $"Path endpoint {path.vectorPath[path.vectorPath.Count - 1]} is " +
                          $"{HorizontalDistanceMeters(path.vectorPath[path.vectorPath.Count - 1], _destinationMeters):F2} meters " +
                          $"from the destination; allowed offset is {Mathf.Max(_stoppingDistanceMeters, _pathEndpointToleranceMeters):F2} meters.";
                }
                path.Release(this);
                ReleasePath();
                Status = NavigationStatus.Unreachable;
                InvokeMoveStop();
                Debug.LogWarning($"AI destination {_destinationMeters} is unreachable: {failure}", this);
                return;
            }
            bool isAlreadyMoving = _currentPath != null;
            // Transfer the pending request's claim to the active path without returning it to the pool.
            ReleasePath();
            _currentPath = path;
            _pathDestinationMeters = _destinationMeters;
            _currentWaypointIndex = isAlreadyMoving && HasLeftPathStart(path) ? 1 : 0;
            _waypointMeters = path.vectorPath[_currentWaypointIndex];
            Status = NavigationStatus.Moving;
            AdvanceWaypoint();
            if (!isAlreadyMoving && Status == NavigationStatus.Moving && AreNormalActionsEnabled) InvokeMoveStart(Vector2.one);
        }

        // The path starts where it was requested. A character that kept moving since then would turn around to touch that point first.
        private bool HasLeftPathStart(Path path)
        {
            if (path.vectorPath.Count < 2)
            {
                return false;
            }

            Vector3 startMeters = path.vectorPath[0];
            Vector3 outgoingDirection = path.vectorPath[1] - startMeters;
            Vector3 offsetFromStartMeters = transform.position - startMeters;
            outgoingDirection.y = 0f;
            offsetFromStartMeters.y = 0f;
            return Vector3.Dot(offsetFromStartMeters, outgoingDirection) > 0f;
        }

        private void AdvanceWaypoint()
        {
            if (_currentPath == null || (Status != NavigationStatus.Moving && Status != NavigationStatus.Pending))
            {
                return;
            }

            if (IsAtDestination())
            {
                CompleteMovement();
                return;
            }

            float waypointToleranceMeters = _getNavigationHeightMeters == null
                ? _nextWaypointDistance : Mathf.Min(_nextWaypointDistance, SURFACE_WAYPOINT_TOLERANCE_METERS);
            while (_currentWaypointIndex < _currentPath.vectorPath.Count - 1 &&
                (HorizontalDistanceMeters(transform.position, _currentPath.vectorPath[_currentWaypointIndex]) <= waypointToleranceMeters ||
                 HasPassedWaypoint(_currentWaypointIndex) && _getNavigationHeightMeters == null))
            {
                _currentWaypointIndex++;
            }
            _waypointMeters = _currentWaypointIndex == _currentPath.vectorPath.Count - 1
                ? _pathDestinationMeters : _currentPath.vectorPath[_currentWaypointIndex];
        }

        // Avoidance can hold the character off a waypoint (another agent may stand on it), so a waypoint also counts as
        // reached once the character is past it along the segment that leads into it. Using the incoming segment keeps
        // corner waypoints from being skipped before the character has rounded them.
        private bool HasPassedWaypoint(int waypointIndex)
        {
            if (waypointIndex == 0)
            {
                return false;
            }

            Vector3 waypointMeters = _currentPath.vectorPath[waypointIndex];
            Vector3 incomingDirection = waypointMeters - _currentPath.vectorPath[waypointIndex - 1];
            Vector3 offsetFromWaypointMeters = transform.position - waypointMeters;
            incomingDirection.y = 0f;
            offsetFromWaypointMeters.y = 0f;
            return Vector3.Dot(offsetFromWaypointMeters, incomingDirection) > 0f;
        }

        private void ReleasePath()
        {
            if (_currentPath == null) return;
            _currentPath.Release(this);
            _currentPath = null;
        }

        private bool IsAtDestination()
        {
            Vector3 positionMeters = NavigationPositionMeters;
            return HorizontalDistanceMeters(positionMeters, _destinationMeters) <= _stoppingDistanceMeters &&
                (_getNavigationHeightMeters == null || Mathf.Abs(positionMeters.y - _destinationMeters.y) <= _arrivalHeightToleranceMeters);
        }

        private bool IsAcceptableEndpoint(Vector3 endpointMeters)
        {
            return HorizontalDistanceMeters(endpointMeters, _destinationMeters) <= Mathf.Max(_stoppingDistanceMeters, _pathEndpointToleranceMeters) &&
                (_getNavigationHeightMeters == null || Mathf.Abs(endpointMeters.y - _destinationMeters.y) <= SURFACE_ARRIVAL_TOLERANCE_METERS);
        }

        // Graph nodes lie on the floor; the controller root sits at the collider center.
        private static float HorizontalDistanceMeters(Vector3 firstMeters, Vector3 secondMeters)
        {
            return new Vector2(firstMeters.x - secondMeters.x, firstMeters.z - secondMeters.z).magnitude;
        }

        private sealed class PathRequest
        {
            private readonly AICharacterInput _input;
            private readonly ulong _version;

            public PathRequest(AICharacterInput input, ulong version) { _input = input; _version = version; }
            public void AcceptPath(Path path) => _input.AcceptPath(path, _version);
        }

        #endregion
    }
}
