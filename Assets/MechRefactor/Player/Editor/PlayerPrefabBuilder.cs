using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using KinematicCharacterController;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace Arena.Refactor.EditorTools
{
    /// <summary>
    /// Builds Assets/MechRefactor/Player/Prefabs/Player.prefab from the existing arms rig (PlayerCharacterRoot) and the
    /// tuning values of PlayerNewVariant / PlayerAndCamera. Existing assets are only read, never modified.
    /// Re-run it any time: it overwrites the generated prefab.
    ///
    /// Player (PlayerController, PlayerInputHandler)
    /// ├─ PlayerCharacter   KCC motor + capsule + PlayerCharacterController, PlayerMount, PlayerHealth, footsteps
    /// │  ├─ CameraFollowPoint   eye point (height animates with crouch)
    /// │  └─ PlayerIcon / MinimapCamera
    /// ├─ PlayerArms        the unpacked arms rig + weapons; follows CameraFollowPoint, rotated by the camera
    /// ├─ WalkerCam         CinemachineCamera (hard-locked to the arms' CameraHolderAtOrigin) + PlayerCameraController
    /// ├─ MainCamera        Camera + CinemachineBrain (+ DepthCamera), outside the body so mounting can hide the body
    /// └─ SoundManager
    /// </summary>
    public static class PlayerPrefabBuilder
    {
        private const string ArmsPrefabPath = "Assets/MechRefactor/Prefabs/PlayerCharacterRoot.prefab";
        private const string OldPlayerPrefabPath = "Assets/MechRefactor/Prefabs/PlayerNewVariant.prefab";
        private const string OldPlayerAndCameraPath = "Assets/MechRefactor/Prefabs/PlayerAndCamera.prefab";
        private const string InputActionsPath = "Assets/MechRefactor/Player/Input/PlayerInputActions.inputactions";
        private const string OutputPath = "Assets/MechRefactor/Player/Prefabs/Player.prefab";

        private const int WalkerCameraPriority = 10;

        [MenuItem("Tools/Mech Refactor/Build Player Prefab")]
        public static void BuildFromMenu()
        {
            Build();
        }

        /// <summary>Entry point for -executeMethod in batch mode.</summary>
        public static void BuildFromCommandLine()
        {
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Build();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        public static void Build()
        {
            GameObject armsPrefab = Load<GameObject>(ArmsPrefabPath);
            GameObject oldPlayer = Load<GameObject>(OldPlayerPrefabPath);
            GameObject oldPlayerAndCamera = AssetDatabase.LoadAssetAtPath<GameObject>(OldPlayerAndCameraPath);
            InputActionAsset inputActions = Load<InputActionAsset>(InputActionsPath);

            var log = new List<string>();
            GameObject root = new GameObject("Player");
            try
            {
                // ---------------------------------------------------------------- Body
                GameObject body = new GameObject("PlayerCharacter");
                body.transform.SetParent(root.transform, false);
                body.layer = oldPlayer.layer;
                body.tag = oldPlayer.tag;

                CapsuleCollider capsule = body.AddComponent<CapsuleCollider>();
                KinematicCharacterMotor motor = body.AddComponent<KinematicCharacterMotor>();
                PlayerCharacterController character = body.AddComponent<PlayerCharacterController>();
                PlayerMount mount = body.AddComponent<PlayerMount>();
                body.AddComponent<PlayerHealth>();
                AudioSource footstepSource = body.AddComponent<AudioSource>();
                PlayerFootsteps footsteps = body.AddComponent<PlayerFootsteps>();

                GameObject followPoint = new GameObject("CameraFollowPoint");
                followPoint.transform.SetParent(body.transform, false);

                motor.Capsule = capsule;
                SetProps(motor, so =>
                {
                    so.FindProperty("CapsuleRadius").floatValue = character.CapsuleRadius;
                    so.FindProperty("CapsuleHeight").floatValue = character.StandingCapsuleHeight;
                    so.FindProperty("CapsuleYOffset").floatValue = character.StandingCapsuleHeight * 0.5f;
                });

                character.Motor = motor;
                character.CameraFollowPoint = followPoint.transform;
                MapMovementSettings(oldPlayer, character, log);
                followPoint.transform.localPosition = new Vector3(0f, character.StandingEyeHeight, 0f);

                // Minimap bits from the old player (icon + camera), if present
                CopyChildIfPresent(oldPlayer.transform, "PlayerIcon", body.transform, log);
                CopyChildIfPresent(oldPlayer.transform, "MinMapCamera", body.transform, log);

                // ---------------------------------------------------------------- Arms rig
                GameObject arms = (GameObject)PrefabUtility.InstantiatePrefab(armsPrefab);
                PrefabUtility.UnpackPrefabInstance(arms, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                arms.name = "PlayerArms";
                arms.transform.SetParent(root.transform, false);
                arms.transform.localPosition = followPoint.transform.localPosition;
                arms.transform.localRotation = Quaternion.identity;

                Animator armsAnimator = arms.GetComponent<Animator>();
                Inventory inventory = arms.GetComponentInChildren<Inventory>(true);
                LedgeGrabArms ledgeGrabArms = arms.GetComponentInChildren<LedgeGrabArms>(true);
                Transform cameraHolder = FindDeep(arms.transform, "CameraHolder");
                Transform cameraTarget = FindDeep(arms.transform, "CameraHolderAtOrigin");
                Transform mainCameraTransform = FindDeep(arms.transform, "Main Camera");
                Require(armsAnimator, "Animator on the arms root");
                Require(inventory, "Inventory in the arms rig");
                Require(cameraHolder, "CameraHolder in the arms rig");
                Require(cameraTarget, "CameraHolderAtOrigin in the arms rig");
                Require(mainCameraTransform, "Main Camera in the arms rig");

                PlayerWeaponController weapons = arms.AddComponent<PlayerWeaponController>();
                PlayerArmsAnimator armsAnimatorDriver = arms.AddComponent<PlayerArmsAnimator>();
                arms.AddComponent<PlayerAnimationEventHandler>();

                // ---------------------------------------------------------------- Main camera (moved out of the rig)
                GameObject mainCamera = mainCameraTransform.gameObject;
                mainCameraTransform.SetParent(root.transform, false);
                mainCameraTransform.SetLocalPositionAndRotation(followPoint.transform.localPosition, Quaternion.identity);
                mainCamera.name = "MainCamera";
                RemoveByTypeName(mainCamera, "CameraLook", log);
                Camera depthCamera = mainCamera.GetComponentsInChildren<Camera>(true).FirstOrDefault(c => c.gameObject != mainCamera);
                if (mainCamera.GetComponent<CinemachineBrain>() == null)
                {
                    mainCamera.AddComponent<CinemachineBrain>();
                }

                // ---------------------------------------------------------------- Replace old-player scripts in the rig
                ReplaceArmsComponents(arms, character, weapons, log);

                // ---------------------------------------------------------------- Walker camera
                GameObject walkerCam = new GameObject("WalkerCam");
                walkerCam.transform.SetParent(root.transform, false);
                walkerCam.transform.localPosition = followPoint.transform.localPosition;
                CinemachineCamera vcam = walkerCam.AddComponent<CinemachineCamera>();
                walkerCam.AddComponent<CinemachineHardLockToTarget>();
                walkerCam.AddComponent<CinemachineRotateWithFollowTarget>();
                vcam.Target.TrackingTarget = cameraTarget;
                vcam.Priority = WalkerCameraPriority;
                LensSettings lens = vcam.Lens;
                float baseFieldOfView = ReadOldWalkerFieldOfView(oldPlayerAndCamera, lens.FieldOfView, log);
                lens.FieldOfView = baseFieldOfView;
                Camera mainCameraComponent = mainCamera.GetComponent<Camera>();
                if (mainCameraComponent != null)
                {
                    lens.NearClipPlane = mainCameraComponent.nearClipPlane;
                    lens.FarClipPlane = mainCameraComponent.farClipPlane;
                }
                vcam.Lens = lens;

                PlayerCameraController cameraController = walkerCam.AddComponent<PlayerCameraController>();
                cameraController.BaseFieldOfView = baseFieldOfView;
                SetProps(cameraController, so =>
                {
                    so.FindProperty("_followPoint").objectReferenceValue = followPoint.transform;
                    so.FindProperty("_armsRoot").objectReferenceValue = arms.transform;
                    so.FindProperty("_cameraHolder").objectReferenceValue = cameraHolder;
                    so.FindProperty("_virtualCamera").objectReferenceValue = vcam;
                });

                // ---------------------------------------------------------------- Sound manager
                CopyChildIfPresent(oldPlayer.transform, "SoundManager", root.transform, log);

                // ---------------------------------------------------------------- Weapons & arms animator
                Component oldAnimParams = FindByTypeName(oldPlayer, "AnimationParameters");
                if (oldAnimParams != null)
                {
                    CopyMatchingProperties(oldAnimParams, weapons, log);
                    CopyMatchingProperties(oldAnimParams, armsAnimatorDriver, log);
                }
                SetProps(weapons, so =>
                {
                    so.FindProperty("inventory").objectReferenceValue = inventory;
                    so.FindProperty("characterAnimator").objectReferenceValue = armsAnimator;
                    so.FindProperty("cameraDepth").objectReferenceValue = depthCamera;
                });
                SetProps(armsAnimatorDriver, so =>
                {
                    so.FindProperty("characterAnimator").objectReferenceValue = armsAnimator;
                    so.FindProperty("character").objectReferenceValue = character;
                    so.FindProperty("weapons").objectReferenceValue = weapons;
                });

                // ---------------------------------------------------------------- Footsteps
                Component oldFootsteps = FindByTypeName(oldPlayer, "FootstepPlayer");
                AudioSource oldFootstepSource = oldFootsteps != null ? oldFootsteps.GetComponent<AudioSource>() : null;
                if (oldFootstepSource != null)
                {
                    EditorUtility.CopySerialized(oldFootstepSource, footstepSource);
                }
                if (oldFootsteps != null)
                {
                    CopyMatchingProperties(oldFootsteps, footsteps, log);
                }
                SetProps(footsteps, so =>
                {
                    so.FindProperty("playerMovement").objectReferenceValue = character;
                    so.FindProperty("playerAnimator").objectReferenceValue = armsAnimator;
                    so.FindProperty("audioSource").objectReferenceValue = footstepSource;
                });

                // ---------------------------------------------------------------- Pickups
                PlayerPickupInteractor pickup = root.AddComponent<PlayerPickupInteractor>();
                Component oldPickup = FindByTypeName(oldPlayer, "PickUpDrops");
                SetProps(pickup, so =>
                {
                    so.FindProperty("_viewOrigin").objectReferenceValue = mainCameraTransform;
                    so.FindProperty("_playerHealth").objectReferenceValue = body.GetComponent<PlayerHealth>();
                    if (oldPickup != null)
                    {
                        so.FindProperty("_dropLayer").intValue = new SerializedObject(oldPickup).FindProperty("DropLayer").intValue;
                    }
                });

                // ---------------------------------------------------------------- Mount
                SetProps(mount, so =>
                {
                    so.FindProperty("_detectionOrigin").objectReferenceValue = followPoint.transform;
                    so.FindProperty("_playerRootGameObject").objectReferenceValue = root;
                });

                // ---------------------------------------------------------------- Controller + input
                PlayerController controller = root.AddComponent<PlayerController>();
                PlayerInputHandler inputHandler = root.AddComponent<PlayerInputHandler>();

                SetProps(mount, so => so.FindProperty("_playerController").objectReferenceValue = controller);

                Component oldMovement = FindByTypeName(oldPlayer, "PlayerMovement");
                Component oldClimbing = FindByTypeName(oldPlayer, "PlayerClimbing");
                SetProps(controller, so =>
                {
                    so.FindProperty("_character").objectReferenceValue = character;
                    so.FindProperty("_cameraController").objectReferenceValue = cameraController;
                    so.FindProperty("_weapons").objectReferenceValue = weapons;
                    so.FindProperty("_armsAnimator").objectReferenceValue = armsAnimatorDriver;
                    so.FindProperty("_lowerWeapon").objectReferenceValue = arms.GetComponentInChildren<PlayerLowerWeapon>(true);
                    so.FindProperty("_inputHandler").objectReferenceValue = inputHandler;
                    so.FindProperty("_mount").objectReferenceValue = mount;
                    so.FindProperty("_pickupInteractor").objectReferenceValue = pickup;
                    so.FindProperty("_ledgeGrabArms").objectReferenceValue = ledgeGrabArms;

                    SerializedProperty hide = so.FindProperty("_hideWhileMounted");
                    hide.arraySize = 2;
                    hide.GetArrayElementAtIndex(0).objectReferenceValue = body;
                    hide.GetArrayElementAtIndex(1).objectReferenceValue = arms;

                    if (oldMovement != null)
                    {
                        var old = new SerializedObject(oldMovement);
                        so.FindProperty("_jumpClip").objectReferenceValue = old.FindProperty("jumpStart")?.objectReferenceValue;
                        so.FindProperty("_landClip").objectReferenceValue = old.FindProperty("jumpLand")?.objectReferenceValue;
                    }
                    if (oldClimbing != null)
                    {
                        var old = new SerializedObject(oldClimbing);
                        so.FindProperty("_leftHandLedgeOffset").vector3Value = old.FindProperty("lhandOffset").vector3Value;
                        so.FindProperty("_rightHandLedgeOffset").vector3Value = old.FindProperty("rhandOffset").vector3Value;
                    }
                });

                SetProps(inputHandler, so => so.FindProperty("_inputActions").objectReferenceValue = inputActions);
                WireInput(inputHandler, controller);
                PlayerGrapplingHookSetup.AddTo(root);

                // ---------------------------------------------------------------- Save
                PrefabUtility.SaveAsPrefabAsset(root, OutputPath, out bool success);
                if (!success)
                {
                    throw new Exception("Saving " + OutputPath + " failed.");
                }

                log.Insert(0, "Built " + OutputPath);
                Debug.Log(string.Join("\n", log));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        #region Old settings -> new

        private static void MapMovementSettings(GameObject oldPlayer, PlayerCharacterController c, List<string> log)
        {
            Component movement = FindByTypeName(oldPlayer, "PlayerMovement");
            if (movement != null)
            {
                var so = new SerializedObject(movement);
                c.WalkSpeed = Float(so, "speedWalking", c.WalkSpeed);
                c.SprintSpeed = Float(so, "speedSprinting", c.SprintSpeed);
                c.CrouchSpeed = Float(so, "crouchSpeed", c.CrouchSpeed);
                c.SidewaysSpeedMultiplier = Float(so, "walkingMultiplierSideways", c.SidewaysSpeedMultiplier);
                c.BackwardsSpeedMultiplier = Float(so, "walkingMultiplierBackwards", c.BackwardsSpeedMultiplier);

                // Old jump: v = sqrt(jumpHeight * 2 * g * gravityScale) with Unity gravity; same feel here.
                float gravityScale = Float(so, "gravityScale", 5f);
                c.Gravity = new Vector3(0f, Physics.gravity.y * gravityScale, 0f);
                c.FallGravityMultiplier = 1f;
                c.JumpHeight = Float(so, "jumpHeight", c.JumpHeight);
                c.AirJumpHeight = c.JumpHeight; // old double jump used the same height
                c.MaxAirJumps = 1;
                c.AllowJumpWhileCrouched = Bool(so, "canJumpWhileCrouch", c.AllowJumpWhileCrouched);
                c.AllowCrouchInAir = Bool(so, "canCrouchWhileFalling", c.AllowCrouchInAir);
                c.MaxAirMoveSpeed = c.WalkSpeed * 0.5f; // standing jumps; moving jumps keep their take-off speed
                ScaleSpeedDependentSettings(c, log);
                log.Add($"Movement: walk {c.WalkSpeed}, sprint {c.SprintSpeed}, crouch {c.CrouchSpeed}, gravity {c.Gravity.y:0.##}, jump {c.JumpHeight}");
            }

            // Eye height: the old arms followed CameraPosition; the old root sat at the capsule centre.
            Transform cameraPosition = FindDeep(oldPlayer.transform, "CameraPosition");
            CapsuleCollider oldCollider = oldPlayer.GetComponentInChildren<CapsuleCollider>(true);
            if (cameraPosition != null && oldCollider != null)
            {
                Vector3 center = oldCollider.transform.localPosition + Vector3.Scale(oldCollider.center, oldCollider.transform.localScale);
                float feet = center.y - oldCollider.height * 0.5f * oldCollider.transform.localScale.y;
                float eye = cameraPosition.localPosition.y - feet;
                if (eye > 0.5f && eye < 3f)
                {
                    c.StandingEyeHeight = eye;
                    c.CrouchedEyeHeight = eye - (c.StandingCapsuleHeight - c.CrouchedCapsuleHeight);
                    log.Add($"Eye height {eye:0.###} (from CameraPosition)");
                }
            }

            Component wallRun = FindByTypeName(oldPlayer, "PlayerWallRun");
            if (wallRun != null)
            {
                var so = new SerializedObject(wallRun);
                c.WallRunLayers = Mask(so, "whatIsWall", c.WallRunLayers);
                bool infinite = Bool(so, "CanWallRunInfinity", false);
                c.WallRunMaxDuration = infinite ? 0f : Float(so, "maxWallRunTime", c.WallRunMaxDuration);
                c.WallRunMinHeight = Float(so, "minJumpHeight", c.WallRunMinHeight);
                c.WallCheckDistance = Mathf.Max(0.1f, Float(so, "wallCheckDistance", c.WallCheckDistance + c.CapsuleRadius) - c.CapsuleRadius);
                c.WallRunGravityMultiplier = Bool(so, "useGravity", false) ? 1f : c.WallRunGravityMultiplier;
                // Old wall jump was an impulse on a mass-1 body: the impulse is the velocity change.
                c.WallJumpUpSpeed = Float(so, "wallJumpUpForce", c.WallJumpUpSpeed);
                c.WallJumpSideSpeed = Float(so, "wallJumpSideForce", c.WallJumpSideSpeed);
                c.WallRunReattachCooldown = Float(so, "exitWallTime", c.WallRunReattachCooldown);
            }

            Component sliding = FindByTypeName(oldPlayer, "PlayerSliding");
            if (sliding != null)
            {
                var so = new SerializedObject(sliding);
                c.SlideMaxDuration = Float(so, "maxSlideTime", c.SlideMaxDuration);
            }

            Component climbing = FindByTypeName(oldPlayer, "PlayerClimbing");
            if (climbing != null)
            {
                var so = new SerializedObject(climbing);
                c.LedgeLayers = Mask(so, "WhatIsWall", c.LedgeLayers);
                c.LedgeJumpBackSpeed = Float(so, "ledgeJumpBackForce", c.LedgeJumpBackSpeed);
                c.LedgeJumpUpSpeed = Float(so, "ledgeJumpUpForce", c.LedgeJumpUpSpeed);
            }
        }

        /// <summary>
        /// Dash, slide, wall-run and bunny-hop defaults are tuned for the default sprint speed. The old player is much
        /// faster, so scale them by the same ratio or a dash/slide ends up slower than running.
        /// </summary>
        private static void ScaleSpeedDependentSettings(PlayerCharacterController c, List<string> log)
        {
            const float defaultSprintSpeed = 11f;
            float scale = c.SprintSpeed / defaultSprintSpeed;
            if (scale <= 1.01f)
            {
                return;
            }

            c.DashSpeed *= scale;
            c.AirAcceleration *= scale;
            c.AirBrakeDeceleration *= scale;
            c.SlideMinStartSpeed *= scale;
            c.SlideStartBoost *= scale;
            c.SlideMaxStartSpeed *= scale;
            c.SlideFriction *= scale;
            c.SlideMinSpeed *= scale;
            c.WallRunMinEntrySpeed *= scale;
            c.WallRunSpeed *= scale;
            c.WallRunAcceleration *= scale;
            c.BunnyHopMaxSpeed *= scale;
            log.Add($"Scaled dash/slide/wall-run/bunny-hop speeds by {scale:0.##} to match sprint speed {c.SprintSpeed}");
        }

        private static float ReadOldWalkerFieldOfView(GameObject oldPlayerAndCamera, float fallback, List<string> log)
        {
            if (oldPlayerAndCamera == null)
            {
                return fallback;
            }

            Transform walker = FindDeep(oldPlayerAndCamera.transform, "WalkerCam");
            CinemachineCamera oldVcam = walker != null ? walker.GetComponent<CinemachineCamera>() : null;
            if (oldVcam == null)
            {
                return fallback;
            }

            log.Add($"Field of view {oldVcam.Lens.FieldOfView} (from the old WalkerCam)");
            return oldVcam.Lens.FieldOfView;
        }

        #endregion

        #region Arms rig component swap

        private static readonly (string oldType, Type newType, string referenceField, bool toCharacter)[] MotionSwaps =
        {
            ("JumpMotion", typeof(PlayerJumpMotion), "movementBehaviour", true),
            ("LandMotion", typeof(PlayerLandMotion), "movementBehaviour", true),
            ("LeaningMotion", typeof(PlayerLeaningMotion), "characterBehaviour", false),
            ("OffsetMotion", typeof(PlayerOffsetMotion), "characterBehaviour", false),
            ("SwayMotion", typeof(PlayerSwayMotion), "characterBehaviour", false),
            ("RecoilMotion", typeof(PlayerRecoilMotion), "animParams", false),
            ("LowerWeapon", typeof(PlayerLowerWeapon), "characterBehaviour", false),
        };

        private static readonly string[] RemovedTypes =
        {
            "MoveToPlayer",                    // PlayerCameraController positions the rig
            "CharacterAnimationEventHandler",  // replaced by PlayerAnimationEventHandler
            "CameraLook",                      // replaced by PlayerCameraController
            "PlayerMount",                     // mounting lives on the body now
            "LeaningInput",                    // PlayerArmsAnimator
            "CrouchingInput",                  // PlayerController -> PlayerCharacterController
        };

        private static void ReplaceArmsComponents(GameObject arms, PlayerCharacterController character, PlayerWeaponController weapons, List<string> log)
        {
            foreach (MonoBehaviour behaviour in arms.GetComponentsInChildren<MonoBehaviour>(true).ToArray())
            {
                if (behaviour == null || behaviour.GetType().Namespace == "Arena.Refactor")
                {
                    continue;
                }

                string typeName = behaviour.GetType().Name;
                var swap = MotionSwaps.FirstOrDefault(s => s.oldType == typeName);
                if (swap.newType != null)
                {
                    Component replacement = behaviour.gameObject.AddComponent(swap.newType);
                    CopyMatchingProperties(behaviour, replacement, log);
                    SetProps(replacement, so => so.FindProperty(swap.referenceField).objectReferenceValue =
                        swap.toCharacter ? character : (Object)weapons);
                    log.Add($"Swapped {typeName} -> {swap.newType.Name} on {behaviour.gameObject.name}");
                    Object.DestroyImmediate(behaviour);
                }
                else if (RemovedTypes.Contains(typeName))
                {
                    log.Add($"Removed {typeName} from {behaviour.gameObject.name}");
                    Object.DestroyImmediate(behaviour);
                }
            }
        }

        #endregion

        #region Input wiring

        private static void WireInput(PlayerInputHandler handler, PlayerController controller)
        {
            AddVector2(handler, "_onMoveInput", controller.SetMoveInput);
            AddVector2(handler, "_onLookInput", controller.SetLookInput);
            AddBool(handler, "_onJumpInput", controller.SetJumpInput);
            AddBool(handler, "_onSprintInput", controller.SetSprintInput);
            AddBool(handler, "_onCrouchInput", controller.SetCrouchInput);
            AddVoid(handler, "_onDashPressed", controller.Dash);
            AddFloat(handler, "_onLeanInput", controller.SetLeanInput);
            AddBool(handler, "_onFireInput", controller.SetFireInput);
            AddBool(handler, "_onAimInput", controller.SetAimInput);
            AddVoid(handler, "_onReloadPressed", controller.Reload);
            // AddVoid(handler, "_onInspectPressed", controller.Inspect);
            // AddVoid(handler, "_onHolsterPressed", controller.ToggleHolster);
            // AddVoid(handler, "_onLowerWeaponPressed", controller.ToggleLowerWeapon);
            // AddVoid(handler, "_onGrenadePressed", controller.ThrowGrenade);
            // AddVoid(handler, "_onMeleePressed", controller.Melee);
            // AddFloat(handler, "_onCycleWeapon", controller.CycleWeapon);
            AddVoid(handler, "_onInteractPressed", controller.Interact);
            EditorUtility.SetDirty(handler);
        }

        private static T GetEvent<T>(PlayerInputHandler handler, string field) where T : UnityEventBase
        {
            FieldInfo info = typeof(PlayerInputHandler).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            if (info == null)
            {
                throw new Exception("PlayerInputHandler has no field " + field);
            }

            var value = (T)info.GetValue(handler);
            if (value == null)
            {
                value = (T)Activator.CreateInstance(typeof(T));
                info.SetValue(handler, value);
            }
            return value;
        }

        private static void AddVoid(PlayerInputHandler h, string field, UnityAction call) =>
            UnityEventTools.AddPersistentListener(GetEvent<UnityEvent>(h, field), call);

        private static void AddBool(PlayerInputHandler h, string field, UnityAction<bool> call) =>
            UnityEventTools.AddPersistentListener(GetEvent<UnityEvent<bool>>(h, field), call);

        private static void AddFloat(PlayerInputHandler h, string field, UnityAction<float> call) =>
            UnityEventTools.AddPersistentListener(GetEvent<UnityEvent<float>>(h, field), call);

        private static void AddVector2(PlayerInputHandler h, string field, UnityAction<Vector2> call) =>
            UnityEventTools.AddPersistentListener(GetEvent<UnityEvent<Vector2>>(h, field), call);

        #endregion

        #region Helpers

        private static T Load<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new Exception("Missing asset: " + path);
            }
            return asset;
        }

        private static void Require(Object obj, string what)
        {
            if (obj == null)
            {
                throw new Exception("Could not find " + what + ".");
            }
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name)
            {
                return parent;
            }

            foreach (Transform child in parent)
            {
                Transform found = FindDeep(child, name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static Component FindByTypeName(GameObject root, string typeName)
        {
            return root.GetComponentsInChildren<MonoBehaviour>(true)
                .FirstOrDefault(c => c != null && c.GetType().Name == typeName && c.GetType().Namespace != "Arena.Refactor");
        }

        private static void RemoveByTypeName(GameObject go, string typeName, List<string> log)
        {
            foreach (MonoBehaviour behaviour in go.GetComponents<MonoBehaviour>())
            {
                if (behaviour != null && behaviour.GetType().Name == typeName)
                {
                    log.Add($"Removed {typeName} from {go.name}");
                    Object.DestroyImmediate(behaviour);
                }
            }
        }

        private static void CopyChildIfPresent(Transform oldRoot, string childName, Transform newParent, List<string> log)
        {
            Transform source = FindDeep(oldRoot, childName);
            if (source == null)
            {
                return;
            }

            GameObject copy = Object.Instantiate(source.gameObject, newParent, false);
            copy.name = source.name;
            copy.transform.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            log.Add($"Copied {childName}");
        }

        /// <summary>Copies every serialized field with the same name and type from one component to another.</summary>
        private static void CopyMatchingProperties(Object source, Object destination, List<string> log)
        {
            var src = new SerializedObject(source);
            var dst = new SerializedObject(destination);
            SerializedProperty iterator = src.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.name == "m_Script")
                {
                    continue;
                }

                SerializedProperty target = dst.FindProperty(iterator.name);
                if (target != null && target.propertyType == iterator.propertyType && target.type == iterator.type)
                {
                    dst.CopyFromSerializedProperty(iterator);
                }
            }
            dst.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetProps(Object target, Action<SerializedObject> edit)
        {
            var so = new SerializedObject(target);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static float Float(SerializedObject so, string name, float fallback)
        {
            SerializedProperty p = so.FindProperty(name);
            return p != null && p.propertyType == SerializedPropertyType.Float ? p.floatValue : fallback;
        }

        private static bool Bool(SerializedObject so, string name, bool fallback)
        {
            SerializedProperty p = so.FindProperty(name);
            return p != null && p.propertyType == SerializedPropertyType.Boolean ? p.boolValue : fallback;
        }

        private static LayerMask Mask(SerializedObject so, string name, LayerMask fallback)
        {
            SerializedProperty p = so.FindProperty(name);
            return p != null && p.propertyType == SerializedPropertyType.LayerMask && p.intValue != 0 ? (LayerMask)p.intValue : fallback;
        }

        #endregion
    }
}
