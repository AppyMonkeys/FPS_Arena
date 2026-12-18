using System.Collections;
using UnityEngine;

namespace Arena.Refactor
{
    /// <summary>
    /// Weapon half of the old Arena.AnimationParameters: firing, aiming, reloading, holstering, inspecting, grenades,
    /// melee, weapon switching and the animation-event callbacks. Same animator states and parameters as before, so the
    /// arms/weapon animator controllers work unchanged. Movement-driven animator parameters live in PlayerArmsAnimator.
    /// Input arrives from PlayerController as plain method calls instead of InputAction callbacks.
    /// </summary>
    public class PlayerWeaponController : MonoBehaviour
    {
        [Header("Inventory")]
        [SerializeField] private Inventory inventory;
        [SerializeField] private int weaponIndexEquippedAtStart;

        [Header("Animator")]
        [Tooltip("The arms' Animator.")]
        [SerializeField] private Animator characterAnimator;
        [Tooltip("How smoothly aiming transitions play. Affects lots of things!")]
        [SerializeField] private float dampTimeAiming = 0.3f;
        [Tooltip("Determines how fast the character's weapons are aimed.")]
        [SerializeField] private float aimingSpeedMultiplier = 1.0f;
        [Tooltip("Interpolation speed for the running alpha (used for the running field of view).")]
        [SerializeField] private float runningInterpolationSpeed = 12.0f;

        [Header("Cameras")]
        [Tooltip("Weapon-only depth camera. Its field of view is driven here; the world FOV goes through PlayerCameraController.")]
        [SerializeField] private Camera cameraDepth;
        [SerializeField] private float fieldOfViewWeapon = 55.0f;
        [Tooltip("World field of view multiplier while sprinting.")]
        [SerializeField] private float fieldOfViewRunningMultiplier = 1.05f;

        [Header("Input Modes")]
        [SerializeField] private bool holdToAim = true;

        [Header("Grenades")]
        [SerializeField] private bool grenadesUnlimited;
        [SerializeField] private int grenadeTotal = 10;
        [SerializeField] private float grenadeSpawnOffset = 1.0f;
        [SerializeField] private GameObject grenadePrefab;

        private int layerOverlay;
        private int layerHolster;
        private int layerActions;

        private bool aiming;
        private bool wasAiming;
        private bool running;
        private bool holstered;
        private bool holstering;
        private bool reloading;
        private bool inspecting;
        private bool throwingGrenade;
        private bool meleeing;
        private bool bolting;
        private bool blockedByTraversal;
        private bool holsteredByTraversal;
        private float aimingAlpha;
        private float runningAlpha;
        private float lastShotTime;
        private int shotsFired;
        private int grenadeCount;

        private bool holdingButtonAim;
        private bool holdingButtonFire;
        private Vector2 axisLook;
        private Vector2 axisMovement;

        private Weapon equippedWeapon;
        private WeaponAttachmentManager weaponAttachmentManager;
        private Scope equippedScope;
        private Magzine equippedMagzine;

        #region Unity

        private void Awake()
        {
            inventory.Init(weaponIndexEquippedAtStart);
            RefreshWeaponSetup();
        }

        private void Start()
        {
            grenadeCount = grenadeTotal;
            layerHolster = characterAnimator.GetLayerIndex("Layer Holster");
            layerActions = characterAnimator.GetLayerIndex("Layer Actions");
            layerOverlay = characterAnimator.GetLayerIndex("Layer Overlay");
        }

        private void Update()
        {
            if (equippedWeapon == null)
            {
                return;
            }

            aiming = holdingButtonAim && CanAim();

            switch (aiming)
            {
                case true when !wasAiming:
                    equippedScope?.OnAim();
                    break;
                case false when wasAiming:
                    equippedScope?.OnAimStop();
                    break;
            }

            // Automatic fire
            if (holdingButtonFire)
            {
                if (CanPlayAnimationFire() && equippedWeapon.HasAmmunition() && equippedWeapon.IsAutomatic())
                {
                    if (Time.time - lastShotTime > 60f / equippedWeapon.GetRateOfFire())
                        Fire();
                }
                else
                {
                    shotsFired = 0;
                }
            }

            UpdateAnimator();

            aimingAlpha = characterAnimator.GetFloat(AHashes.AimingAlpha);
            runningAlpha = Mathf.Lerp(runningAlpha, running ? 1.0f : 0.0f, Time.deltaTime * runningInterpolationSpeed);

            if (cameraDepth != null)
            {
                cameraDepth.fieldOfView = Mathf.Lerp(fieldOfViewWeapon, fieldOfViewWeapon * equippedWeapon.GetFieldOfViewMultiplierAimWeapon(), aimingAlpha);
            }

            wasAiming = aiming;
        }

