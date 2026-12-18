using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Arena.Refactor
{
    /// <summary>
    /// Reads the player's InputActionAsset and re-broadcasts every action as a UnityEvent, the same way
    /// MechInputHandler does for the mech. Gameplay code never touches the Input System directly.
    /// Button events carry "held" (true on press, false on release); one-shot actions fire on press only.
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private string _actionMapName = "Player";
        [SerializeField] private bool _enableOnStart = true;

        [Header("Movement")]
        [SerializeField] private UnityEvent<Vector2> _onMoveInput;
        [SerializeField] private UnityEvent<Vector2> _onLookInput;
        [SerializeField] private UnityEvent<bool> _onJumpInput;
        [SerializeField] private UnityEvent<bool> _onSprintInput;
        [SerializeField] private UnityEvent<bool> _onCrouchInput;
        [SerializeField] private UnityEvent _onDashPressed;
        [SerializeField] private UnityEvent<float> _onLeanInput;
        [Tooltip("Grappling hook button (\"Hook\" action): true on press, false on release.")]
        [SerializeField] private UnityEvent<bool> _onHookInput;

        [Header("Weapons")]
        [SerializeField] private UnityEvent<bool> _onFireInput;
        [SerializeField] private UnityEvent<bool> _onAimInput;
        [SerializeField] private UnityEvent _onReloadPressed;
        [SerializeField] private UnityEvent _onInspectPressed;
        [SerializeField] private UnityEvent _onHolsterPressed;
        [SerializeField] private UnityEvent _onLowerWeaponPressed;
        [SerializeField] private UnityEvent _onGrenadePressed;
        [SerializeField] private UnityEvent _onMeleePressed;
        [Tooltip("+1 next weapon, -1 previous weapon.")]
        [SerializeField] private UnityEvent<float> _onCycleWeapon;

        [Header("Interaction")]
        [SerializeField] private UnityEvent _onInteractPressed;

        private InputActionMap _map;
        private readonly List<(InputAction action, Action<InputAction.CallbackContext> callback, bool performed, bool canceled, bool started)> _bindings = new();

        private void Awake()
        {
            // Work on a private copy so several players (or a mech) never share action state.
            InputActionAsset __asset = Instantiate(_inputActions);
            _map = __asset.FindActionMap(_actionMapName, throwIfNotFound: true);

            BindValue("Move", _onMoveInput);
            BindValue("Look", _onLookInput);
            BindValue("Lean", _onLeanInput);
            BindHeld("Jump", _onJumpInput);
            BindHeld("Sprint", _onSprintInput);
            BindHeld("Crouch", _onCrouchInput);
            BindHeld("Fire", _onFireInput);
            BindHeld("Aim", _onAimInput);
            if (_map.FindAction("Hook") != null)
            {
                BindHeld("Hook", _onHookInput);
            }
            BindPressed("Dash", _onDashPressed);
            BindPressed("Reload", _onReloadPressed);
            BindPressed("Inspect", _onInspectPressed);
            BindPressed("Holster", _onHolsterPressed);
            BindPressed("LowerWeapon", _onLowerWeaponPressed);
            BindPressed("Grenade", _onGrenadePressed);
            BindPressed("Melee", _onMeleePressed);
            BindPressed("Interact", _onInteractPressed);
            Bind("NextWeapon", __context => _onCycleWeapon.Invoke(1f), performed: true);
            Bind("WeaponScroll", __context =>
            {
                float __scroll = __context.ReadValue<Vector2>().y;
                if (Mathf.Abs(__scroll) > 0.01f)
                {
                    _onCycleWeapon.Invoke(Mathf.Sign(__scroll));
                }
            }, performed: true);
        }

        private void OnEnable()
        {
            foreach (var __binding in _bindings)
            {
                if (__binding.started) __binding.action.started += __binding.callback;
                if (__binding.performed) __binding.action.performed += __binding.callback;
                if (__binding.canceled) __binding.action.canceled += __binding.callback;
            }
        }

        private void Start()
        {
            if (_enableOnStart)
            {
                EnablePlayerControls();
            }
        }

        private void OnDisable()
        {
            foreach (var __binding in _bindings)
            {
                if (__binding.started) __binding.action.started -= __binding.callback;
                if (__binding.performed) __binding.action.performed -= __binding.callback;
                if (__binding.canceled) __binding.action.canceled -= __binding.callback;
            }
        }

        private void OnDestroy()
        {
            if (_map != null)
            {
                Destroy(_map.asset);
            }
        }

        public void EnablePlayerControls()
        {
            _map.Enable();
        }

        /// <summary>Disables input and broadcasts "released"/zero for everything held, so nothing stays stuck on.</summary>
        public void DisablePlayerControls()
        {
            _map.Disable();
            _onMoveInput.Invoke(Vector2.zero);
            _onLookInput.Invoke(Vector2.zero);
            _onLeanInput.Invoke(0f);
            _onJumpInput.Invoke(false);
            _onSprintInput.Invoke(false);
            _onCrouchInput.Invoke(false);
            _onFireInput.Invoke(false);
            _onAimInput.Invoke(false);
            _onHookInput?.Invoke(false);
        }

        private void BindValue(string actionName, UnityEvent<Vector2> target)
        {
            Bind(actionName, __context => target.Invoke(__context.ReadValue<Vector2>()), performed: true, canceled: true);
        }

        private void BindValue(string actionName, UnityEvent<float> target)
        {
            Bind(actionName, __context => target.Invoke(__context.ReadValue<float>()), performed: true, canceled: true);
        }

        private void BindHeld(string actionName, UnityEvent<bool> target)
        {
            Bind(actionName, __context => target.Invoke(__context.phase != InputActionPhase.Canceled), performed: true, canceled: true);
        }

        private void BindPressed(string actionName, UnityEvent target)
        {
            Bind(actionName, __context => target.Invoke(), performed: true);
        }

        private void Bind(string actionName, Action<InputAction.CallbackContext> callback, bool performed = false, bool canceled = false, bool started = false)
        {
            InputAction __action = _map.FindAction(actionName, throwIfNotFound: true);
            _bindings.Add((__action, callback, performed, canceled, started));
        }
    }
}
