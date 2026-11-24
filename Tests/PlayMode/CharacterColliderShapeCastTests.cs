using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace PhysicsCharacterController.Tests.PlayMode
{
    public sealed class CharacterColliderShapeCastTests
    {
        private const string BOX_PREFAB_GUID = "8293cc18259c08447a639333d385fdcc";
        private const string CAPSULE_PREFAB_GUID = "173a1bb4e62b8ef4a971f0a9d7ee9983";
        private const float OBSTACLE_DISTANCE_METERS = 3f;
        private const float CAST_DISTANCE_METERS = 5f;
        private static readonly Vector3 SHAPE_POSITION_METERS = new(-3000f, 1000f, 3000f);

        private readonly RaycastHit[] _castResults = new RaycastHit[8];
        private IObjectResolver _container;
        private GameObject _shapeInstance;
        private GameObject _obstacle;

        #region Unity Lifecycle

        [SetUp]
        public void SetUp()
        {
            _container = new ContainerBuilder().Build();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_shapeInstance);
            Object.Destroy(_obstacle);
            yield return null;
            _container.Dispose();
        }

        #endregion

        #region Public Methods

        [UnityTest]
        public IEnumerator CapsuleCastAtPoseNonAlloc_AfterAwake_UsesRequestedWorldPose()
        {
            CharacterColliderShape shape = InstantiateShape(CAPSULE_PREFAB_GUID);
            yield return null;

            AssertCastHitsObstacleAtRequestedPose(shape, new Vector3(1000f, 2000f, 0f));
        }

        [UnityTest]
        public IEnumerator BoxCastAtPoseNonAlloc_AfterAwake_UsesRequestedWorldPose()
        {
            CharacterColliderShape shape = InstantiateShape(BOX_PREFAB_GUID);
            yield return null;

            AssertCastHitsObstacleAtRequestedPose(shape, new Vector3(1100f, 2000f, 0f));
        }

        #endregion

        #region Private Methods

        private CharacterColliderShape InstantiateShape(string prefabGuid)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(prefabGuid));
            Assert.That(prefab, Is.Not.Null, $"Missing collider shape fixture with GUID {prefabGuid}.");
            _shapeInstance = _container.Instantiate(prefab, SHAPE_POSITION_METERS, Quaternion.identity);
            _shapeInstance.GetComponent<Rigidbody>().isKinematic = true;
            // The fixture prefabs are authored inactive, so activation is what runs Awake.
            _shapeInstance.SetActive(true);
            return _shapeInstance.GetComponentInChildren<CharacterColliderShape>();
        }

        private void AssertCastHitsObstacleAtRequestedPose(CharacterColliderShape shape, Vector3 requestedPositionMeters)
        {
            _obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _obstacle.transform.position = requestedPositionMeters + Vector3.forward * OBSTACLE_DISTANCE_METERS;
            Physics.SyncTransforms();

            int hitCount = shape.CastAtPoseNonAlloc(
                requestedPositionMeters,
                Quaternion.identity,
                Vector3.forward,
                CAST_DISTANCE_METERS,
                _castResults,
                1 << _obstacle.layer,
                QueryTriggerInteraction.Ignore);

            Assert.That(ContainsObstacle(hitCount), Is.True);
        }

        private bool ContainsObstacle(int hitCount)
        {
            Collider obstacleCollider = _obstacle.GetComponent<Collider>();
            for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
            {
                if (_castResults[hitIndex].collider == obstacleCollider)
                {
                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}
