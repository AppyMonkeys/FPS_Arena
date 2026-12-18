using KinematicCharacterController;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the mech thruster effect (Assets/MechRefactor/Prefabs/Effects/MechThrusterFX.prefab: a hot flame core,
/// an outer flame and light smoke, few particles) and adds one under each foot of Mech.prefab, driven by
/// <see cref="MechThrusterEffects"/>; each sits under its foot bone and turns with it. Particle materials are copies of VoxelArsenal ones, re-pointed at the
/// VoxelArsenal glow texture (the originals lost their texture references on import).
/// Safe to run again: it rebuilds the effect and replaces the thrusters it added before.
/// Sized for the ~20 m mech; scale the MechThrusterFX prefab's root to resize.
/// </summary>
public static class MechThrusterFXBuilder
{
    private const string Folder = "Assets/MechRefactor/Prefabs/Effects";
    private const string AssetFolder = Folder + "/ThrusterAssets";
    private const string EffectPath = Folder + "/MechThrusterFX.prefab";
    private const string MechPrefabPath = "Assets/MechRefactor/Prefabs/Mech.prefab";
    private const string MechDataPath = "Assets/MechRefactor/Scripts/MechPositionAndVelocity.asset";
    private const string VoxelRoot = "Assets/MechRefactor/VoxelArsenal";

    private static readonly string[] FootBones = { "mixamorig:LeftFoot", "mixamorig:RightFoot" };

    [MenuItem("Tools/Mech Refactor/Add Thruster FX To Mech")]
    public static void Build()
    {
        EnsureFolder(AssetFolder);
        Material __flame = SaveParticleMaterial("Thruster_Flame", "Materials/Solids/Additive/VoxelAdditiveGlow.mat");
        Material __smoke = SaveParticleMaterial("Thruster_Smoke", "Materials/Solids/Alpha Blend/VoxelSmoke_Glow.mat");
        GameObject __effectPrefab = BuildEffectPrefab(__flame, __smoke);
        AddToMech(__effectPrefab);
    }

    #region Effect

    private static GameObject BuildEffectPrefab(Material __flameMaterial, Material __smokeMaterial)
    {
        // Every part emits along +Z; MechThrusterEffects points +Z straight down.
        GameObject __root = new GameObject("MechThrusterFX");
        try
        {
            // Core: short, white-hot, narrow jet.
            ParticleSystem __core = __root.AddComponent<ParticleSystem>();
            SetupFlame(__core, __flameMaterial, 30f, new Vector2(0.1f, 0.16f), new Vector2(16f, 20f), 4f, 0.25f,
                1.4f, new Color(1f, 0.95f, 0.8f), new Color(1f, 0.6f, 0.15f), 0.08f);

            // Outer flame: wider, longer, orange to red.
            GameObject __outerObject = NewChild(__root.transform, "OuterFlame");
            SetupFlame(__outerObject.AddComponent<ParticleSystem>(), __flameMaterial, 20f, new Vector2(0.18f, 0.28f),
                new Vector2(11f, 15f), 10f, 0.4f, 2.2f, new Color(1f, 0.55f, 0.1f), new Color(0.9f, 0.15f, 0.02f), 0.06f);

            // Smoke: a few soft grey puffs left behind in the world, growing and fading.
            GameObject __smokeObject = NewChild(__root.transform, "Smoke");
            ParticleSystem __smoke = __smokeObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule __main = __smoke.main;
            __main.loop = true;
            __main.playOnAwake = false;
            __main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.6f);
            __main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
            __main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
            __main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            __main.startColor = new Color(0.55f, 0.55f, 0.55f, 0.35f);
            __main.gravityModifier = -0.03f; // drifts up a little once it has slowed down
            __main.simulationSpace = ParticleSystemSimulationSpace.World;
            __main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            __main.maxParticles = 14;

            ParticleSystem.EmissionModule __emission = __smoke.emission;
            __emission.rateOverTime = 6f;

            SetCone(__smoke, 20f, 0.4f);

            ParticleSystem.LimitVelocityOverLifetimeModule __drag = __smoke.limitVelocityOverLifetime;
            __drag.enabled = true;
            __drag.limit = 0f;
            __drag.dampen = 0.08f; // slows the puffs so they hang behind the mech

            ParticleSystem.SizeOverLifetimeModule __size = __smoke.sizeOverLifetime;
            __size.enabled = true;
            __size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 2.5f));

            ParticleSystem.RotationOverLifetimeModule __spin = __smoke.rotationOverLifetime;
            __spin.enabled = true;
            __spin.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

            SetFade(__smoke, Color.white, Color.white, 0.15f);
            SetRenderer(__smokeObject, __smokeMaterial, ParticleSystemRenderMode.Billboard);

            return PrefabUtility.SaveAsPrefabAsset(__root, EffectPath);
        }
        finally
        {
            Object.DestroyImmediate(__root);
        }
    }

    private static void SetupFlame(ParticleSystem __system, Material __material, float __rate, Vector2 __lifetime,
        Vector2 __speed, float __coneAngle, float __radius, float __startSize, Color __hot, Color __cool,
        float __stretch)
    {
        ParticleSystem.MainModule __main = __system.main;
        __main.loop = true;
        __main.playOnAwake = false;
        __main.startLifetime = new ParticleSystem.MinMaxCurve(__lifetime.x, __lifetime.y);
        __main.startSpeed = new ParticleSystem.MinMaxCurve(__speed.x, __speed.y);
        __main.startSize = new ParticleSystem.MinMaxCurve(__startSize * 0.8f, __startSize);
        __main.startColor = Color.white;
        // Local: the flame stays attached to the foot as the mech moves instead of trailing behind.
        __main.simulationSpace = ParticleSystemSimulationSpace.Local;
        __main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        __main.maxParticles = 16;

        ParticleSystem.EmissionModule __emission = __system.emission;
        __emission.rateOverTime = __rate;

        SetCone(__system, __coneAngle, __radius);

        ParticleSystem.SizeOverLifetimeModule __size = __system.sizeOverLifetime;
        __size.enabled = true;
        __size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.25f));

        SetFade(__system, __hot, __cool, 0.05f);
        ParticleSystemRenderer __renderer = SetRenderer(__system.gameObject, __material, ParticleSystemRenderMode.Stretch);
        __renderer.velocityScale = __stretch;
        __renderer.lengthScale = 1f;
    }

    #endregion

    #region Mech

    private static void AddToMech(GameObject __effectPrefab)
    {
        GameObject __mech = PrefabUtility.LoadPrefabContents(MechPrefabPath);
        try
        {
            // Only for the starting placement: which way is down, and where the ground is in the default pose.
            KinematicCharacterMotor __motor = __mech.GetComponentInChildren<KinematicCharacterMotor>(true);
            Transform __upReference = __motor != null ? __motor.transform : __mech.transform;

            MechThrusterEffects __effects = __mech.GetComponent<MechThrusterEffects>();
            if (__effects == null)
            {
                __effects = __mech.AddComponent<MechThrusterEffects>();
            }

            // Remove thrusters from an earlier run.
            foreach (Transform __child in __mech.GetComponentsInChildren<Transform>(true))
            {
                if (__child != null && __child.name.StartsWith("ThrusterFX_"))
                {
                    Object.DestroyImmediate(__child.gameObject);
                }
            }

            SerializedObject __serialized = new SerializedObject(__effects);
            __serialized.FindProperty("_mechPositionAndVelocity").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<MechPositionAndVelocity>(MechDataPath);
            SerializedProperty __list = __serialized.FindProperty("_thrusterEffects");
            __list.arraySize = 0;

            foreach (string __boneName in FootBones)
            {
                Transform __foot = FindDeep(__mech.transform, __boneName);
                if (__foot == null)
                {
                    Debug.LogWarning($"Mech thrusters: bone '{__boneName}' not found in {MechPrefabPath}; skipped.");
                    continue;
                }

                // A child of the foot bone, so it follows and turns with the foot.
                GameObject __instance = (GameObject)PrefabUtility.InstantiatePrefab(__effectPrefab, __foot);
                __instance.name = "ThrusterFX_" + (__boneName.Contains("Left") ? "L" : "R");

                // Starting placement, from the prefab's default pose (standing on the ground): at the sole, straight
                // below the ankle, pointing down. Stored relative to the foot; adjust it on the object if needed.
                float __soleOffset = Mathf.Max(0f, Vector3.Dot(__foot.position - __upReference.position, __upReference.up));
                __instance.transform.SetPositionAndRotation(__foot.position - __upReference.up * __soleOffset,
                    Quaternion.LookRotation(-__upReference.up, __upReference.forward));
                // Undo any scale on the bones (FBX unit conversion), so the effect keeps its authored size.
                Vector3 __boneScale = __foot.lossyScale;
                __instance.transform.localScale = new Vector3(1f / __boneScale.x, 1f / __boneScale.y, 1f / __boneScale.z);

                int __index = __list.arraySize;
                __list.arraySize++;
                __list.GetArrayElementAtIndex(__index).objectReferenceValue = __instance.GetComponent<ParticleSystem>();
                Debug.Log($"Mech thrusters: {__instance.name} under {__boneName}, {__soleOffset:0.00} m below it.");
            }
            __serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(__mech, MechPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(__mech);
        }
        Debug.Log($"Mech thruster FX added to {MechPrefabPath}");
    }

    private static Transform FindDeep(Transform __parent, string __name)
    {
        foreach (Transform __child in __parent.GetComponentsInChildren<Transform>(true))
        {
            if (__child.name == __name)
            {
                return __child;
            }
        }
        return null;
    }

    #endregion

    #region Helpers

    private static GameObject NewChild(Transform __parent, string __name)
    {
        GameObject __child = new GameObject(__name);
        __child.transform.SetParent(__parent, false);
        return __child;
    }

    private static void SetCone(ParticleSystem __system, float __angle, float __radius)
    {
        ParticleSystem.ShapeModule __shape = __system.shape;
        __shape.enabled = true;
        __shape.shapeType = ParticleSystemShapeType.Cone;
        __shape.angle = __angle;
        __shape.radius = __radius;
        __shape.radiusThickness = 1f;
        __shape.arc = 360f;
        __shape.rotation = Vector3.zero; // cone along +Z
    }

    /// <summary>Colour from hot to cool over the life, fading in quickly and out to nothing.</summary>
    private static void SetFade(ParticleSystem __system, Color __start, Color __end, float __fadeIn)
    {
        ParticleSystem.ColorOverLifetimeModule __color = __system.colorOverLifetime;
        __color.enabled = true;
        Gradient __gradient = new Gradient();
        __gradient.SetKeys(
            new[] { new GradientColorKey(__start, 0f), new GradientColorKey(__end, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, __fadeIn), new GradientAlphaKey(0f, 1f) });
        __color.color = new ParticleSystem.MinMaxGradient(__gradient);
    }

    private static ParticleSystemRenderer SetRenderer(GameObject __object, Material __material, ParticleSystemRenderMode __mode)
    {
        ParticleSystemRenderer __renderer = __object.GetComponent<ParticleSystemRenderer>();
        __renderer.renderMode = __mode;
        __renderer.sharedMaterial = __material;
        __renderer.shadowCastingMode = ShadowCastingMode.Off;
        __renderer.receiveShadows = false;
        return __renderer;
    }

    /// <summary>Copies a VoxelArsenal material (keeping its blend setup) and points it at VoxelGlow.png.</summary>
    private static Material SaveParticleMaterial(string __name, string __sourceMaterial)
    {
        string __path = $"{AssetFolder}/{__name}.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(__path) == null &&
            !AssetDatabase.CopyAsset($"{VoxelRoot}/{__sourceMaterial}", __path))
        {
            AssetDatabase.CreateAsset(new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended")), __path);
            Debug.LogWarning($"Couldn't copy {VoxelRoot}/{__sourceMaterial}; made {__path} from a built-in shader.");
        }
        Material __material = AssetDatabase.LoadAssetAtPath<Material>(__path);
        __material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{VoxelRoot}/Textures/VoxelGlow.png"));
        EditorUtility.SetDirty(__material);
        return __material;
    }

    private static void EnsureFolder(string __path)
    {
        if (AssetDatabase.IsValidFolder(__path))
        {
            return;
        }
        string __parent = System.IO.Path.GetDirectoryName(__path).Replace('\\', '/');
        EnsureFolder(__parent);
        AssetDatabase.CreateFolder(__parent, System.IO.Path.GetFileName(__path));
    }

    #endregion
}
