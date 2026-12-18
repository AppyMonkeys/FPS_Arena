using UnityEngine;

namespace Arena.Refactor
{
    /// <summary>
    /// Port of PickUpDrops: picks up health/ammo drops in front of the player. Triggered by PlayerController's
    /// Interact action instead of an InputAction callback.
    /// </summary>
    public class PlayerPickupInteractor : MonoBehaviour
    {
        [SerializeField] private Transform _viewOrigin;
        [SerializeField] private LayerMask _dropLayer;
        [SerializeField] private float _probeRadius = 2f;
        [SerializeField] private float _probeDistance = 10f;
        [SerializeField] private PlayerHealth _playerHealth;

        /// <summary>Returns true if something was picked up.</summary>
        public bool TryPickup()
        {
            if (_viewOrigin == null ||
                !Physics.SphereCast(_viewOrigin.position, _probeRadius, _viewOrigin.forward, out RaycastHit __hit, _probeDistance, _dropLayer))
            {
                return false;
            }

            if (__hit.collider.TryGetComponent(out HealthPack __healthPack) && _playerHealth != null)
            {
                _playerHealth.AddHealthToPlayer(__healthPack.HealthGain);
            }

            // Same as PickUpDrops: drops are a child collider under the pickup root.
            Transform __root = __hit.collider.transform.parent != null ? __hit.collider.transform.parent : __hit.collider.transform;
            Destroy(__root.gameObject);
            return true;
        }

        private void OnDrawGizmosSelected()
        {
            if (_viewOrigin != null)
            {
                Gizmos.DrawLine(_viewOrigin.position, _viewOrigin.position + _viewOrigin.forward * _probeDistance);
            }
        }
    }
}
