using UnityEngine;

/// <summary>
/// Feeds a particle system's world-to-object matrix to its depth-decal shader, every frame.
/// <para>
/// Particle renderers are batched, so the shader cannot rely on the usual per-object matrix to project
/// the decal into the particle system's space. It is passed in explicitly through a property block
/// instead, which leaves the shared material untouched.
/// </para>
/// </summary>
public class DepthDecalParticleSystem : MonoBehaviour
{
    private ParticleSystemRenderer __psRenderer;
    private MaterialPropertyBlock __mpb;

    void Awake()
    {
        __psRenderer = GetComponent<ParticleSystemRenderer>();
        __mpb = new MaterialPropertyBlock();
    }

    // LateUpdate, so the matrix reflects wherever the system ended up after everything moved this frame —
    // a moving platform it is parented to included, since the character system moves those at -100.
    void LateUpdate()
    {
        __psRenderer.GetPropertyBlock(__mpb);

        // Built from this object's own scale only, not worldToLocalMatrix, which carries every parent's
        // scale too. The particles use Local scaling and ignore parent scale, so the projection has to
        // as well, or a decal parented to a scaled platform would be squashed by its scale. Identical to
        // worldToLocalMatrix for a system under an unscaled parent, like a pool's holder.
        Matrix4x4 worldToObject = Matrix4x4.TRS(transform.position, transform.rotation, transform.localScale).inverse;
        __mpb.SetMatrix("_PSWorldToObject", worldToObject);
        __psRenderer.SetPropertyBlock(__mpb);
    }
}