        private void UpdateAnimator()
        {
            // Cycled reloads stop once the magazine is (nearly) full.
            if (characterAnimator.GetBool(AHashes.Reloading) &&
                equippedWeapon.GetAmmunitionMax() - equippedWeapon.GetAmmunitionCurrent() < 1)
            {
                characterAnimator.SetBool(AHashes.Reloading, false);
                equippedWeapon.GetAnimator().SetBool(AHashes.Reloading, false);
            }

            characterAnimator.SetFloat(AHashes.AimingSpeedMultiplier, aimingSpeedMultiplier);
            characterAnimator.SetFloat(AHashes.AimingAlpha, aiming ? 1f : 0f, dampTimeAiming, Time.deltaTime);
            characterAnimator.SetBool(AHashes.Aim, aiming);
        }

        #endregion

        #region Input (called by PlayerController)

        public void SetFireHeld(bool held)
        {
            if (held)
            {
                holdingButtonFire = true;
                shotsFired = 0;

                // Semi-automatic weapons fire once per press; automatic ones are handled in Update.
                if (!CanPlayAnimationFire() || equippedWeapon == null)
                    return;

                if (equippedWeapon.HasAmmunition())
                {
                    if (!equippedWeapon.IsAutomatic() && Time.time - lastShotTime > 60.0f / equippedWeapon.GetRateOfFire())
                        Fire();
                }
                else
                {
                    FireEmpty();
                }
            }
            else
            {
                holdingButtonFire = false;
                shotsFired = 0;
            }
        }

        public void SetAimHeld(bool held)
        {
            if (holdToAim)
            {
                holdingButtonAim = held;
            }
            else if (held)
            {
                holdingButtonAim = !holdingButtonAim;
            }
        }

        public void TryReload()
        {
            if (CanPlayAnimationReload())
                PlayReloadAnimation();
        }

        public void TryInspect()
        {
            if (CanPlayAnimationInspect())
                Inspect();
        }

        public void TryToggleHolster()
        {
            if (!CanPlayAnimationHolster())
                return;

            SetHolstered(!holstered);
            holstering = true;
        }

        public void TryThrowGrenade()
        {
            if (CanPlayAnimationGrenadeThrow())
                PlayGrenadeThrow();
        }

        public void TryMelee()
        {
            if (CanPlayAnimationMelee())
                PlayMelee();
        }

        /// <summary>direction &gt; 0 = next weapon, &lt; 0 = previous.</summary>
        public void TryCycleWeapon(float direction)
        {
            if (inventory == null)
                return;

            int indexNext = direction >= 0f ? inventory.GetNextIndex() : inventory.GetLastIndex();
            int indexCurrent = inventory.GetEquippedIndex();

            if (CanChangeWeapon() && indexCurrent != indexNext)
                StartCoroutine(nameof(Equip), indexNext);
        }

        public void SetMoveInput(Vector2 move) => axisMovement = move;

        public void SetLookInput(Vector2 look) => axisLook = look;

        /// <summary>Whether the weapon state allows sprinting right now (aiming, reloading, firing... block it).</summary>
        public bool AllowsSprint()
        {
            if (inspecting || bolting) return false;
            if (meleeing || throwingGrenade) return false;
            if (reloading || aiming) return false;
            if (holdingButtonFire) return false;
            return !blockedByTraversal;
        }

        /// <summary>Told by PlayerController whether the character is actually sprinting this frame.</summary>
        public void SetRunning(bool isRunning) => running = isRunning;

