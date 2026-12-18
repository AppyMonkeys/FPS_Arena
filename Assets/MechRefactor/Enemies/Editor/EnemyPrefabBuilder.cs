using System.Collections.Generic;
using System.Linq;
using Pathfinding;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Refactor.Enemies.Editor
{
    /// <summary>
    /// Builds Enemy_Refactored: a copy of Assets/Prefabs/Enemy.prefab (the SWAT model, its animator and animations,
    /// health bars and minimap icon) whose behaviour scripts are replaced by the self-contained Enemy* components.
    /// The nested model prefab is unpacked so the copy stands on its own. The old scripts' tuned values (speeds,
    /// sight, weapon, health, ...) are carried over before they are removed. The original prefabs are not touched.
    /// Running it again updates the existing copy in place, so scene instances keep working.
    /// </summary>
    public static class EnemyPrefabBuilder
    {
        private const string SourcePath = "Assets/Prefabs/Enemy.prefab";
        private const string TargetFolder = "Assets/MechRefactor/Enemies/Prefabs";
        public const string TargetPath = TargetFolder + "/Enemy_Refactored.prefab";

        private const int PlayerLayer = 8;
        private const int EnvironmentLayers = (1 << 0) | (1 << 3) | (1 << 7); // Default, Wall, Ground

        // Old behaviour scripts, removed by name so this file doesn't depend on them.
        private static readonly string[] OldScripts =
        {
            "AiAgent", "AiSensor", "Shooter", "WeaponIK", "TrainingTarget", "EnemyDrop", "AIDestinationSetter",
            "aiFollow", "raycaster", "LookAt", "CompassElement",
        };

        [MenuItem("Tools/Mech Refactor/Build Refactored Enemy")]
        private static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(TargetPath) == null)
            {
                EnsureFolder(TargetFolder);
                if (!AssetDatabase.CopyAsset(SourcePath, TargetPath))
                {
                    Debug.LogError($"Enemy builder: could not copy {SourcePath}.");
                    return;
                }
            }

            GameObject __root = PrefabUtility.LoadPrefabContents(TargetPath);
            try
            {
                Configure(__root);
                PrefabUtility.SaveAsPrefabAsset(__root, TargetPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(__root);
            }

            Debug.Log($"Enemy builder: saved {TargetPath}.", AssetDatabase.LoadAssetAtPath<GameObject>(TargetPath));
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(TargetPath));
        }

        private static void Configure(GameObject __root)
        {
            // The copy should not change when the model prefab it was built from changes: unpack nested prefabs
            // (model files, e.g. FBX, stay linked).
            UnpackNestedPrefabs(__root);

            AIPath __ai = __root.GetComponentInChildren<AIPath>(true);
            if (__ai == null)
            {
                throw new System.InvalidOperationException("Enemy builder: no AIPath found in the enemy.");
            }
            GameObject __agent = __ai.gameObject;
            // The character's own Animator (the gun may have one too).
            Animator __animator = __agent.GetComponent<Animator>();
            if (__animator == null)
            {
                __animator = __root.GetComponentInChildren<Animator>(true);
            }
            if (__animator != null)
            {
                __animator.applyRootMotion = false; // A* moves the enemy
                // The old controller's clips are for the Lev01 robot's skeleton; use clips from this model instead.
                RuntimeAnimatorController __animatorController = EnemyAnimatorBuilder.Build();
                if (__animatorController != null)
                {
                    __animator.runtimeAnimatorController = __animatorController;
                }
            }

            // 1. Read the old components' values (only present on the first run).
            OldValues __old = ReadOldValues(__root);

            // 2. Remove the old behaviour, the duplicate Seeker and the patrol helper object.
            RemoveOldScripts(__root);
            Seeker[] __seekers = __agent.GetComponents<Seeker>();
            for (int i = 1; i < __seekers.Length; i++)
            {
                Object.DestroyImmediate(__seekers[i], true);
            }
            Transform __patrolHelper = __root.transform.Find("Transform for patrol");
            if (__patrolHelper != null)
            {
                Object.DestroyImmediate(__patrolHelper.gameObject, true);
            }

            // 3. Add the new components (kept if they already exist).
            CharacterController __controller = __agent.GetComponent<CharacterController>();
            Transform __eye = GetOrCreateEye(__agent.transform, __controller);
            AudioSource __audio = GetOrAdd<AudioSource>(__agent);
            EnemySensor __sensor = GetOrAdd<EnemySensor>(__agent);
            EnemyShooter __shooter = GetOrAdd<EnemyShooter>(__agent);
            EnemyHealth __health = GetOrAdd<EnemyHealth>(__agent);
            // Gun aiming only if the old enemy had it (it needs a bone to turn).
            EnemyAimIK __aimIK = __old.AimBone != null || __agent.GetComponent<EnemyAimIK>() != null
                ? GetOrAdd<EnemyAimIK>(__agent)
                : null;
            EnemyBrain __brain = GetOrAdd<EnemyBrain>(__agent);

            __audio.playOnAwake = false;
            __audio.spatialBlend = 1f;
            __audio.rolloffMode = AudioRolloffMode.Linear;
            __audio.maxDistance = 120f;

            // 4. Wire and carry the values over.
            Edit(__sensor, so =>
            {
                so.FindProperty("_playerTag").stringValue = "Player";
                so.FindProperty("_playerLayers").intValue = __old.SightLayers ?? (1 << PlayerLayer);
                so.FindProperty("_occlusionLayers").intValue = __old.OcclusionLayers ?? EnvironmentLayers;
                so.FindProperty("_eye").objectReferenceValue = __eye;
                so.FindProperty("_selfRoot").objectReferenceValue = __root.transform;
                if (__old.SightDistance.HasValue) so.FindProperty("_sightDistance").floatValue = __old.SightDistance.Value;
                if (__old.ViewHalfAngle.HasValue) so.FindProperty("_viewHalfAngle").floatValue = __old.ViewHalfAngle.Value;
            });

            Edit(__shooter, so =>
            {
                Object __firePoint = __old.FirePoint != null
                    ? __old.FirePoint
                    : so.FindProperty("_firePoint").objectReferenceValue;
                if (__firePoint == null)
                {
                    __firePoint = FindByName(__root.transform, "ray_offSet", "RayOffSet");
                }
                so.FindProperty("_firePoint").objectReferenceValue = __firePoint;
                so.FindProperty("_selfRoot").objectReferenceValue = __root.transform;
                so.FindProperty("_hitLayers").intValue = (1 << PlayerLayer) | EnvironmentLayers;
                so.FindProperty("_audioSource").objectReferenceValue = __audio;
                so.FindProperty("_animator").objectReferenceValue = __animator;
                if (__old.Inaccuracy.HasValue) so.FindProperty("_inaccuracy").floatValue = __old.Inaccuracy.Value;
                if (__old.Weapon != null)
                {
                    so.FindProperty("_pelletsPerShot").intValue = __old.Weapon.Pellets;
                    so.FindProperty("_damagePerPellet").floatValue = __old.Weapon.Damage;
                    so.FindProperty("_range").floatValue = __old.Weapon.Range;
                    so.FindProperty("_muzzleEffect").objectReferenceValue = __old.Weapon.MuzzleEffect;
                    so.FindProperty("_fireSound").objectReferenceValue = __old.Weapon.FireSound;
                }
            });

            Edit(__health, so =>
            {
                if (__old.MaxHealth.HasValue) so.FindProperty("_maxHealth").floatValue = __old.MaxHealth.Value;
                if (__old.MaxShield.HasValue) so.FindProperty("_maxShield").floatValue = __old.MaxShield.Value;
                if (__old.DestroyDelay.HasValue) so.FindProperty("_destroyDelay").floatValue = __old.DestroyDelay.Value;
                if (__old.HealthSlider != null) so.FindProperty("_healthSlider").objectReferenceValue = __old.HealthSlider;
                if (__old.ShieldSlider != null) so.FindProperty("_shieldSlider").objectReferenceValue = __old.ShieldSlider;
                if (__old.FaceCamera.Count > 0) SetArray(so.FindProperty("_faceCamera"), __old.FaceCamera);
                if (__old.Drops.Count > 0) SetArray(so.FindProperty("_dropPrefabs"), __old.Drops);
                so.FindProperty("_destroyRoot").objectReferenceValue = __root;

                // Hit colliders (not the CharacterController, which keeps the body on the ground while it dies).
                List<Object> __hitColliders = __root.GetComponentsInChildren<Collider>(true)
                    .Where(c => !(c is CharacterController)).Cast<Object>().ToList();
                SetArray(so.FindProperty("_collidersToDisableOnDeath"), __hitColliders);
            });

            if (__aimIK != null) Edit(__aimIK, so =>
            {
                if (__old.AimTransform != null) so.FindProperty("_aimTransform").objectReferenceValue = __old.AimTransform;
                if (__old.AimBone != null) so.FindProperty("_bone").objectReferenceValue = __old.AimBone;
                if (__old.IKIterations.HasValue) so.FindProperty("_iterations").intValue = __old.IKIterations.Value;
                if (__old.IKAngleLimit.HasValue) so.FindProperty("_angleLimit").floatValue = __old.IKAngleLimit.Value;
                if (__old.IKDistanceLimit.HasValue) so.FindProperty("_distanceLimit").floatValue = __old.IKDistanceLimit.Value;
            });

            Edit(__brain, so =>
            {
                so.FindProperty("_sensor").objectReferenceValue = __sensor;
                so.FindProperty("_shooter").objectReferenceValue = __shooter;
                so.FindProperty("_health").objectReferenceValue = __health;
                so.FindProperty("_aimIK").objectReferenceValue = __aimIK;
                so.FindProperty("_animator").objectReferenceValue = __animator;
                if (__old.InitialState.HasValue) so.FindProperty("_initialState").enumValueIndex = __old.InitialState.Value;
                if (__old.PatrolSpeed.HasValue) so.FindProperty("_patrolSpeed").floatValue = __old.PatrolSpeed.Value;
                if (__old.ChaseSpeed.HasValue) so.FindProperty("_chaseSpeed").floatValue = __old.ChaseSpeed.Value;
                if (__old.AttackSpeed.HasValue) so.FindProperty("_attackMoveSpeed").floatValue = __old.AttackSpeed.Value;
                if (__old.StopDistance.HasValue) so.FindProperty("_attackDistance").floatValue = __old.StopDistance.Value;
            });

            // AIPath: stop where the attack starts; the brain sets speeds per state.
            __ai.endReachedDistance = __old.StopDistance ?? __ai.endReachedDistance;
            __ai.canSearch = true;
            __ai.canMove = true;
            if (__controller != null)
            {
                // AIPath's size is in world units; match the (scaled) character controller.
                Vector3 __scale = __agent.transform.lossyScale;
                __ai.radius = __controller.radius * Mathf.Max(Mathf.Abs(__scale.x), Mathf.Abs(__scale.z));
                __ai.height = __controller.height * Mathf.Abs(__scale.y);
            }
            EditorUtility.SetDirty(__ai);
        }

        #region Old values

        private class WeaponValues
        {
            public int Pellets;
            public float Damage;
            public float Range;
            public GameObject MuzzleEffect;
            public AudioClip FireSound;
        }

        private class OldValues
        {
            public int? InitialState;
            public float? PatrolSpeed, ChaseSpeed, AttackSpeed, StopDistance, Inaccuracy;
            public float? SightDistance, ViewHalfAngle;
            public int? SightLayers, OcclusionLayers;
            public Transform FirePoint;
            public WeaponValues Weapon;
            public float? MaxHealth, MaxShield, DestroyDelay;
            public Slider HealthSlider, ShieldSlider;
            public readonly List<Object> FaceCamera = new List<Object>();
            public readonly List<Object> Drops = new List<Object>();
            public Transform AimTransform, AimBone;
            public int? IKIterations;
            public float? IKAngleLimit, IKDistanceLimit;
        }

        private static OldValues ReadOldValues(GameObject __root)
        {
            OldValues __old = new OldValues();
            foreach (MonoBehaviour __behaviour in __root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (__behaviour == null)
                {
                    continue;
                }
                SerializedObject __so = new SerializedObject(__behaviour);
                switch (__behaviour.GetType().Name)
                {
                    case "AiAgent":
                        // Old enum: Idle, Patrol, Chase, Attack, AttackSurround, Dead. Fighting states start as Chase.
                        int __initial = Int(__so, "InitialStateType") ?? 1;
                        __old.InitialState = __initial == 0 ? (int)EnemyState.Idle
                            : __initial == 1 ? (int)EnemyState.Patrol
                            : (int)EnemyState.Chase;
                        __old.ChaseSpeed = Float(__so, "Speed");
                        __old.PatrolSpeed = Float(__so, "PatrolSpeed");
                        __old.AttackSpeed = Float(__so, "WalkingShootSpeed");
                        __old.StopDistance = Float(__so, "StopDistance");
                        __old.Inaccuracy = Float(__so, "Inaccuracy");
                        break;
                    case "AiSensor":
                        __old.SightDistance = Float(__so, "Distance");
                        __old.ViewHalfAngle = Float(__so, "Angle");
                        __old.SightLayers = Int(__so, "Layers");
                        __old.OcclusionLayers = Int(__so, "OcclusionLayers");
                        break;
                    case "Shooter":
                        SerializedProperty __points = __so.FindProperty("firePoint");
                        if (__points != null && __points.arraySize > 0)
                        {
                            __old.FirePoint = __points.GetArrayElementAtIndex(0).objectReferenceValue as Transform;
                        }
                        __old.Weapon = ReadWeapon(__so.FindProperty("weapon")?.objectReferenceValue);
                        break;
                    case "WeaponIK":
                        __old.AimTransform = __so.FindProperty("AimTransform")?.objectReferenceValue as Transform;
                        __old.AimBone = __so.FindProperty("Bone")?.objectReferenceValue as Transform;
                        __old.IKIterations = Int(__so, "Iterations");
                        __old.IKAngleLimit = Float(__so, "AngleLimit");
                        __old.IKDistanceLimit = Float(__so, "DistanceLimit");
                        break;
                    case "TrainingTarget":
                        __old.MaxHealth = Float(__so, "maxHealth");
                        __old.MaxShield = Float(__so, "maxShield");
                        __old.DestroyDelay = Float(__so, "timeToDie");
                        __old.HealthSlider = __so.FindProperty("healthSlider")?.objectReferenceValue as Slider;
                        __old.ShieldSlider = __so.FindProperty("shieldSlider")?.objectReferenceValue as Slider;
                        break;
                    case "EnemyDrop":
                        AddIfSet(__old.Drops, __so.FindProperty("_HealthPack")?.objectReferenceValue);
                        AddIfSet(__old.Drops, __so.FindProperty("_AmmoPack")?.objectReferenceValue);
                        break;
                    case "LookAt":
                        __old.FaceCamera.Add(__behaviour.transform);
                        break;
                }
            }
            return __old;
        }

        /// <summary>The Cowsins weapon asset's values, read by name (damage = per bullet x critical multiplier, as before).</summary>
        private static WeaponValues ReadWeapon(Object __weapon)
        {
            if (__weapon == null)
            {
                return null;
            }
            SerializedObject __so = new SerializedObject(__weapon);
            float __damage = Mathf.Abs(Float(__so, "damagePerBullet") ?? 6f) * (Float(__so, "criticalDamageMultiplier") ?? 1f);
            return new WeaponValues
            {
                Pellets = Mathf.Max(1, Int(__so, "bulletsPerFire") ?? 1),
                Damage = __damage,
                Range = Float(__so, "bulletRange") ?? 1000f,
                MuzzleEffect = __so.FindProperty("muzzleVFX")?.objectReferenceValue as GameObject,
                FireSound = __so.FindProperty("audioSFX.firing")?.objectReferenceValue as AudioClip,
            };
        }

        private static void RemoveOldScripts(GameObject __root)
        {
            foreach (MonoBehaviour __behaviour in __root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (__behaviour != null && OldScripts.Contains(__behaviour.GetType().Name))
                {
                    Object.DestroyImmediate(__behaviour, true);
                }
            }
        }

        #endregion

        #region Helpers

        private static Transform GetOrCreateEye(Transform __agent, CharacterController __controller)
        {
            Transform __eye = __agent.Find("Eye");
            if (__eye == null)
            {
                __eye = new GameObject("Eye").transform;
                __eye.SetParent(__agent, false);
            }
            // Near the top of the body (in the agent's own, scaled, space).
            float __height = __controller != null ? __controller.center.y + __controller.height * 0.4f : 4f;
            __eye.localPosition = new Vector3(0f, __height, 0f);
            __eye.localRotation = Quaternion.identity;
            return __eye;
        }

        private static void UnpackNestedPrefabs(GameObject __root)
        {
            List<GameObject> __instances = new List<GameObject>();
            foreach (Transform __t in __root.GetComponentsInChildren<Transform>(true))
            {
                if (__t.gameObject != __root && PrefabUtility.IsOutermostPrefabInstanceRoot(__t.gameObject) &&
                    PrefabUtility.GetPrefabAssetType(__t.gameObject) != PrefabAssetType.Model)
                {
                    __instances.Add(__t.gameObject);
                }
            }
            foreach (GameObject __instance in __instances)
            {
                PrefabUtility.UnpackPrefabInstance(__instance, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            }
            if (__instances.Count > 0)
            {
                UnpackNestedPrefabs(__root); // unpacking can reveal more nested prefabs
            }
        }

        private static Transform FindByName(Transform __root, params string[] __names)
        {
            foreach (Transform __t in __root.GetComponentsInChildren<Transform>(true))
            {
                if (__names.Contains(__t.name))
                {
                    return __t;
                }
            }
            return null;
        }

        private static T GetOrAdd<T>(GameObject __go) where T : Component
        {
            T __component = __go.GetComponent<T>();
            return __component != null ? __component : __go.AddComponent<T>();
        }

        private static void Edit(Object __target, System.Action<SerializedObject> __edit)
        {
            SerializedObject __so = new SerializedObject(__target);
            __edit(__so);
            __so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedProperty __array, IList<Object> __values)
        {
            __array.arraySize = __values.Count;
            for (int i = 0; i < __values.Count; i++)
            {
                __array.GetArrayElementAtIndex(i).objectReferenceValue = __values[i];
            }
        }

        private static void AddIfSet(List<Object> __list, Object __value)
        {
            if (__value != null)
            {
                __list.Add(__value);
            }
        }

        private static float? Float(SerializedObject __so, string __name)
        {
            SerializedProperty __p = __so.FindProperty(__name);
            return __p != null && __p.propertyType == SerializedPropertyType.Float ? __p.floatValue : (float?)null;
        }

        private static int? Int(SerializedObject __so, string __name)
        {
            SerializedProperty __p = __so.FindProperty(__name);
            if (__p == null)
            {
                return null;
            }
            switch (__p.propertyType)
            {
                case SerializedPropertyType.Integer: return __p.intValue;
                case SerializedPropertyType.Enum: return __p.enumValueIndex;
                case SerializedPropertyType.LayerMask: return __p.intValue;
                default: return null;
            }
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
