using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Silences every game and editor input while an overlay that lives outside the scene (the feedback panel) owns
/// the screen (LOK-6393). The overlay says which actions it still needs; everything else that is enabled gets a
/// binding mask that matches no binding, and gets its previous mask back when the last owner releases.
/// </summary>
/// <remarks>
/// <para>Why a mask and not Disable(): the mask leaves every action's enabled state alone, so each owner's own
/// Enable/Disable bookkeeping keeps working (InputContextController, PlayerInputHandler, ...). Disabling would fight
/// those owners, and restoring a snapshot afterwards would undo whatever they changed while the overlay was up.</para>
/// <para>Why a path mask: <c>InputBinding.Matches</c> requires the mask's path to match the binding's path, so a
/// path no binding has disables every binding. A group mask would not: group-less bindings match any group mask,
/// and most of ours have no groups.</para>
/// <para>Actions in a map are masked at map level, so an action the map enables later is covered too. Standalone
/// serialized <see cref="InputAction"/> fields have no map and are masked one by one.</para>
/// <para>Scripts that read <c>Gamepad.current</c> / <c>Keyboard.current</c> directly bypass actions entirely and
/// must check <see cref="IsBlocked"/> themselves.</para>
/// <para>Setting a mask re-resolves bindings. Never call <see cref="Refresh"/> or <see cref="Release"/> from inside an
/// action callback: re-resolving inside the Input System's state-change loop is the PS5 FireStateChangeNotifications
/// crash. Call them from Update.</para>
/// </remarks>
public static class OverlayInputBlock
{
    private static readonly InputBinding BlockedMask = new InputBinding { path = "<LokkoOverlayInputBlock>" };

    private static readonly HashSet<object> Owners = new HashSet<object>();
    private static readonly Dictionary<InputActionMap, InputBinding?> MaskedMaps = new Dictionary<InputActionMap, InputBinding?>();
    private static readonly Dictionary<InputAction, InputBinding?> MaskedActions = new Dictionary<InputAction, InputBinding?>();

    // Scratch collections, reused every frame the block is held.
    private static readonly List<InputAction> EnabledActions = new List<InputAction>();
    private static readonly HashSet<InputAction> ExemptActions = new HashSet<InputAction>();
    private static readonly HashSet<InputActionMap> ExemptMaps = new HashSet<InputActionMap>();
    private static readonly List<InputActionMap> MapsToRestore = new List<InputActionMap>();

    /// <summary>True while any overlay holds the block. Direct device readers return neutral input while set.</summary>
    public static bool IsBlocked => Owners.Count > 0;

    /// <summary>Starts (or keeps) the block for <paramref name="owner"/>. Idempotent.</summary>
    public static void Acquire(object owner)
    {
        if (owner != null) Owners.Add(owner);
    }

    /// <summary>Drops <paramref name="owner"/>'s hold. When nobody holds the block any more, every mask is restored. Idempotent.</summary>
    public static void Release(object owner)
    {
        if (owner == null || !Owners.Remove(owner) || Owners.Count > 0) return;

        foreach (KeyValuePair<InputActionMap, InputBinding?> __entry in MaskedMaps)
        {
            if (IsAssetDestroyed(__entry.Key)) continue;
            try { __entry.Key.bindingMask = __entry.Value; }
            catch (Exception __e) { Debug.LogException(__e); }
        }
        foreach (KeyValuePair<InputAction, InputBinding?> __entry in MaskedActions)
        {
            try { __entry.Key.bindingMask = __entry.Value; }
            catch (Exception __e) { Debug.LogException(__e); }
        }
        MaskedMaps.Clear();
        MaskedActions.Clear();
    }

    /// <summary>
    /// Masks every enabled action not already masked, except <paramref name="exempt"/>. An exempt action that
    /// belongs to a map exempts its whole map. Call every frame while the block is held: it picks up actions
    /// enabled since the last call and follows a change of exempt set (a scene swapping its UI input asset).
    /// </summary>
    public static void Refresh(IReadOnlyList<InputAction> exempt)
    {
        if (!IsBlocked) return;

        ExemptActions.Clear();
        ExemptMaps.Clear();
        if (exempt != null)
        {
            for (int __i = 0; __i < exempt.Count; __i++)
            {
                InputAction __action = exempt[__i];
                if (__action == null) continue;
                ExemptActions.Add(__action);
                if (__action.actionMap != null) ExemptMaps.Add(__action.actionMap);
            }
        }

        // A map masked earlier that is now exempt (the scene swapped its UI actions) gets its mask back.
        MapsToRestore.Clear();
        foreach (KeyValuePair<InputActionMap, InputBinding?> __entry in MaskedMaps)
        {
            if (ExemptMaps.Contains(__entry.Key)) MapsToRestore.Add(__entry.Key);
        }
        for (int __i = 0; __i < MapsToRestore.Count; __i++)
        {
            InputActionMap __map = MapsToRestore[__i];
            __map.bindingMask = MaskedMaps[__map];
            MaskedMaps.Remove(__map);
        }

        EnabledActions.Clear();
        InputSystem.ListEnabledActions(EnabledActions);
        for (int __i = 0; __i < EnabledActions.Count; __i++)
        {
            InputAction __action = EnabledActions[__i];
            if (ExemptActions.Contains(__action)) continue;

            InputActionMap __map = __action.actionMap;
            if (__map != null)
            {
                if (ExemptMaps.Contains(__map) || MaskedMaps.ContainsKey(__map)) continue;
                MaskedMaps.Add(__map, __map.bindingMask);
                __map.bindingMask = BlockedMask;
            }
            else
            {
                if (MaskedActions.ContainsKey(__action)) continue;
                MaskedActions.Add(__action, __action.bindingMask);
                __action.bindingMask = BlockedMask;
            }
        }
    }

    // A PlayerInput's cloned asset dies with its scene; there is nothing left to restore on it.
    private static bool IsAssetDestroyed(InputActionMap map)
    {
        InputActionAsset __asset = map.asset;
        return !ReferenceEquals(__asset, null) && __asset == null;
    }
}