        /// <summary>
        /// Ledge hanging: holsters the weapon quickly (like the old PlayerClimbing did) and blocks weapon actions.
        /// </summary>
        public void SetTraversalBlocked(bool blocked, bool holsterWeapon)
        {
            blockedByTraversal = blocked;

            if (blocked && holsterWeapon && !holstered)
            {
                holsteredByTraversal = true;
                characterAnimator.SetFloat("Play Rate Holster", 5f);
                SetHolstered(true);
            }
            else if (!blocked && holsteredByTraversal)
            {
                holsteredByTraversal = false;
                SetHolstered(false);
                characterAnimator.SetFloat("Play Rate Holster", 1f);
            }

            if (blocked)
            {
                holdingButtonFire = false;
                holdingButtonAim = holdToAim ? false : holdingButtonAim;
            }
        }

        #endregion

        #region Actions

        private void Inspect()
        {
            inspecting = true;
            characterAnimator.CrossFade("Inspect", 0.0f, layerActions, 0);
        }

        private void Fire()
        {
            shotsFired++;
            lastShotTime = Time.time;
            equippedWeapon.Fire(aiming && equippedScope != null ? equippedScope.GetMultiplierSpread() : 1.0f);

            characterAnimator.CrossFade("Fire", 0.05f, layerOverlay, 0);

            if (equippedWeapon.IsBoltAction() && equippedWeapon.HasAmmunition())
                UpdateBolt(true);

            if (!equippedWeapon.HasAmmunition() && equippedWeapon.GetAutomaticallyReloadOnEmpty())
                StartCoroutine(nameof(TryReloadAutomatic));
        }

        private void FireEmpty()
        {
            lastShotTime = Time.time;
            characterAnimator.CrossFade("Fire Empty", 0.05f, layerOverlay, 0);
        }

        private void PlayReloadAnimation()
        {
            string stateName = equippedWeapon.HasCycledReload() ? "Reload Open" : (equippedWeapon.HasAmmunition() ? "Reload" : "Reload Empty");
            characterAnimator.Play(stateName, layerActions, 0.0f);
            characterAnimator.SetBool(AHashes.Reloading, reloading = true);
            equippedWeapon.Reload();
        }

        private IEnumerator TryReloadAutomatic()
        {
            yield return new WaitForSeconds(equippedWeapon.GetAutomaticallyReloadOnEmptyDelay());
            PlayReloadAnimation();
        }

        private IEnumerator Equip(int index = 0)
        {
            if (!holstered)
            {
                SetHolstered(holstering = true);
                yield return new WaitUntil(() => holstering == false);
            }

            SetHolstered(false);
            characterAnimator.Play("Unholster", layerHolster, 0);

            inventory.Equip(index);
            RefreshWeaponSetup();
        }

        private void RefreshWeaponSetup()
        {
            if ((equippedWeapon = inventory.GetEquipped()) == null)
                return;

            // Each weapon brings its own arms animator controller.
            characterAnimator.runtimeAnimatorController = equippedWeapon.GetAnimatorController();

            weaponAttachmentManager = equippedWeapon.GetAttachmentManager();
            if (weaponAttachmentManager == null)
                return;

            equippedScope = weaponAttachmentManager.GetEquippedScope();
            equippedMagzine = weaponAttachmentManager.GetEquippedMagazine();
        }

        private void PlayGrenadeThrow()
        {
            throwingGrenade = true;
            characterAnimator.CrossFade("Grenade Throw", 0.15f, characterAnimator.GetLayerIndex("Layer Actions Arm Left"), 0.0f);
            characterAnimator.CrossFade("Grenade Throw", 0.05f, characterAnimator.GetLayerIndex("Layer Actions Arm Right"), 0.0f);
        }

        private void PlayMelee()
        {
            meleeing = true;
            characterAnimator.CrossFade("Knife Attack", 0.05f, characterAnimator.GetLayerIndex("Layer Actions Arm Left"), 0.0f);
            characterAnimator.CrossFade("Knife Attack", 0.05f, characterAnimator.GetLayerIndex("Layer Actions Arm Right"), 0.0f);
        }

        private void UpdateBolt(bool value)
        {
            characterAnimator.SetBool(AHashes.Bolt, bolting = value);
        }

        private void SetHolstered(bool value = true)
        {
            holstered = value;
            characterAnimator.SetBool("Holstered", holstered);
        }

