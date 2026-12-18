using System;
using UnityEngine;

/// <summary>
/// Turns the mech's thruster effects on while it flies (jetpack) and off when it stops. The effects are children of
/// the foot bones, so they follow and turn with the feet by themselves. Turning off only stops emission: flames and
/// smoke already out finish their lives instead of vanishing.
/// </summary>
public class MechThrusterEffects : MonoBehaviour
{
    [SerializeField] private MechPositionAndVelocity _mechPositionAndVelocity;
    [Tooltip("Thruster effects (e.g. one under each foot). Child particle systems play and stop with them.")]
    [SerializeField] private ParticleSystem[] _thrusterEffects = Array.Empty<ParticleSystem>();

    private bool _isFiring;

    private void Awake()
    {
        SetFiring(false, true);
    }

    private void Update()
    {
        bool __flying = _mechPositionAndVelocity != null && _mechPositionAndVelocity.isFlying;
        SetFiring(__flying, false);
    }

    private void SetFiring(bool __firing, bool __force)
    {
        if (__firing == _isFiring && !__force)
        {
            return;
        }
        _isFiring = __firing;

        foreach (ParticleSystem __effect in _thrusterEffects)
        {
            if (__effect == null)
            {
                continue;
            }
            if (__firing)
            {
                __effect.Play(true);
            }
            else
            {
                __effect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
