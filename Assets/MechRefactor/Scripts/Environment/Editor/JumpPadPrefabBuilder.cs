using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Refactor.EditorTools
{
    /// <summary>
    /// Builds Assets/MechRefactor/Prefabs/Environment/JumpPad.prefab: a 1 x 0.1 x 1 m grey base with a light blue
    /// 0.4 m radius disc on top, a looping glow (rising, fading light blue tubes plus sparks) and a launch burst that
    /// the <see cref="JumpPad"/> plays on every launch.
    /// The particle materials are copies of VoxelArsenal ones, re-pointed at the VoxelArsenal textures (the originals
    /// lost their texture references on import). Running it again rebuilds everything in place.
    /// </summary>
    public static class JumpPadPrefabBuilder
    {
        private const string Folder = "Assets/MechRefactor/Prefabs/Environment";
        private const string AssetFolder = Folder + "/JumpPadAssets";
        private const string PrefabPath = Folder + "/JumpPad.prefab";
        private const string VoxelRoot = "Assets/MechRefactor/VoxelArsenal";
        private const string PlayerPrefabPath = "Assets/MechRefactor/Player/Prefabs/Player.prefab";

        private const float BaseHeight = 0.1f;
        private const float DiscRadius = 0.4f;
        private const float DiscHeight = 0.05f;
        private const float PadTop = BaseHeight + DiscHeight;
        // Glow tubes sit just outside the disc so they don't flicker against its sides.
        private const float GlowDiameter = DiscRadius * 2f + 0.02f;

        private static readonly Color Grey = new Color(0.42f, 0.43f, 0.45f);
        private static readonly Color LightBlue = new Color(0.55f, 0.82f, 1f);

        [MenuItem("Tools/Mech Refactor/Build Jump Pad Prefab")]
        public static void Build()
        {
            EnsureFolder(Folder);
            EnsureFolder(AssetFolder);

            Material __baseMaterial = SaveSolidMaterial("JumpPad_Base", Grey, Color.black);
            Material __discMaterial = SaveSolidMaterial("JumpPad_Disc", LightBlue, LightBlue * 0.35f);
            Material __glowMaterial = SaveParticleMaterial("JumpPad_GlowFX",
                "Materials/Gradients/Additive/VoxelVerticalGlowAdditive.mat", "Textures/VoxelVerticalGlow.png");
            Material __sparkMaterial = SaveParticleMaterial("JumpPad_SparkFX",
                "Materials/Solids/Additive/VoxelAdditiveGlow.mat", "Textures/VoxelGlow.png");
            Mesh __tube = SaveTubeMesh();

            GameObject __root = new GameObject("JumpPad");
            try
            {
                BuildBody(__root.transform, __baseMaterial, __discMaterial);
                BuildIdleGlow(__root.transform, __tube, __glowMaterial, __sparkMaterial);
                ParticleSystem __launchEffect = BuildLaunchEffect(__root.transform, __tube, __glowMaterial, __sparkMaterial);
                AddJumpPad(__root, __launchEffect);

                GameObject __prefab = PrefabUtility.SaveAsPrefabAsset(__root, PrefabPath);
                Selection.activeObject = __prefab;
                EditorGUIUtility.PingObject(__prefab);
                Debug.Log($"Jump pad prefab built at {PrefabPath}");
            }
            finally
            {
                Object.DestroyImmediate(__root);
            }
        }

        #region Body

        private static void BuildBody(Transform __root, Material __baseMaterial, Material __discMaterial)
        {
            // Trigger first, so JumpPad.Reset (run when the component is added) sees it and doesn't add another.
            // From the base's top (0.1 m) to 0.5 m: covers anyone standing on the base or the disc.
            BoxCollider __trigger = __root.gameObject.AddComponent<BoxCollider>();
            __trigger.isTrigger = true;
            __trigger.center = new Vector3(0f, 0.3f, 0f);
            __trigger.size = new Vector3(1f, 0.4f, 1f);

            GameObject __base = GameObject.CreatePrimitive(PrimitiveType.Cube);
            __base.name = "Base";
            __base.transform.SetParent(__root, false);
            __base.transform.localPosition = new Vector3(0f, BaseHeight * 0.5f, 0f);
            __base.transform.localScale = new Vector3(1f, BaseHeight, 1f);
            __base.GetComponent<MeshRenderer>().sharedMaterial = __baseMaterial;

            GameObject __disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            __disc.name = "Disc";
            __disc.transform.SetParent(__root, false);
            __disc.transform.localPosition = new Vector3(0f, BaseHeight + DiscHeight * 0.5f, 0f);
            // The built-in cylinder is 1 m wide and 2 m tall.
            __disc.transform.localScale = new Vector3(DiscRadius * 2f, DiscHeight * 0.5f, DiscRadius * 2f);
            __disc.GetComponent<MeshRenderer>().sharedMaterial = __discMaterial;
            // Its capsule collider would be a 0.8 m ball; a convex mesh collider matches the disc's shape.
            Object.DestroyImmediate(__disc.GetComponent<CapsuleCollider>());
            MeshCollider __discCollider = __disc.AddComponent<MeshCollider>();
            __discCollider.convex = true;
        }

        private static void AddJumpPad(GameObject __root, ParticleSystem __launchEffect)
        {
            JumpPad __pad = __root.AddComponent<JumpPad>();
            SerializedObject __serialized = new SerializedObject(__pad);
            __serialized.FindProperty("_launchEffect").objectReferenceValue = __launchEffect;

            // Let the trajectory gizmo use the real player's gravity, fall multiplier and drag.
            GameObject __player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            PlayerCharacterController __character =
                __player != null ? __player.GetComponentInChildren<PlayerCharacterController>(true) : null;
            if (__character != null)
            {
                __serialized.FindProperty("_previewCharacter").objectReferenceValue = __character;
            }
            __serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        #region Idle glow

        private static void BuildIdleGlow(Transform __root, Mesh __tube, Material __glowMaterial, Material __sparkMaterial)
        {
            // Tubes that rise out of the disc and fade towards the top. The texture is bright at the bottom and
            // transparent at the top, so each tube already fades upwards; over its life it also stretches up and
            // fades in then out, and overlapping tubes give a steady, gently pulsing column.
            GameObject __glowObject = NewChild(__root, "GlowFX", new Vector3(0f, PadTop, 0f));
            ParticleSystem __glow = __glowObject.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule __main = __glow.main;
            __main.duration = 1.6f;
            __main.loop = true;
            __main.prewarm = true;
            __main.playOnAwake = true;
            __main.startLifetime = 1.6f;
            __main.startSpeed = 0f;
            __main.startSize3D = true;
            __main.startSizeX = GlowDiameter;
            __main.startSizeY = 1.3f; // full height of the glow, in metres
            __main.startSizeZ = GlowDiameter;
            __main.startColor = new Color(LightBlue.r, LightBlue.g, LightBlue.b, 0.8f);
            __main.simulationSpace = ParticleSystemSimulationSpace.Local;
            __main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            __main.maxParticles = 8;

            ParticleSystem.EmissionModule __emission = __glow.emission;
            __emission.rateOverTime = 1.5f;

            ParticleSystem.ShapeModule __shape = __glow.shape;
            __shape.enabled = false; // every tube starts on the disc

            ParticleSystem.SizeOverLifetimeModule __size = __glow.sizeOverLifetime;
            __size.enabled = true;
            __size.separateAxes = true;
            __size.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 1.1f));
            __size.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1f));
            __size.z = __size.x;

            SetFade(__glow, 0.3f);
            SetMeshRenderer(__glowObject, __tube, __glowMaterial);

            // Small sparks drifting up inside the column.
            GameObject __sparkObject = NewChild(__glowObject.transform, "Sparks", Vector3.zero);
            ParticleSystem __sparks = __sparkObject.AddComponent<ParticleSystem>();

            __main = __sparks.main;
            __main.duration = 1f;
            __main.loop = true;
            __main.prewarm = true;
            __main.playOnAwake = true;
            __main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            __main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            __main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            __main.startColor = new ParticleSystem.MinMaxGradient(LightBlue, Color.white);
            __main.simulationSpace = ParticleSystemSimulationSpace.World;
            __main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            __main.maxParticles = 40;

            __emission = __sparks.emission;
            __emission.rateOverTime = 14f;

            SetUpwardCone(__sparks, 0f, DiscRadius * 0.85f);
            SetFade(__sparks, 0.2f);
            SetBillboardRenderer(__sparkObject, __sparkMaterial, ParticleSystemRenderMode.Billboard);
        }

        #endregion

        #region Launch burst

        private static ParticleSystem BuildLaunchEffect(Transform __root, Mesh __tube, Material __glowMaterial,
            Material __sparkMaterial)
        {
            // Parent: a burst of stretched sparks shooting up. Its children (a flash and a shockwave) play with it.
            GameObject __burstObject = NewChild(__root, "LaunchFX", new Vector3(0f, PadTop, 0f));
            ParticleSystem __burst = __burstObject.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule __main = __burst.main;
            __main.duration = 0.8f;
            __main.loop = false;
            __main.playOnAwake = false;
            __main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            __main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 14f);
            __main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            __main.startColor = new ParticleSystem.MinMaxGradient(LightBlue, Color.white);
            __main.gravityModifier = 0.6f;
            __main.simulationSpace = ParticleSystemSimulationSpace.World;
            __main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            __main.maxParticles = 60;

            ParticleSystem.EmissionModule __emission = __burst.emission;
            __emission.rateOverTime = 0f;
            __emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });

            SetUpwardCone(__burst, 18f, DiscRadius * 0.75f);
            SetFade(__burst, 0.05f);

            ParticleSystem.SizeOverLifetimeModule __size = __burst.sizeOverLifetime;
            __size.enabled = true;
            __size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            ParticleSystemRenderer __burstRenderer = SetBillboardRenderer(__burstObject, __sparkMaterial,
                ParticleSystemRenderMode.Stretch);
            __burstRenderer.velocityScale = 0.03f;
            __burstRenderer.lengthScale = 1f;

            // Flash: one glow tube that shoots up to several metres and fades out.
            GameObject __flashObject = NewChild(__burstObject.transform, "Flash", Vector3.zero);
            ParticleSystem __flash = __flashObject.AddComponent<ParticleSystem>();
            __main = __flash.main;
            __main.duration = 0.4f;
            __main.loop = false;
            __main.playOnAwake = false;
            __main.startLifetime = 0.4f;
            __main.startSpeed = 0f;
            __main.startSize3D = true;
            __main.startSizeX = GlowDiameter;
            __main.startSizeY = 1f;
            __main.startSizeZ = GlowDiameter;
            __main.startColor = Color.white;
            __main.simulationSpace = ParticleSystemSimulationSpace.Local;
            __main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            __main.maxParticles = 2;

            __emission = __flash.emission;
            __emission.rateOverTime = 0f;
            __emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

            ParticleSystem.ShapeModule __shape = __flash.shape;
            __shape.enabled = false;

            __size = __flash.sizeOverLifetime;
            __size.enabled = true;
            __size.separateAxes = true;
            __size.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 1.35f));
            __size.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f, 0f, 20f),
                new Keyframe(1f, 4f, 0f, 0f)));
            __size.z = __size.x;

            SetFade(__flash, 0.02f);
            SetMeshRenderer(__flashObject, __tube, __glowMaterial);

            // Shockwave: a flat glow lying on the pad that spreads out and fades.
            GameObject __waveObject = NewChild(__burstObject.transform, "Shockwave", new Vector3(0f, 0.02f, 0f));
            ParticleSystem __wave = __waveObject.AddComponent<ParticleSystem>();
            __main = __wave.main;
            __main.duration = 0.4f;
            __main.loop = false;
            __main.playOnAwake = false;
            __main.startLifetime = 0.35f;
            __main.startSpeed = 0f;
            __main.startSize = 1f;
            __main.startColor = LightBlue;
            __main.simulationSpace = ParticleSystemSimulationSpace.Local;
            __main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            __main.maxParticles = 2;

            __emission = __wave.emission;
            __emission.rateOverTime = 0f;
            __emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

            __shape = __wave.shape;
            __shape.enabled = false;

            __size = __wave.sizeOverLifetime;
            __size.enabled = true;
            __size.size = new ParticleSystem.MinMaxCurve(4f, AnimationCurve.EaseInOut(0f, 0.25f, 1f, 1f));

            SetFade(__wave, 0.02f);
            SetBillboardRenderer(__waveObject, __sparkMaterial, ParticleSystemRenderMode.HorizontalBillboard);

            return __burst;
        }

        #endregion

        #region Particle helpers

        private static GameObject NewChild(Transform __parent, string __name, Vector3 __localPosition)
        {
            GameObject __child = new GameObject(__name);
            __child.transform.SetParent(__parent, false);
            __child.transform.localPosition = __localPosition;
            return __child;
        }

        /// <summary>Emits from a disc of <paramref name="__radius"/> straight up (spread by <paramref name="__angle"/>).</summary>
        private static void SetUpwardCone(ParticleSystem __system, float __angle, float __radius)
        {
            ParticleSystem.ShapeModule __shape = __system.shape;
            __shape.enabled = true;
            __shape.shapeType = ParticleSystemShapeType.Cone;
            __shape.angle = __angle;
            __shape.radius = __radius;
            __shape.radiusThickness = 1f;
            __shape.arc = 360f;
            __shape.rotation = new Vector3(-90f, 0f, 0f); // the cone points along +Z; turn it to point up
        }

        /// <summary>Fades in over the first <paramref name="__fadeIn"/> of the life and out to nothing at the end.</summary>
        private static void SetFade(ParticleSystem __system, float __fadeIn)
        {
            ParticleSystem.ColorOverLifetimeModule __color = __system.colorOverLifetime;
            __color.enabled = true;
            Gradient __gradient = new Gradient();
            __gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, Mathf.Max(0.01f, __fadeIn)), new GradientAlphaKey(0f, 1f) });
            __color.color = new ParticleSystem.MinMaxGradient(__gradient);
        }

        private static void SetMeshRenderer(GameObject __object, Mesh __mesh, Material __material)
        {
            ParticleSystemRenderer __renderer = __object.GetComponent<ParticleSystemRenderer>();
            __renderer.renderMode = ParticleSystemRenderMode.Mesh;
            __renderer.mesh = __mesh;
            __renderer.alignment = ParticleSystemRenderSpace.Local; // keep the tubes upright with the pad
            __renderer.sharedMaterial = __material;
            __renderer.shadowCastingMode = ShadowCastingMode.Off;
            __renderer.receiveShadows = false;
        }

        private static ParticleSystemRenderer SetBillboardRenderer(GameObject __object, Material __material,
            ParticleSystemRenderMode __mode)
        {
            ParticleSystemRenderer __renderer = __object.GetComponent<ParticleSystemRenderer>();
            __renderer.renderMode = __mode;
            __renderer.sharedMaterial = __material;
            __renderer.shadowCastingMode = ShadowCastingMode.Off;
            __renderer.receiveShadows = false;
            return __renderer;
        }

        #endregion

        #region Assets

        private static Material SaveSolidMaterial(string __name, Color __color, Color __emission)
        {
            string __path = $"{AssetFolder}/{__name}.mat";
            Material __material = AssetDatabase.LoadAssetAtPath<Material>(__path);
            if (__material == null)
            {
                __material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(__material, __path);
            }

            __material.color = __color;
            __material.SetFloat("_Glossiness", 0.35f);
            if (__emission.maxColorComponent > 0f)
            {
                __material.EnableKeyword("_EMISSION");
                __material.SetColor("_EmissionColor", __emission);
                __material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                __material.DisableKeyword("_EMISSION");
                __material.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(__material);
            return __material;
        }

        /// <summary>
        /// Copies a VoxelArsenal particle material (keeping its additive, double-sided setup) and points the copy at
        /// the VoxelArsenal texture its original has lost.
        /// </summary>
        private static Material SaveParticleMaterial(string __name, string __sourceMaterial, string __texture)
        {
            string __path = $"{AssetFolder}/{__name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(__path) == null &&
                !AssetDatabase.CopyAsset($"{VoxelRoot}/{__sourceMaterial}", __path))
            {
                // The VoxelArsenal material is gone: build an equivalent additive particle material instead.
                Material __fallback = new Material(Shader.Find("Legacy Shaders/Particles/Additive"));
                AssetDatabase.CreateAsset(__fallback, __path);
                Debug.LogWarning($"Couldn't copy {VoxelRoot}/{__sourceMaterial}; made {__path} from a built-in shader.");
            }

            Material __material = AssetDatabase.LoadAssetAtPath<Material>(__path);
            Texture2D __mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{VoxelRoot}/{__texture}");
            if (__mainTexture == null)
            {
                Debug.LogWarning($"Texture {VoxelRoot}/{__texture} not found; {__name} will be untextured.");
            }
            __material.SetTexture("_MainTex", __mainTexture);
            __material.SetColor("_Color", Color.white);
            if (__material.HasProperty("_TintColor"))
            {
                __material.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            }
            EditorUtility.SetDirty(__material);
            return __material;
        }

        /// <summary>
        /// An open tube (no caps), 1 m wide and 1 m tall, standing on its base. V runs from 0 at the bottom to 1 at
        /// the top, so a vertical-gradient texture fades the tube upwards.
        /// </summary>
        private static Mesh SaveTubeMesh()
        {
            const int Segments = 32;
            string __path = $"{AssetFolder}/JumpPad_GlowTube.asset";
            Mesh __mesh = AssetDatabase.LoadAssetAtPath<Mesh>(__path);
            bool __isNew = __mesh == null;
            if (__isNew)
            {
                __mesh = new Mesh();
            }
            __mesh.Clear();
            __mesh.name = "JumpPad_GlowTube";

            Vector3[] __vertices = new Vector3[(Segments + 1) * 2];
            Vector3[] __normals = new Vector3[__vertices.Length];
            Vector2[] __uvs = new Vector2[__vertices.Length];
            for (int i = 0; i <= Segments; i++)
            {
                float __u = i / (float)Segments;
                float __angle = __u * Mathf.PI * 2f;
                Vector3 __out = new Vector3(Mathf.Cos(__angle), 0f, Mathf.Sin(__angle));
                __vertices[i * 2] = __out * 0.5f;
                __vertices[i * 2 + 1] = __out * 0.5f + Vector3.up;
                __normals[i * 2] = __out;
                __normals[i * 2 + 1] = __out;
                __uvs[i * 2] = new Vector2(__u, 0f);
                __uvs[i * 2 + 1] = new Vector2(__u, 1f);
            }

            int[] __triangles = new int[Segments * 6];
            for (int i = 0; i < Segments; i++)
            {
                int __b = i * 2;
                int __t = i * 6;
                __triangles[__t] = __b;
                __triangles[__t + 1] = __b + 1;
                __triangles[__t + 2] = __b + 2;
                __triangles[__t + 3] = __b + 2;
                __triangles[__t + 4] = __b + 1;
                __triangles[__t + 5] = __b + 3;
            }

            __mesh.vertices = __vertices;
            __mesh.normals = __normals;
            __mesh.uv = __uvs;
            __mesh.triangles = __triangles;
            __mesh.RecalculateBounds();

            if (__isNew)
            {
                AssetDatabase.CreateAsset(__mesh, __path);
            }
            else
            {
                EditorUtility.SetDirty(__mesh);
            }
            return __mesh;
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
}