        #endregion

        #region Permission checks

        private bool BusyWithAction => meleeing || throwingGrenade || reloading || bolting || inspecting || blockedByTraversal;

        private bool CanPlayAnimationFire() => !holstered && !holstering && !BusyWithAction;

        private bool CanPlayAnimationReload()
        {
            if (equippedWeapon == null || BusyWithAction)
                return false;
            return equippedWeapon.CanReloadWhenFull() || !equippedWeapon.IsFull();
        }

        private bool CanPlayAnimationGrenadeThrow()
        {
            if (holstered || holstering || BusyWithAction)
                return false;
            return grenadesUnlimited || grenadeCount > 0;
        }

        private bool CanPlayAnimationMelee() => !holstered && !holstering && !BusyWithAction;

        private bool CanPlayAnimationHolster() => !BusyWithAction;

        private bool CanChangeWeapon() => !holstering && !BusyWithAction;

        private bool CanPlayAnimationInspect() => !holstered && !holstering && !BusyWithAction;

        private bool CanAim() => !holstered && !holstering && !inspecting && !meleeing && !throwingGrenade && !blockedByTraversal;

        #endregion

        #region Getters (same names as AnimationParameters, used by the copied motions)

        public int GetShotsFired() => shotsFired;
        public Camera GetCameraDepth() => cameraDepth;
        public Inventory GetInventory() => inventory;
        public Weapon GetEquippedWeapon() => equippedWeapon;
        public int GetGrenadesCurrent() => grenadeCount;
        public int GetGrenadesTotal() => grenadeTotal;
        public bool IsRunning() => running;
        public bool IsHolstered() => holstered;
        public bool IsReloading() => reloading;
        public bool IsThrowingGrenade() => throwingGrenade;
        public bool IsMeleeing() => meleeing;
        public bool IsAiming() => aiming;
        public bool IsInspecting() => inspecting;
        public bool IsHoldingButtonFire() => holdingButtonFire;
        public Vector2 GetInputMovement() => axisMovement;
        public Vector2 GetInputLook() => axisLook;
        public float GetAimingAlpha() => aimingAlpha;
        public float GetRunningAlpha() => runningAlpha;

        /// <summary>World field of view multiplier from aiming (scope) and sprinting. Applied by PlayerCameraController.</summary>
        public float GetWorldFieldOfViewMultiplier()
        {
            float aimMultiplier = equippedWeapon != null ? equippedWeapon.GetFieldOfViewMultiplierAim() : 1f;
            float runMultiplier = Mathf.Lerp(1f, fieldOfViewRunningMultiplier, runningAlpha);
            return Mathf.Lerp(1f, aimMultiplier, aimingAlpha) * runMultiplier;
        }

        #endregion

        #region Animation events (forwarded by PlayerAnimationEventHandler)

        public void EjectCasing()
        {
            if (equippedWeapon != null)
                equippedWeapon.EjectCasing();
        }

        public void FillAmmunition(int amount)
        {
            if (equippedWeapon != null)
                equippedWeapon.FillAmmunition(amount);
        }

        public void SetActiveMagazine(int active)
        {
            if (equippedMagzine != null)
                equippedMagzine.gameObject.SetActive(active != 0);
        }

        public void SetSlideBack(int back)
        {
            if (equippedWeapon != null)
                equippedWeapon.SetSlideBack(back);
        }

        public void AnimationEndedBolt() => UpdateBolt(false);
        public void AnimationEndedReload() => reloading = false;
        public void AnimationEndedGrenadeThrow() => throwingGrenade = false;
        public void AnimationEndedMelee() => meleeing = false;
        public void AnimationEndedInspect() => inspecting = false;
        public void AnimationEndedHolster() => holstering = false;

        public void PlayOpen()
        {
            AudioManagerServices.instance.PlayOneShot(equippedWeapon.GetAudioClipReloadOpen(), new AudioSettings(1, 0, true));
        }

        public void PlayClose()
        {
            AudioManagerServices.instance.PlayOneShot(equippedWeapon.GetAudioClipReloadClose(), new AudioSettings(1, 0, true));
        }

        #endregion
    }
}
