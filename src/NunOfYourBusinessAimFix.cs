using System;
using System.Collections.Generic;
using System.Reflection;
using MelonLoader;
using HarmonyLib;
using Invector;
using Invector.vCamera;
using Invector.vCharacterController;
using UnityEngine;

[assembly: MelonInfo(typeof(NunOfYourBusinessAimFix.Plugin), "Nun of Your Business - Aim Fix", "2.11.8", "Lorde Jabiraca")]
[assembly: MelonGame()]

namespace NunOfYourBusinessAimFix
{
    public sealed class Plugin : MelonMod
    {
        public const string PluginGuid = "com.lordejabiraca.nunofyourbusiness.aimfix";
        public const string PluginName = "Nun of Your Business - Aim Fix";
        public const string PluginVersion = "2.11.8";

        private static Plugin instance;
        private static MelonLogger.Instance log;
        private static bool enabledConfig = true;
        private static bool correctHorizontalConfig = true;
        private static bool diagnosticLogConfig = true;

        // Opcoes do mod (menu com F2), salvas em PlayerPrefs.
        private static bool aimFixEnabled = true;
        private static bool toggleAimEnabled;
        private static bool toggleAimState;
        private static bool scrollWeaponEnabled;
        private static int aimSensitivityPercent = 100;
        private static int freeSensitivityPercent = 100;
        private static int freeCameraFovOffset;
        private static int aimFovOffset;
        private static int cameraHeightPercent = 100;
        private static int cameraAngleOffset;
        private static int cameraSideOffset; // hundredths

        private class OriginalCameraValues
        {
            public float Fov;
            public float Height;
            public float Right;
            public float SensX;
            public float SensY;
        }

        private static readonly System.Collections.Generic.Dictionary<string, OriginalCameraValues>
            OriginalValues =
                new System.Collections.Generic.Dictionary<string, OriginalCameraValues>();
        private static bool menuOpen;

        // Key remapping: pressing the custom key sends the game's
        // original key, since the game has no remap option.
        private class KeyBinding
        {
            public string Name;
            public int OriginalKey;
            public int CustomKey;
            public bool SentDown;
            public string ActionName;
            public bool WasDown;
            public int EdgeFrame = -1;
            public bool EdgePressed;
            public bool EdgeReleased;
        }

        private static readonly KeyBinding[] Bindings =
        {
            new KeyBinding { Name = "Move Forward", OriginalKey = 0x57, CustomKey = 0x57 },
            new KeyBinding { Name = "Move Back", OriginalKey = 0x53, CustomKey = 0x53 },
            new KeyBinding { Name = "Move Left", OriginalKey = 0x41, CustomKey = 0x41 },
            new KeyBinding { Name = "Move Right", OriginalKey = 0x44, CustomKey = 0x44 },
            new KeyBinding { Name = "Run", ActionName = "Sprint", OriginalKey = 0x10, CustomKey = 0x10 },
            new KeyBinding { Name = "Switch Weapon", ActionName = "SwitchWeapon", OriginalKey = 0x09, CustomKey = 0x09 },
            new KeyBinding { Name = "Reload", ActionName = "Reload", OriginalKey = 0x52, CustomKey = 0x52 },
            new KeyBinding { Name = "Interact", ActionName = "Interact", OriginalKey = 0x45, CustomKey = 0x45 },
            new KeyBinding { Name = "Scanner", ActionName = "Scanner", OriginalKey = 0x43, CustomKey = 0x43 },
            new KeyBinding { Name = "Crouch", ActionName = "Crouch", OriginalKey = 0x11, CustomKey = 0x11 },
            new KeyBinding { Name = "Jump", ActionName = "Jump", OriginalKey = 0x20, CustomKey = 0x20 },
            new KeyBinding { Name = "Dodge / Dash", OriginalKey = 0x05, CustomKey = 0x05 },
        };

        private static int menuSelectedRow;
        private static bool capturingKey;

        private static string KeyName(int virtualKey)
        {
            if (virtualKey >= 0x41 && virtualKey <= 0x5A)
                return ((char)virtualKey).ToString();
            if (virtualKey >= 0x30 && virtualKey <= 0x39)
                return ((char)virtualKey).ToString();
            switch (virtualKey)
            {
                case 0x01: return "Mouse Left";
                case 0x02: return "Mouse Right";
                case 0x04: return "Mouse Middle";
                case 0x05: return "Mouse 4";
                case 0x06: return "Mouse 5";
                case 0x09: return "Tab";
                case 0x10: return "Shift";
                case 0x11: return "Ctrl";
                case 0x12: return "Alt";
                case 0x20: return "Space";
                case 0x1B: return "Esc";
                case 0x0D: return "Enter";
                case 0x08: return "Backspace";
                case 0x25: return "Left";
                case 0x26: return "Up";
                case 0x27: return "Right";
                case 0x28: return "Down";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x24: return "Home";
                case 0x23: return "End";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
                case 0x14: return "CapsLock";
                case 0xC0: return "`";
                case 0xBD: return "-";
                case 0xBB: return "=";
                case 0xDB: return "[";
                case 0xDD: return "]";
                case 0xBA: return ";";
                case 0xDE: return "'";
                case 0xBC: return ",";
                case 0xBE: return ".";
                case 0xBF: return "/";
                case 0xDC: return "\\";
                default:
                    if (virtualKey >= 0x70 && virtualKey <= 0x7B)
                        return "F" + (virtualKey - 0x6F);
                    return "Key" + virtualKey;
            }
        }

        private static readonly FieldInfo MouseXField =
            AccessTools.Field(typeof(vThirdPersonCamera), "_mouseX");
        private static readonly FieldInfo MouseYField =
            AccessTools.Field(typeof(vThirdPersonCamera), "_mouseY");
        private static readonly MethodInfo CurrentSwitchRightGetter =
            AccessTools.PropertyGetter(typeof(vThirdPersonCamera), "currentSwitchRight");
        private static readonly MethodInfo SwitchRightGetter =
            AccessTools.PropertyGetter(typeof(vThirdPersonCamera), "switchRight");
        private static readonly FieldInfo CurrentCPosField =
            AccessTools.Field(typeof(vThirdPersonCamera), "current_cPos");
        private static readonly FieldInfo DistanceField =
            AccessTools.Field(typeof(vThirdPersonCamera), "distance");

        private static readonly Dictionary<vThirdPersonCamera, CameraTrack> Tracks =
            new Dictionary<vThirdPersonCamera, CameraTrack>();

        private HarmonyLib.Harmony harmony;
        private vShooterMeleeInput shooterInput;
        private float nextShooterSearchTime;

        private sealed class GeometrySnapshot
        {
            public float Forward;
            public float Right;
            public float SensX;
            public float SensY;
            public float SwitchRight;
            public Vector3 RotationOffset;
        }

        private sealed class CameraTrack
        {
            public GeometrySnapshot Previous;
            public bool Active;
            public bool TransitionPending;
            public string TransitionFrom;
            public string TransitionTo;
            public float AccumulatedMouseX;
            public float AccumulatedMouseY;
            public Vector3 ReferencePoint;
            public float ReferenceDistance;
            public bool HasReference;
            public float TransitionStartTime;
            public Vector3 PreviousOrigin;
            public Vector2 PreviousDesiredPitchYaw;
            public bool HasPreviousOrigin;
        }

        public override void OnInitializeMelon()
        {
            instance = this;
            log = LoggerInstance;
            PruneOldLogs();
            LoadOptions();

            try
            {
                harmony = new HarmonyLib.Harmony(PluginGuid);

                MethodInfo cameraMovement = AccessTools.Method(
                    typeof(vThirdPersonCamera), "CameraMovement", new[] { typeof(bool) });
                harmony.Patch(
                    cameraMovement,
                    postfix: new HarmonyMethod(typeof(Plugin), nameof(CameraMovementPostfix)));

                MethodInfo changeState = AccessTools.Method(
                    typeof(vThirdPersonCamera), "ChangeState", new[] { typeof(string), typeof(bool) });
                harmony.Patch(
                    changeState,
                    prefix: new HarmonyMethod(typeof(Plugin), nameof(ChangeStatePrefix)));

                MethodInfo changeStateWithLookPoint = AccessTools.Method(
                    typeof(vThirdPersonCamera), "ChangeState",
                    new[] { typeof(string), typeof(string), typeof(bool) });
                harmony.Patch(
                    changeStateWithLookPoint,
                    prefix: new HarmonyMethod(typeof(Plugin), nameof(ChangeStatePrefix)));

                MethodInfo aimInput = AccessTools.Method(
                    typeof(vShooterMeleeInput), "AimInput");
                if (aimInput != null)
                {
                    harmony.Patch(
                        aimInput,
                        postfix: new HarmonyMethod(typeof(Plugin), nameof(AimInputPostfix)));
                }

                // Make the game's own "Aim" action report the toggle
                // state, so movement, strafe, sprint, HUD and animation
                // all behave exactly as if the button were held.
                System.Type inputActionType = System.Type.GetType(
                    "UnityEngine.InputSystem.InputAction, Unity.InputSystem");
                if (inputActionType != null)
                {
                    MethodInfo isPressed = AccessTools.Method(
                        inputActionType, "IsPressed");
                    if (isPressed != null)
                        harmony.Patch(isPressed, postfix: new HarmonyMethod(
                            typeof(Plugin), nameof(AimActionIsPressedPostfix)));

                    MethodInfo wasReleased = AccessTools.Method(
                        inputActionType, "WasReleasedThisFrame");
                    if (wasReleased != null)
                        harmony.Patch(wasReleased, postfix: new HarmonyMethod(
                            typeof(Plugin), nameof(AimActionWasReleasedPostfix)));

                    MethodInfo wasPressed = AccessTools.Method(
                        inputActionType, "WasPressedThisFrame");
                    if (wasPressed != null)
                        harmony.Patch(wasPressed, postfix: new HarmonyMethod(
                            typeof(Plugin), nameof(AimActionWasPressedPostfix)));
                    System.Reflection.MethodInfo readValue = null;
                    foreach (System.Reflection.MethodInfo method in
                        inputActionType.GetMethods())
                    {
                        if (method.Name == "ReadValue" &&
                            method.IsGenericMethodDefinition &&
                            method.GetParameters().Length == 0)
                            readValue = method;
                    }
                    if (readValue != null)
                        harmony.Patch(
                            readValue.MakeGenericMethod(typeof(Vector2)),
                            postfix: new HarmonyMethod(
                                typeof(Plugin), nameof(MoveReadValuePostfix)));
                }

                // Interact (E) and Scanner (C) are read through the
                // legacy Input.GetKey family, not InputActions.
                System.Type legacyInput = System.Type.GetType(
                    "UnityEngine.Input, UnityEngine.InputLegacyModule");
                System.Type keyCodeType = System.Type.GetType(
                    "UnityEngine.KeyCode, UnityEngine.CoreModule") ??
                    System.Type.GetType(
                    "UnityEngine.KeyCode, UnityEngine.InputLegacyModule");
                if (legacyInput == null)
                    legacyInput = System.Type.GetType(
                        "UnityEngine.Input, UnityEngine.CoreModule");
                if (legacyInput != null && keyCodeType != null)
                {
                    string[] legacyMethods =
                        { "GetKeyDown", "GetKey", "GetKeyUp" };
                    string[] legacyHandlers =
                    {
                        nameof(LegacyGetKeyDownPostfix),
                        nameof(LegacyGetKeyPostfix),
                        nameof(LegacyGetKeyUpPostfix),
                    };
                    int legacyPatched = 0;
                    for (int i = 0; i < legacyMethods.Length; i++)
                    {
                        MethodInfo method = AccessTools.Method(
                            legacyInput, legacyMethods[i],
                            new[] { keyCodeType });
                        if (method != null)
                        {
                            harmony.Patch(method, postfix: new HarmonyMethod(
                                typeof(Plugin), legacyHandlers[i]));
                            legacyPatched++;
                        }
                        MethodInfo stringMethod = AccessTools.Method(
                            legacyInput, legacyMethods[i],
                            new[] { typeof(string) });
                        if (stringMethod != null)
                        {
                            harmony.Patch(stringMethod,
                                postfix: new HarmonyMethod(
                                    typeof(Plugin),
                                    legacyHandlers[i] + "String"));
                            legacyPatched++;
                        }
                    }
                    log.Msg("Legacy key hooks installed: " + legacyPatched);
                }

                System.Type buttonControl = System.Type.GetType(
                    "UnityEngine.InputSystem.Controls.ButtonControl, Unity.InputSystem");
                if (buttonControl != null)
                {
                    string[] props =
                    {
                        "wasPressedThisFrame", "isPressed",
                        "wasReleasedThisFrame",
                    };
                    string[] handlers =
                    {
                        nameof(ButtonPressedPostfix),
                        nameof(ButtonIsPressedPostfix),
                        nameof(ButtonReleasedPostfix),
                    };
                    for (int i = 0; i < props.Length; i++)
                    {
                        MethodInfo getter = AccessTools.PropertyGetter(
                            buttonControl, props[i]);
                        if (getter != null)
                            harmony.Patch(getter, postfix: new HarmonyMethod(
                                typeof(Plugin), handlers[i]));
                    }
                }
                if (legacyInput != null && keyCodeType != null)
                {
                }

                log.Msg(PluginName + " " + PluginVersion + " loaded. Press F2 (or F6 / Insert / Home) for mod options.");
            }
            catch (Exception ex)
            {
                log.Error("Failed to install the aim fix: " + ex);
            }
        }

        private void PruneOldLogs()
        {
            try
            {
                string logsDir = System.IO.Path.Combine(
                    System.Environment.CurrentDirectory,
                    "MelonLoader", "Logs");
                if (!System.IO.Directory.Exists(logsDir))
                    return;
                string[] files = System.IO.Directory.GetFiles(
                    logsDir, "*.log");
                System.Array.Sort(files, delegate(string a, string b)
                {
                    return System.IO.File.GetLastWriteTime(b)
                        .CompareTo(System.IO.File.GetLastWriteTime(a));
                });
                int kept = 0;
                foreach (string file in files)
                {
                    if (System.IO.Path.GetFileName(file) == "Latest.log")
                        continue;
                    kept++;
                    if (kept > 2)
                        System.IO.File.Delete(file);
                }
            }
            catch
            {
            }
        }

        private float nextStateFixTime;
        private readonly System.Collections.Generic.HashSet<string> stateFixLogged = new System.Collections.Generic.HashSet<string>();

        public override void OnUpdate()
        {
            CheckMenuKeys();

            if (Time.unscaledTime >= nextStateFixTime)
            {
                nextStateFixTime = Time.unscaledTime + 1f;
                ApplyAimStateFix();
            }

            if (shooterInput != null)
                return;

            if (Time.unscaledTime < nextShooterSearchTime)
                return;

            nextShooterSearchTime = Time.unscaledTime + 0.5f;
            shooterInput = UnityEngine.Object.FindObjectOfType<vShooterMeleeInput>();
            if (shooterInput != null && diagnosticLogConfig)
                log.Msg("Player aim input found.");
        }


        // A puxada para cima vem dos estados de camera: Default tem
        // rotationOffSet=(8,0,0) e right=0,2; Aiming tem (0,0,0) e right=0,3.
        // Ao mirar, o jogo interpola para o estado Aiming e remove os 8 graus.
        // Aqui igualamos rotationOffSet e right dos estados de mira aos do
        // Default, desativando a puxada na origem. Distancia e FOV do zoom
        // continuam os originais.
        private void ApplyAimStateFix()
        {
            if (!aimFixEnabled)
                return;
            try
            {
                vThirdPersonCamera[] cameras =
                    UnityEngine.Object.FindObjectsOfType<vThirdPersonCamera>();
                foreach (vThirdPersonCamera camera in cameras)
                    ApplyAimStateFixToCamera(camera);
            }
            catch (Exception ex)
            {
                if (diagnosticLogConfig)
                    log.Error("Failed to disable the aim pull: " + ex.Message);
            }
        }

        private void ApplyAimStateFixToCamera(vThirdPersonCamera camera)
        {
            try
            {
                if (camera == null || camera.CameraStateList == null ||
                    camera.CameraStateList.tpCameraStates == null)
                    return;

                vThirdPersonCameraState defaultState = null;
                vThirdPersonCameraState crouchState = null;
                foreach (vThirdPersonCameraState state in camera.CameraStateList.tpCameraStates)
                {
                    if (state != null && state.Name == "Default")
                        defaultState = state;
                    if (state != null && state.Name == "Crouch")
                        crouchState = state;
                }
                if (defaultState == null)
                    return;

                // Camera modifiers: FOV offsets (free vs aim), height
                // scale and angle offset, from the original values.
                foreach (vThirdPersonCameraState state in camera.CameraStateList.tpCameraStates)
                {
                    if (state == null || state.Name == null)
                        continue;
                    OriginalCameraValues original;
                    if (!OriginalValues.TryGetValue(state.Name, out original))
                    {
                        original = new OriginalCameraValues
                        {
                            Fov = state.fov,
                            Height = state.height,
                            Right = state.Name == "Default" ? 0.2f : state.right,
                            SensX = state.xMouseSensitivity,
                            SensY = state.yMouseSensitivity,
                        };
                        OriginalValues[state.Name] = original;
                    }
                    string lower = state.Name.ToLowerInvariant();
                    bool isAim = lower.Contains("aim") ||
                        lower.Contains("scope") || lower.Contains("zoom");
                    state.fov = Mathf.Clamp(
                        original.Fov + (isAim ? aimFovOffset : freeCameraFovOffset),
                        10f, 120f);
                    state.height = original.Height *
                        (cameraHeightPercent / 100f);
                    state.right = original.Right +
                        cameraSideOffset / 100f;
                    if (!isAim)
                    {
                        state.xMouseSensitivity = original.SensX *
                            (freeSensitivityPercent / 100f);
                        state.yMouseSensitivity = original.SensY *
                            (freeSensitivityPercent / 100f);
                    }
                }
                defaultState.rotationOffSet = new Vector3(
                    8f + cameraAngleOffset,
                    defaultState.rotationOffSet.y,
                    defaultState.rotationOffSet.z);

                // Apply live to the state the camera is using right
                // now, not only on the next aim transition.
                if (camera.currentState != null &&
                    camera.currentStateName != null)
                {
                    foreach (vThirdPersonCameraState state in camera.CameraStateList.tpCameraStates)
                    {
                        if (state != null &&
                            state.Name == camera.currentStateName)
                        {
                            camera.currentState.fov = state.fov;
                            camera.currentState.height = state.height;
                            camera.currentState.right = state.right;
                            camera.currentState.xMouseSensitivity =
                                state.xMouseSensitivity;
                            camera.currentState.yMouseSensitivity =
                                state.yMouseSensitivity;
                            camera.currentState.rotationOffSet =
                                state.rotationOffSet;
                            break;
                        }
                    }
                }

                // Crouch igual ao Default: trocar em pe <-> agachado
                // (mirando ou nao) nao muda o angulo vertical/lateral.
                if (crouchState != null &&
                    (crouchState.rotationOffSet != defaultState.rotationOffSet ||
                     Mathf.Abs(crouchState.right - defaultState.right) > 0.0001f))
                {
                    if (!stateFixLogged.Contains(crouchState.Name) && diagnosticLogConfig)
                    {
                        log.Msg(
                            "Disabling aim pull: state Crouch rotOff=(" +
                            crouchState.rotationOffSet.x.ToString("0.###") + "," +
                            crouchState.rotationOffSet.y.ToString("0.###") + "," +
                            crouchState.rotationOffSet.z.ToString("0.###") + ") right=" +
                            crouchState.right.ToString("0.###") +
                            " -> matched to Default rotOff=(" +
                            defaultState.rotationOffSet.x.ToString("0.###") + "," +
                            defaultState.rotationOffSet.y.ToString("0.###") + "," +
                            defaultState.rotationOffSet.z.ToString("0.###") + ") right=" +
                            defaultState.right.ToString("0.###"));
                        stateFixLogged.Add(crouchState.Name);
                    }
                    crouchState.rotationOffSet = defaultState.rotationOffSet;
                    crouchState.right = defaultState.right;
                }

                foreach (vThirdPersonCameraState state in camera.CameraStateList.tpCameraStates)
                {
                    if (state == null || state == defaultState || state.Name == null)
                        continue;
                    string name = state.Name.ToLowerInvariant();
                    if (!name.Contains("aim") && !name.Contains("scope") &&
                        !name.Contains("zoom"))
                        continue;

                    // Aim sensitivity as a percentage of the free camera.
                    float sensScale = aimSensitivityPercent / 100f;
                    state.xMouseSensitivity =
                        defaultState.xMouseSensitivity * sensScale;
                    state.yMouseSensitivity =
                        defaultState.yMouseSensitivity * sensScale;

                    // Agachado usa o estado Crouch como base, nao o Default.
                    vThirdPersonCameraState baseState =
                        name.Contains("crouch") && crouchState != null
                            ? crouchState
                            : defaultState;

                    if (state.rotationOffSet != baseState.rotationOffSet ||
                        Mathf.Abs(state.right - baseState.right) > 0.0001f)
                    {
                        if (!stateFixLogged.Contains(state.Name) && diagnosticLogConfig)
                        {
                            log.Msg(
                                "Disabling aim pull: state " + state.Name +
                                " rotOff=(" + state.rotationOffSet.x.ToString("0.###") +
                                "," + state.rotationOffSet.y.ToString("0.###") + "," +
                                state.rotationOffSet.z.ToString("0.###") + ") right=" +
                                state.right.ToString("0.###") + " -> matched to " +
                                baseState.Name + " rotOff=(" +
                                baseState.rotationOffSet.x.ToString("0.###") + "," +
                                baseState.rotationOffSet.y.ToString("0.###") + "," +
                                baseState.rotationOffSet.z.ToString("0.###") + ") right=" +
                                baseState.right.ToString("0.###"));
                            stateFixLogged.Add(state.Name);
                        }
                        state.rotationOffSet = baseState.rotationOffSet;
                        state.right = baseState.right;
                    }
                }
            }
            catch (Exception ex)
            {
                if (diagnosticLogConfig)
                    log.Error("Failed to disable the aim pull: " + ex.Message);
            }
        }

        public override void OnDeinitializeMelon()
        {
            if (harmony != null)
                harmony.UnpatchSelf();
        }

        // Com "alternar mira" ligado, o estado da mira segue o clique
        // (liga/desliga) em vez de exigir segurar o botao direito.
        private static void AimInputPostfix(vShooterMeleeInput __instance)
        {
            CheckMenuKeys();
            if (!toggleAimEnabled || __instance == null)
                return;

            try
            {
                if (__instance.isReloading || __instance.isEquipping)
                    return;
                __instance.isAimingByInput = toggleAimState;

                // AimInput already decided HUD/weapon aim from the
                // physical button this frame, so re-apply them from
                // the toggle state: otherwise the camera zooms but
                // the aim HUD and animation drop when the click ends.
                bool usingScope = false;
                System.Reflection.PropertyInfo scopeProp =
                    typeof(vShooterMeleeInput).GetProperty(
                        "isUsingScopeView",
                        System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Public);
                if (scopeProp != null)
                    usingScope = (bool)scopeProp.GetValue(__instance, null);

                if (__instance.controlAimCanvas != null && !usingScope)
                    __instance.controlAimCanvas.SetActiveAim(toggleAimState);

                if (__instance.shooterManager != null)
                {
                    bool weaponAim = toggleAimState && __instance.aimConditions;
                    bool weaponScope = toggleAimState && usingScope;
                    if (__instance.shooterManager.rWeapon != null)
                    {
                        __instance.shooterManager.rWeapon.SetActiveAim(weaponAim);
                        __instance.shooterManager.rWeapon.SetActiveScope(weaponScope);
                    }
                    if (__instance.shooterManager.lWeapon != null)
                    {
                        __instance.shooterManager.lWeapon.SetActiveAim(weaponAim);
                        __instance.shooterManager.lWeapon.SetActiveScope(weaponScope);
                    }
                }
            }
            catch
            {
                // Se algo mudar numa atualizacao do jogo, nao quebra o resto.
            }
        }

        private static readonly System.Collections.Generic.Dictionary<object, string>
            ActionNames = new System.Collections.Generic.Dictionary<object, string>();
        private static readonly System.Collections.Generic.HashSet<string>
            LoggedActionNames = new System.Collections.Generic.HashSet<string>();

        private static string GetActionName(object action)
        {
            if (action == null)
                return null;
            string cached;
            if (ActionNames.TryGetValue(action, out cached))
                return cached;
            string name = null;
            try
            {
                System.Reflection.PropertyInfo nameProp =
                    action.GetType().GetProperty("name");
                if (nameProp != null)
                    name = nameProp.GetValue(action, null) as string;
            }
            catch
            {
            }
            ActionNames[action] = name;
            if (name != null && LoggedActionNames.Add(name) &&
                diagnosticLogConfig && log != null)
                log.Msg("Input action seen: " + name);
            return name;
        }

        private static bool IsAimAction(object action)
        {
            return GetActionName(action) == "Aim";
        }

        private static KeyBinding BindingForAction(string actionName)
        {
            if (actionName == null)
                return null;
            foreach (KeyBinding binding in Bindings)
                if (binding.ActionName == actionName &&
                    binding.CustomKey != binding.OriginalKey)
                    return binding;
            return null;
        }

        private static bool IsVirtualKeyDown(int virtualKey)
        {
            try
            {
                return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
            }
            catch
            {
                return false;
            }
        }

        private static void UpdateBindingEdges(KeyBinding binding)
        {
            int frame = Time.frameCount;
            if (binding.EdgeFrame == frame)
                return;
            bool down = IsVirtualKeyDown(binding.CustomKey);
            binding.EdgePressed = down && !binding.WasDown;
            binding.EdgeReleased = !down && binding.WasDown;
            binding.WasDown = down;
            binding.EdgeFrame = frame;
        }

        private static void AimActionIsPressedPostfix(
            object __instance, ref bool __result)
        {
            string name = GetActionName(__instance);
            if (toggleAimEnabled && name == "Aim")
                __result = toggleAimState;
            KeyBinding binding = BindingForAction(name);
            if (binding != null)
                __result = IsVirtualKeyDown(binding.CustomKey);
            if (name == "SwitchWeapon" && scrollSwitchPulse)
                __result = true;
        }

        private static void AimActionWasReleasedPostfix(
            object __instance, ref bool __result)
        {
            string name = GetActionName(__instance);
            if (toggleAimEnabled && toggleAimState && name == "Aim")
                __result = false;
            KeyBinding binding = BindingForAction(name);
            if (binding != null)
            {
                UpdateBindingEdges(binding);
                __result = binding.EdgeReleased;
            }
        }

        private static void AimActionWasPressedPostfix(
            object __instance, ref bool __result)
        {
            string name = GetActionName(__instance);
            if (toggleAimEnabled && !toggleAimState && name == "Aim")
                __result = false;
            KeyBinding binding = BindingForAction(name);
            if (binding != null)
            {
                UpdateBindingEdges(binding);
                __result = binding.EdgePressed;
            }
            if (name == "SwitchWeapon" && scrollSwitchPulse)
            {
                __result = true;
                scrollSwitchPulse = false;
            }
        }

        private static void MoveReadValuePostfix(
            object __instance, ref Vector2 __result)
        {
            string name = GetActionName(__instance);
            if (name == null ||
                name.ToLowerInvariant().IndexOf("move") < 0)
                return;
            Vector2 value = __result;
            foreach (KeyBinding binding in Bindings)
            {
                if (binding.ActionName != null ||
                    binding.CustomKey == binding.OriginalKey)
                    continue;
                bool down = IsVirtualKeyDown(binding.CustomKey);
                if (binding.Name == "Move Forward")
                    value.y = down ? 1f : (value.y > 0f ? 0f : value.y);
                if (binding.Name == "Move Back")
                    value.y = down ? -1f : (value.y < 0f ? 0f : value.y);
                if (binding.Name == "Move Left")
                    value.x = down ? -1f : (value.x < 0f ? 0f : value.x);
                if (binding.Name == "Move Right")
                    value.x = down ? 1f : (value.x > 0f ? 0f : value.x);
            }
            __result = value;
        }

        public override void OnGUI()
        {
            if (!menuOpen)
                return;

            float w = 340f;
            float h = 210f;
            Rect rect = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            GUI.Box(rect, "Aim Fix - Extra Settings");

            float x = rect.x + 16f;
            float y = rect.y + 36f;

            bool newAimFix = GUI.Toggle(
                new Rect(x, y, w - 32f, 24f), aimFixEnabled,
                " No aim jump (aim stays on target)");
            if (newAimFix != aimFixEnabled)
            {
                aimFixEnabled = newAimFix;
                SaveOptions();
                if (aimFixEnabled)
                    ApplyAimStateFix();
            }
            y += 34f;

            bool newToggle = GUI.Toggle(
                new Rect(x, y, w - 32f, 24f), toggleAimEnabled,
                " Toggle aim (click to aim / click to release)");
            if (newToggle != toggleAimEnabled)
            {
                toggleAimEnabled = newToggle;
                toggleAimState = false;
                SaveOptions();
            }
            y += 44f;

            GUI.Label(new Rect(x, y, w - 32f, 44f),
                "F2 opens/closes this menu. Options are saved.\n" +
                "Turning off the aim fix applies after restarting the game.");
            y += 50f;

            if (GUI.Button(new Rect(x, y, 120f, 28f), "Close"))
                menuOpen = false;
        }

        private const string OptionsFileName = "AimFix.cfg";

        private static int lastMenuKeyFrame = -1;
        private static float lastMenuToggleTime = -10f;
        private static float lastAimToggleTime = -10f;
        private static float lastScrollTime = -10f;
        private static bool scrollSwitchPulse;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern void keybd_event(
            byte virtualKey, byte scanCode, uint flags, System.UIntPtr extraInfo);

        private static void PressTabKey()
        {
            SendVirtualKey(0x09, true);
            SendVirtualKey(0x09, false);
        }

        private static void SendVirtualKey(int virtualKey, bool down)
        {
            try
            {
                keybd_event((byte)virtualKey, 0, down ? 0u : 2u,
                    System.UIntPtr.Zero);
            }
            catch
            {
            }
        }

        private static float ReadMouseScrollY()
        {
            try
            {
                System.Type mouseType = System.Type.GetType(
                    "UnityEngine.InputSystem.Mouse, Unity.InputSystem");
                if (mouseType == null)
                    return 0f;
                object mouse = mouseType
                    .GetProperty("current",
                        System.Reflection.BindingFlags.Public |
                        System.Reflection.BindingFlags.Static)
                    .GetValue(null, null);
                if (mouse == null)
                    return 0f;
                object scroll = mouseType.GetProperty("scroll")
                    .GetValue(mouse, null);
                if (scroll == null)
                    return 0f;
                object value = scroll.GetType()
                    .GetMethod("ReadValue", System.Type.EmptyTypes)
                    .Invoke(scroll, null);
                if (value is Vector2)
                    return ((Vector2)value).y;
                return 0f;
            }
            catch
            {
                return 0f;
            }
        }

        // Called from OnUpdate and from gameplay patches, so the menu key
        // is checked even if one of those loops is not running.
        private static KeyBinding LegacyBindingFor(int keyCode)
        {
            // Unity KeyCode letters are lowercase ASCII (E = 101);
            // bindings store Windows virtual keys (E = 0x45).
            if (keyCode >= 97 && keyCode <= 122)
                keyCode -= 32;
            foreach (KeyBinding binding in Bindings)
            {
                if ((binding.Name == "Interact" ||
                     binding.Name == "Scanner") &&
                    binding.OriginalKey == keyCode &&
                    binding.CustomKey != binding.OriginalKey)
                    return binding;
            }
            return null;
        }

        private static bool LegacyEdge(KeyBinding binding, bool downEdge)
        {
            bool down = IsVirtualKeyDown(binding.CustomKey);
            bool result = downEdge
                ? down && !binding.WasDown
                : !down && binding.WasDown;
            if (binding.EdgeFrame != Time.frameCount)
            {
                binding.EdgeFrame = Time.frameCount;
                binding.EdgePressed = down && !binding.WasDown;
                binding.EdgeReleased = !down && binding.WasDown;
                binding.WasDown = down;
            }
            return downEdge ? binding.EdgePressed : binding.EdgeReleased;
        }

        private static void LegacyGetKeyDownPostfix(
            object __0, ref bool __result)
        {
            KeyBinding binding = LegacyBindingFor(Convert.ToInt32(__0));
            if (binding != null)
                __result = LegacyEdge(binding, true);
        }

        private static void LegacyGetKeyPostfix(
            object __0, ref bool __result)
        {
            KeyBinding binding = LegacyBindingFor(Convert.ToInt32(__0));
            if (binding != null)
                __result = IsVirtualKeyDown(binding.CustomKey);
        }

        private static void LegacyGetKeyUpPostfix(
            object __0, ref bool __result)
        {
            KeyBinding binding = LegacyBindingFor(Convert.ToInt32(__0));
            if (binding != null)
                __result = LegacyEdge(binding, false);
        }

        private static int LegacyStringKeyCode(object value)
        {
            string text = value as string;
            if (string.IsNullOrEmpty(text) || text.Length != 1)
                return -1;
            return char.ToUpperInvariant(text[0]);
        }

        private static void LegacyGetKeyDownPostfixString(
            object __0, ref bool __result)
        {
            KeyBinding binding = LegacyBindingFor(
                LegacyStringKeyCode(__0));
            if (binding != null)
                __result = LegacyEdge(binding, true);
        }

        private static void LegacyGetKeyPostfixString(
            object __0, ref bool __result)
        {
            KeyBinding binding = LegacyBindingFor(
                LegacyStringKeyCode(__0));
            if (binding != null)
                __result = IsVirtualKeyDown(binding.CustomKey);
        }

        private static void LegacyGetKeyUpPostfixString(
            object __0, ref bool __result)
        {
            KeyBinding binding = LegacyBindingFor(
                LegacyStringKeyCode(__0));
            if (binding != null)
                __result = LegacyEdge(binding, false);
        }

        private static KeyBinding ButtonBindingFor(object control)
        {
            try
            {
                System.Reflection.PropertyInfo nameProp =
                    control.GetType().GetProperty("name");
                string name = nameProp != null
                    ? nameProp.GetValue(control, null) as string
                    : null;
                if (name == "e")
                    return LegacyBindingFor(0x45);
                if (name == "c")
                    return LegacyBindingFor(0x43);
            }
            catch
            {
            }
            return null;
        }

        private static void ButtonPressedPostfix(
            object __instance, ref bool __result)
        {
            KeyBinding binding = ButtonBindingFor(__instance);
            if (binding != null)
                __result = LegacyEdge(binding, true);
        }

        private static void ButtonIsPressedPostfix(
            object __instance, ref bool __result)
        {
            KeyBinding binding = ButtonBindingFor(__instance);
            if (binding != null)
                __result = IsVirtualKeyDown(binding.CustomKey);
        }

        private static void ButtonReleasedPostfix(
            object __instance, ref bool __result)
        {
            KeyBinding binding = ButtonBindingFor(__instance);
            if (binding != null)
                __result = LegacyEdge(binding, false);
        }

        private static float lastDodgeTime = -10f;
        private static float dashUntilTime = -10f;
        private static float dashOriginalSpeedMultiplier = 1f;
        private static vThirdPersonController dashController;
        private static bool dashWasSprinting;
        private static bool dodgeProbeLogged;
        private static vThirdPersonController rollController;
        private static float rollStartTime = -10f;

        // Dodge: the game ships with the template's full roll system
        // (isRolling, roll speed, no-damage-while-rolling) but the roll
        // input method is empty, so nothing ever triggers it. We call
        // the game's own Roll() when the animator has a Roll state;
        // otherwise we fall back to a short dash burst.
        private static float GetMotorFloat(vThirdPersonController cc,
            string fieldName)
        {
            try
            {
                FieldInfo field = typeof(vThirdPersonMotor).GetField(
                    fieldName, BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.Instance);
                return field != null ? (float)field.GetValue(cc) : 0f;
            }
            catch
            {
                return 0f;
            }
        }

        private static void SetMotorFloat(vThirdPersonController cc,
            string fieldName, float value)
        {
            try
            {
                FieldInfo field = typeof(vThirdPersonMotor).GetField(
                    fieldName, BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                    field.SetValue(cc, value);
            }
            catch
            {
            }
        }

        private static void CheckDodge()
        {
            // Restore speed after a fallback dash burst.
            if (dashController != null &&
                Time.realtimeSinceStartup >= dashUntilTime)
            {
                dashController.speedMultiplier = dashOriginalSpeedMultiplier;
                dashController.isSprinting = dashWasSprinting;
                dashController = null;
            }
            else if (dashController != null)
            {
                // Let the game's own animator code play the sprint
                // animation: we only feed it the sprinting state,
                // never touch the Animator directly (that locked
                // the camera).
                dashController.isSprinting = true;
            }

            KeyBinding dodge = null;
            foreach (KeyBinding binding in Bindings)
                if (binding.Name == "Dodge / Dash")
                    dodge = binding;
            if (dodge != null && dodge.CustomKey == 0x12)
                dodge.CustomKey = 0x05; // Alt locked the camera; use Mouse 4
            if (dodge == null || !WasVirtualKeyPressed(dodge.CustomKey))
                return;
            if (Time.realtimeSinceStartup - lastDodgeTime < 0.7f)
                return;

            try
            {
                vShooterMeleeInput input = instance != null
                    ? instance.shooterInput
                    : null;
                if (input == null)
                    input = UnityEngine.Object
                        .FindObjectOfType<vShooterMeleeInput>();
                if (input == null || input.cc == null)
                {
                    if (log != null)
                        log.Msg("Dodge: player controller not found.");
                    return;
                }

                vThirdPersonController cc = input.cc;
                float staminaCost = cc.rollStamina * 6f;
                if (staminaCost <= 0f)
                    staminaCost = cc.maxStamina * 0.2f;
                if (GetMotorFloat(cc, "currentStamina") <= staminaCost)
                {
                    if (log != null)
                        log.Msg("Dodge: not enough stamina (" +
                            GetMotorFloat(cc, "currentStamina") + "/" + cc.maxStamina +
                            ", cost " + staminaCost + ").");
                    return;
                }
                cc.ReduceStamina(staminaCost, false);
                SetMotorFloat(cc, "currentStaminaRecoveryDelay", 1f);
                lastDodgeTime = Time.realtimeSinceStartup;

                // The game's Roll state is unfinished and locks the
                // camera, so the dodge is a dash burst instead:
                // speed multiplier plus a velocity impulse in the
                // movement direction (or facing, when standing).
                dashController = cc;
                dashWasSprinting = cc.isSprinting;
                cc.isSprinting = true;
                dashOriginalSpeedMultiplier = cc.speedMultiplier;
                cc.speedMultiplier = dashOriginalSpeedMultiplier * 3f;
                dashUntilTime = Time.realtimeSinceStartup + 0.3f;
                try
                {
                    Rigidbody body = cc.GetComponent<Rigidbody>();
                    Vector3 dir = cc.moveDirection;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f)
                        dir = cc.transform.forward;
                    dir.Normalize();
                    if (body != null)
                    {
                        float before = new Vector3(body.velocity.x, 0f,
                            body.velocity.z).magnitude;
                        body.velocity = new Vector3(
                            dir.x * 11f, body.velocity.y, dir.z * 11f);
                        if (log != null)
                            log.Msg("Dodge: speed before=" + before +
                                " m/s, dash=11 m/s for 0.3s.");
                    }
                }
                catch
                {
                }
                if (log != null)
                    log.Msg("Dodge: dash burst.");
            }
            catch (Exception ex)
            {
                if (log != null)
                    log.Error("Dodge failed: " + ex.Message);
            }
        }

        private static void CheckMenuKeys()
        {
            if (Time.frameCount == lastMenuKeyFrame)
                return;
            lastMenuKeyFrame = Time.frameCount;

            if (WasVirtualKeyPressed(0x71) ||   // F2
                WasVirtualKeyPressed(0x75) ||   // F6
                WasVirtualKeyPressed(0x2D) ||   // Insert
                WasVirtualKeyPressed(0x24) ||   // Home
                WasKeyPressedThisFrame("f2Key") ||
                Input.GetKeyDown(KeyCode.F2))
            {
                // The same press can be seen by two input sources a frame
                // apart; ignore repeats so the menu does not open and
                // close again instantly.
                if (Time.realtimeSinceStartup - lastMenuToggleTime < 0.35f)
                    return;
                lastMenuToggleTime = Time.realtimeSinceStartup;

                menuOpen = !menuOpen;
                if (diagnosticLogConfig && log != null)
                    log.Msg("Aim Fix menu " + (menuOpen ? "opened." : "closed."));
                SyncMenuUI();
                return;
            }

            if (menuOpen)
            {
                int rowCount = 9 + Bindings.Length;

                if (capturingKey)
                {
                    int[] mouseButtons = { 0x05, 0x06, 0x04, 0x01, 0x02 };
                    foreach (int vk in mouseButtons)
                    {
                        if (WasVirtualKeyPressed(vk))
                        {
                            Bindings[menuSelectedRow - 9].CustomKey = vk;
                            capturingKey = false;
                            if (diagnosticLogConfig && log != null)
                                log.Msg("Remapped " +
                                    Bindings[menuSelectedRow - 9].Name +
                                    " to " + KeyName(vk) + ".");
                            SaveOptions();
                            RefreshMenuText();
                            return;
                        }
                    }
                    for (int vk = 0x08; vk <= 0xFE; vk++)
                    {
                        if (vk == 0x71) // F2 keeps closing the menu
                            continue;
                        if (WasVirtualKeyPressed(vk))
                        {
                            Bindings[menuSelectedRow - 9].CustomKey = vk;
                            capturingKey = false;
                            if (diagnosticLogConfig && log != null)
                                log.Msg("Remapped " +
                                    Bindings[menuSelectedRow - 9].Name +
                                    " to " + KeyName(vk) + ".");
                            SaveOptions();
                            RefreshMenuText();
                            break;
                        }
                    }
                    return;
                }

                if (WasVirtualKeyPressed(0x26)) // Up
                {
                    menuSelectedRow =
                        (menuSelectedRow + rowCount - 1) % rowCount;
                    RefreshMenuText();
                }
                if (WasVirtualKeyPressed(0x28)) // Down
                {
                    menuSelectedRow = (menuSelectedRow + 1) % rowCount;
                    RefreshMenuText();
                }
                int adjust = 0;
                if (WasVirtualKeyPressed(0x25)) // Left arrow
                    adjust = -1;
                if (WasVirtualKeyPressed(0x27)) // Right arrow
                    adjust = 1;
                if (adjust != 0)
                {
                    if (menuSelectedRow == 2)
                        freeSensitivityPercent = Mathf.Clamp(
                            freeSensitivityPercent + adjust, 1, 300);
                    else if (menuSelectedRow == 3)
                        aimSensitivityPercent = Mathf.Clamp(
                            aimSensitivityPercent + adjust, 1, 200);
                    else if (menuSelectedRow == 4)
                        freeCameraFovOffset = Mathf.Clamp(
                            freeCameraFovOffset + adjust, -20, 50);
                    else if (menuSelectedRow == 5)
                        aimFovOffset = Mathf.Clamp(
                            aimFovOffset + adjust, -20, 50);
                    else if (menuSelectedRow == 6)
                        cameraHeightPercent = Mathf.Clamp(
                            cameraHeightPercent + adjust * 5, 50, 200);
                    else if (menuSelectedRow == 7)
                        cameraAngleOffset = Mathf.Clamp(
                            cameraAngleOffset + adjust, -20, 20);
                    else if (menuSelectedRow == 8)
                        cameraSideOffset = Mathf.Clamp(
                            cameraSideOffset + adjust * 5, -100, 100);
                    SaveOptions();
                    RefreshMenuText();
                    if (instance != null)
                        instance.ApplyAimStateFix();
                }
                if (WasVirtualKeyPressed(0x0D)) // Enter
                {
                    if (menuSelectedRow == 0)
                    {
                        toggleAimEnabled = !toggleAimEnabled;
                        toggleAimState = false;
                        SaveOptions();
                    }
                    else if (menuSelectedRow == 1)
                    {
                        scrollWeaponEnabled = !scrollWeaponEnabled;
                        SaveOptions();
                    }
                    else if (menuSelectedRow >= 9)
                    {
                        capturingKey = true;
                    }
                    RefreshMenuText();
                }
                return;
            }

            // Remapped keys send the game's original key.
            foreach (KeyBinding binding in Bindings)
            {
                if (binding.CustomKey == binding.OriginalKey ||
                    binding.Name == "Dodge / Dash")
                    continue;
                bool down = false;
                try
                {
                    down = (GetAsyncKeyState(binding.CustomKey) & 0x8000) != 0;
                }
                catch
                {
                }
                if (down && !binding.SentDown)
                {
                    binding.SentDown = true;
                    SendVirtualKey(binding.OriginalKey, true);
                    if (diagnosticLogConfig && log != null)
                        log.Msg("Remap sending " + binding.Name +
                            " (" + KeyName(binding.OriginalKey) + ").");
                }
                else if (!down && binding.SentDown)
                {
                    binding.SentDown = false;
                    SendVirtualKey(binding.OriginalKey, false);
                }
            }

            // Scroll wheel switches weapon (same as Tab), up or down.
            if (scrollWeaponEnabled)
            {
                float scrollY = ReadMouseScrollY();
                if (Mathf.Abs(scrollY) > 0.01f &&
                    Time.realtimeSinceStartup - lastScrollTime >= 0.25f)
                {
                    lastScrollTime = Time.realtimeSinceStartup;
                    scrollSwitchPulse = true;
                    if (diagnosticLogConfig && log != null)
                        log.Msg("Scroll weapon switch.");
                }
            }

            CheckDodge();

            // Toggle aim: each right click switches aiming on/off.
            // Checked here because this runs from the gameplay loops;
            // the mod update loop does not run reliably in this game.
            if (toggleAimEnabled &&
                (WasVirtualKeyPressed(0x02) ||
                 WasMouseButtonPressedThisFrame("rightButton") ||
                 Input.GetMouseButtonDown(1)))
            {
                if (Time.realtimeSinceStartup - lastAimToggleTime < 0.35f)
                    return;
                lastAimToggleTime = Time.realtimeSinceStartup;
                toggleAimState = !toggleAimState;
                if (diagnosticLogConfig && log != null)
                    log.Msg("Toggle aim state: " +
                        (toggleAimState ? "aiming." : "released."));
            }
        }

        // The game's IMGUI does not draw for mods, so the menu is a uGUI
        // canvas built at runtime through reflection (no compile-time
        // reference to UnityEngine.UI). Options are toggled with keys
        // 1 and 2 while the menu is open, so no mouse/EventSystem needed.
        private static GameObject menuCanvasObject;
        private static object menuTextComponent;

        private static void SyncMenuUI()
        {
            try
            {
                if (menuCanvasObject == null && menuOpen)
                    BuildMenuUI();
                if (menuCanvasObject != null)
                {
                    menuCanvasObject.SetActive(menuOpen);
                    if (menuOpen)
                        RefreshMenuText();
                }
            }
            catch (System.Exception ex)
            {
                if (log != null)
                    log.Error("Aim Fix menu UI failed: " + ex.Message);
            }
        }

        private static void SetProp(object target, string name, object value)
        {
            System.Reflection.PropertyInfo prop =
                target.GetType().GetProperty(name);
            if (prop != null)
                prop.SetValue(target, value, null);
        }

        private static void BuildMenuUI()
        {
            System.Type canvasType = System.Type.GetType(
                "UnityEngine.Canvas, UnityEngine.UIModule");
            System.Type scalerType = System.Type.GetType(
                "UnityEngine.UI.CanvasScaler, UnityEngine.UI");
            System.Type imageType = System.Type.GetType(
                "UnityEngine.UI.Image, UnityEngine.UI");
            System.Type textType = System.Type.GetType(
                "UnityEngine.UI.Text, UnityEngine.UI");
            if (canvasType == null || imageType == null || textType == null)
            {
                if (log != null)
                    log.Error("Aim Fix menu UI: uGUI types not found.");
                return;
            }

            menuCanvasObject = new GameObject("AimFixMenuCanvas");
            UnityEngine.Object.DontDestroyOnLoad(menuCanvasObject);
            object canvas = menuCanvasObject.AddComponent(canvasType);
            SetProp(canvas, "renderMode", RenderMode.ScreenSpaceOverlay);
            SetProp(canvas, "sortingOrder", 999);
            if (scalerType != null)
                menuCanvasObject.AddComponent(scalerType);

            GameObject panel = new GameObject("Panel");
            panel.transform.SetParent(menuCanvasObject.transform, false);
            object image = panel.AddComponent(imageType);
            SetProp(image, "color", new Color(0f, 0f, 0f, 0.85f));
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(560f, 770f);
            panelRect.anchoredPosition = Vector2.zero;

            GameObject label = new GameObject("Label");
            label.transform.SetParent(panel.transform, false);
            menuTextComponent = label.AddComponent(textType);
            Font font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (font != null)
                SetProp(menuTextComponent, "font", font);
            SetProp(menuTextComponent, "fontSize", 18);
            SetProp(menuTextComponent, "color", Color.white);
            RectTransform labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(20f, 16f);
            labelRect.offsetMax = new Vector2(-20f, -16f);

            if (log != null)
                log.Msg("Aim Fix menu UI built.");
        }

        private static void RefreshMenuText()
        {
            if (menuTextComponent == null)
                return;
            string Mark(int row)
            {
                return menuSelectedRow == row ? "> " : "  ";
            }

            string text =
                "Aim Fix - Extra Settings\n" +
                "No aim jump: always ON\n\n" +
                Mark(0) + "Toggle aim: " +
                (toggleAimEnabled ? "ON" : "OFF") + "\n" +
                Mark(1) + "Mouse wheel switches weapon: " +
                (scrollWeaponEnabled ? "ON" : "OFF") + "\n" +
                Mark(2) + "Free camera sensitivity: " +
                freeSensitivityPercent + "%\n" +
                Mark(3) + "Aim sensitivity: " +
                aimSensitivityPercent + "%\n" +
                Mark(4) + "Free camera FOV: " +
                (freeCameraFovOffset >= 0 ? "+" : "") + freeCameraFovOffset + "\n" +
                Mark(5) + "Aim FOV: " +
                (aimFovOffset >= 0 ? "+" : "") + aimFovOffset + "\n" +
                Mark(6) + "Camera height: " + cameraHeightPercent + "%\n" +
                Mark(7) + "Camera angle: " +
                (cameraAngleOffset >= 0 ? "+" : "") + cameraAngleOffset + " deg\n" +
                Mark(8) + "Camera side (left/right): " +
                (cameraSideOffset >= 0 ? "+" : "") +
                (cameraSideOffset / 100f).ToString("0.00") + "\n\n" +
                "Key remapping:\n";
            for (int i = 0; i < Bindings.Length; i++)
            {
                text += Mark(9 + i) + Bindings[i].Name + ": " +
                    (capturingKey && menuSelectedRow == 9 + i
                        ? "press a key..."
                        : KeyName(Bindings[i].CustomKey)) + "\n";
            }
            text += "\nUp/Down select, Enter changes, " +
                "Left/Right adjusts. F2 closes." +
                "\nNote: Interact and Scanner remapping is" +
                "\ncurrently bugged and does not work yet.";
            SetProp(menuTextComponent, "text", text);
        }

        // Direct Win32 key polling: the game's input setup does not
        // deliver F2 / right click to the mod through Unity input.
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);

        private static readonly System.Collections.Generic.Dictionary<int, bool>
            VirtualKeyWasDown = new System.Collections.Generic.Dictionary<int, bool>();

        private static bool WasVirtualKeyPressed(int virtualKey)
        {
            try
            {
                bool down = (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
                bool wasDown;
                VirtualKeyWasDown.TryGetValue(virtualKey, out wasDown);
                VirtualKeyWasDown[virtualKey] = down;
                return down && !wasDown;
            }
            catch
            {
                return false;
            }
        }

        private static void LoadOptions()
        {
            try
            {
                if (!System.IO.File.Exists(OptionsFileName))
                    return;
                foreach (string line in System.IO.File.ReadAllLines(OptionsFileName))
                {
                    string[] parts = line.Split('=');
                    if (parts.Length != 2)
                        continue;
                    string key = parts[0].Trim();
                    string value = parts[1].Trim();
                    if (key == "NoAimJump")
                        aimFixEnabled = true; // always on
                    if (key == "ToggleAim")
                        toggleAimEnabled = value == "1" || value.ToLower() == "true";
                    if (key == "ScrollWeapon")
                        scrollWeaponEnabled = value == "1" || value.ToLower() == "true";
                    if (key.StartsWith("Remap"))
                    {
                        int parsedKey;
                        if (int.TryParse(value, out parsedKey))
                        {
                            foreach (KeyBinding binding in Bindings)
                                if (key == "Remap" + binding.Name.Replace(" ", ""))
                                    binding.CustomKey = parsedKey;
                        }
                    }
                    if (key == "FreeCameraFovOffset")
                    {
                        int parsed;
                        if (int.TryParse(value, out parsed))
                            freeCameraFovOffset = Mathf.Clamp(parsed, -20, 50);
                    }
                    if (key == "AimFovOffset")
                    {
                        int parsed;
                        if (int.TryParse(value, out parsed))
                            aimFovOffset = Mathf.Clamp(parsed, -20, 50);
                    }
                    if (key == "CameraHeightPercent")
                    {
                        int parsed;
                        if (int.TryParse(value, out parsed))
                            cameraHeightPercent = Mathf.Clamp(parsed, 50, 200);
                    }
                    if (key == "CameraAngleOffset")
                    {
                        int parsed;
                        if (int.TryParse(value, out parsed))
                            cameraAngleOffset = Mathf.Clamp(parsed, -20, 20);
                    }
                    if (key == "CameraSideOffset")
                    {
                        int parsed;
                        if (int.TryParse(value, out parsed))
                            cameraSideOffset = Mathf.Clamp(parsed, -100, 100);
                    }
                    if (key == "FreeSensitivity")
                    {
                        int parsed;
                        if (int.TryParse(value, out parsed))
                            freeSensitivityPercent =
                                Mathf.Clamp(parsed, 1, 300);
                    }
                    if (key == "AimSensitivity")
                    {
                        int parsed;
                        if (int.TryParse(value, out parsed))
                            aimSensitivityPercent = Mathf.Clamp(parsed, 1, 200);
                    }
                }
            }
            catch
            {
            }
        }

        private static void SaveOptions()
        {
            try
            {
                System.IO.File.WriteAllText(
                    OptionsFileName,
                    "NoAimJump=" + (aimFixEnabled ? "1" : "0") + "\n" +
                    "ToggleAim=" + (toggleAimEnabled ? "1" : "0") + "\n" +
                    "ScrollWeapon=" + (scrollWeaponEnabled ? "1" : "0") + "\n" +
                    "AimSensitivity=" + aimSensitivityPercent + "\n" +
                    "FreeSensitivity=" + freeSensitivityPercent + "\n" +
                    "FreeCameraFovOffset=" + freeCameraFovOffset + "\n" +
                    "AimFovOffset=" + aimFovOffset + "\n" +
                    "CameraHeightPercent=" + cameraHeightPercent + "\n" +
                    "CameraAngleOffset=" + cameraAngleOffset + "\n" +
                    "CameraSideOffset=" + cameraSideOffset + "\n" +
                    RemapConfigText());
            }
            catch
            {
            }
        }

        private static string RemapConfigText()
        {
            string text = "";
            foreach (KeyBinding binding in Bindings)
                text += "Remap" + binding.Name.Replace(" ", "") + "=" +
                    binding.CustomKey + "\n";
            return text;
        }

        private static bool WasKeyPressedThisFrame(string keyProperty)
        {
            try
            {
                Type keyboardType = Type.GetType(
                    "UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
                if (keyboardType == null)
                    return false;
                object keyboard = keyboardType
                    .GetProperty("current", BindingFlags.Public | BindingFlags.Static)
                    .GetValue(null, null);
                if (keyboard == null)
                    return false;
                object key = keyboardType.GetProperty(keyProperty).GetValue(keyboard, null);
                if (key == null)
                    return false;
                object pressed = key.GetType().GetProperty("wasPressedThisFrame")
                    .GetValue(key, null);
                return pressed is bool && (bool)pressed;
            }
            catch
            {
                return false;
            }
        }

        private static bool WasMouseButtonPressedThisFrame(string buttonProperty)
        {
            try
            {
                Type mouseType = Type.GetType(
                    "UnityEngine.InputSystem.Mouse, Unity.InputSystem");
                if (mouseType == null)
                    return false;
                object mouse = mouseType
                    .GetProperty("current", BindingFlags.Public | BindingFlags.Static)
                    .GetValue(null, null);
                if (mouse == null)
                    return false;
                object button = mouseType.GetProperty(buttonProperty)
                    .GetValue(mouse, null);
                if (button == null)
                    return false;
                object pressed = button.GetType().GetProperty("wasPressedThisFrame")
                    .GetValue(button, null);
                return pressed is bool && (bool)pressed;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsAiming()
        {
            if (instance == null || instance.shooterInput == null)
                return false;

            try
            {
                return instance.shooterInput.isAimingByInput || instance.shooterInput.IsAiming;
            }
            catch
            {
                return false;
            }
        }

        private static CameraTrack GetTrack(vThirdPersonCamera camera)
        {
            CameraTrack track;
            if (!Tracks.TryGetValue(camera, out track))
            {
                track = new CameraTrack();
                Tracks[camera] = track;
            }
            return track;
        }

        private static bool LooksLikeAimState(string stateName)
        {
            if (string.IsNullOrEmpty(stateName))
                return false;

            return stateName.IndexOf("aim", StringComparison.OrdinalIgnoreCase) >= 0
                || stateName.IndexOf("scope", StringComparison.OrdinalIgnoreCase) >= 0
                || stateName.IndexOf("zoom", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ChangeStatePrefix(vThirdPersonCamera __instance, string __0)
        {
            if (!enabledConfig || __instance == null)
                return;

            string oldState = __instance.currentStateName;
            string newState = __0;
            if (string.Equals(oldState, newState, StringComparison.Ordinal))
                return;

            CameraTrack track = GetTrack(__instance);
            bool aiming = IsAiming();

            // Ao apertar o botao direito, o estado muda para Aiming/customizado.
            // Ao soltar, IsAiming ja pode estar falso, mas track.Active continua
            // verdadeiro ate a camera terminar de voltar ao estado normal.
            if (!aiming && !track.Active && !LooksLikeAimState(newState))
                return;

            if (!track.TransitionPending)
            {
                track.AccumulatedMouseX = 0f;
                track.AccumulatedMouseY = 0f;
            }

            track.Active = true;
            track.TransitionPending = true;
            track.TransitionFrom = oldState;
            track.TransitionTo = newState;
            if (instance != null)
                instance.ApplyAimStateFixToCamera(__instance);
            track.TransitionStartTime = Time.unscaledTime;
            track.AccumulatedMouseX = 0f;
            track.AccumulatedMouseY = 0f;
            CaptureReferencePoint(__instance, track);

            if (diagnosticLogConfig)
            {
                log.Msg(
                    "Camera transition: " + (oldState ?? "(none)") +
                    " -> " + (newState ?? "(none)") +
                    " | aiming=" + aiming);
            }
        }

        private static void CameraMovementPostfix(vThirdPersonCamera __instance)
        {
            CheckMenuKeys();
            if (!enabledConfig || __instance == null)
                return;

            if (__instance.currentState == null || __instance.lerpState == null)
                return;

            CameraTrack track = GetTrack(__instance);
            GeometrySnapshot current = CaptureGeometry(__instance);

            if (track.Previous == null)
            {
                track.Previous = current;
                return;
            }

            bool aiming = IsAiming();
            if (aiming && !track.Active)
            {
                // Protecao caso a troca de estado tenha acontecido antes de o
                // plugin encontrar o controle do jogador.
                track.Active = true;
                track.TransitionPending = true;
                track.TransitionFrom = "(detected while aiming)";
                track.TransitionTo = __instance.currentStateName;
                track.AccumulatedMouseX = 0f;
                track.AccumulatedMouseY = 0f;
            }

            bool freeDirectional = (int)__instance.lerpState.cameraMode == 0;
            bool hasLockTarget = __instance.lockTarget != null;

            if (false && track.Active && track.TransitionPending && freeDirectional && !hasLockTarget &&
                GeometryChanged(track.Previous, current))
            {
                CompensateGeometryChange(__instance, track, track.Previous, current);
                if (track.HasReference)
                    PreserveReferencePoint(__instance, track, current);
            }

            track.Previous = current;

            if (track.Active && track.TransitionPending &&
                (IsSettled(__instance, current) ||
                 Time.unscaledTime - track.TransitionStartTime > 1.2f))
            {
                if (diagnosticLogConfig)
                {
                    log.Msg(
                        "Transition finished: " + (track.TransitionFrom ?? "(none)") +
                        " -> " + (track.TransitionTo ?? "(none)") +
                        " | compensacao total mouseX=" +
                        track.AccumulatedMouseX.ToString("0.###") +
                        " degrees, mouseY=" +
                        track.AccumulatedMouseY.ToString("0.###") + " degrees");
                }

                track.TransitionPending = false;
                track.HasReference = false;
                track.AccumulatedMouseX = 0f;
                track.AccumulatedMouseY = 0f;

                // Se nao esta mais mirando e a volta ja terminou, as proximas
                // trocas comuns de camera (correr, agachar etc.) nao sao alteradas.
                if (!aiming)
                    track.Active = false;
            }
        }

        private static GeometrySnapshot CaptureGeometry(vThirdPersonCamera camera)
        {
            return new GeometrySnapshot
            {
                Forward = camera.currentState.forward,
                Right = camera.currentState.right,
                SwitchRight = GetFloatProperty(CurrentSwitchRightGetter, camera, 1f),
                RotationOffset = camera.currentState.rotationOffSet
            };
        }

        private static bool GeometryChanged(GeometrySnapshot a, GeometrySnapshot b)
        {
            const float epsilon = 0.000001f;
            return Mathf.Abs(a.Forward - b.Forward) > epsilon
                || Mathf.Abs(a.Right - b.Right) > epsilon
                || Mathf.Abs(a.SwitchRight - b.SwitchRight) > epsilon
                || (a.RotationOffset - b.RotationOffset).sqrMagnitude > epsilon * epsilon;
        }

        private static bool IsSettled(vThirdPersonCamera camera, GeometrySnapshot current)
        {
            const float epsilon = 0.0005f;
            float targetSwitchRight = GetFloatProperty(SwitchRightGetter, camera, current.SwitchRight);

            return Mathf.Abs(camera.currentState.forward - camera.lerpState.forward) <= epsilon
                && Mathf.Abs(camera.currentState.right - camera.lerpState.right) <= epsilon
                && (camera.currentState.rotationOffSet - camera.lerpState.rotationOffSet).magnitude <= epsilon
                && Mathf.Abs(camera.currentState.height - camera.lerpState.height) <= 0.01f
                && Mathf.Abs(camera.currentState.defaultDistance - camera.lerpState.defaultDistance) <= 0.01f
                && Mathf.Abs(camera.currentState.fov - camera.lerpState.fov) <= 0.1f
                && Mathf.Abs(current.SwitchRight - targetSwitchRight) <= epsilon;
        }

        private static float GetFloatProperty(MethodInfo getter, object instance, float fallback)
        {
            if (getter == null)
                return fallback;

            try
            {
                object value = getter.Invoke(instance, null);
                return value is float ? (float)value : fallback;
            }
            catch
            {
                return fallback;
            }
        }


        private static void CaptureReferencePoint(vThirdPersonCamera camera, CameraTrack track)
        {
            track.HasReference = false;
            try
            {
                Transform camTransform = camera.targetCamera != null
                    ? camera.targetCamera.transform
                    : camera.transform;
                Vector3 origin = camTransform.position;
                Vector3 forward = camTransform.forward;

                float bestDistance = float.MaxValue;
                Vector3 bestPoint = origin + forward * 50f;
                RaycastHit[] hits = Physics.RaycastAll(
                    origin, forward, 200f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    // Ignora o proprio personagem, colado na camera.
                    if (hits[i].distance > 2f && hits[i].distance < bestDistance)
                    {
                        bestDistance = hits[i].distance;
                        bestPoint = hits[i].point;
                    }
                }

                track.ReferencePoint = bestPoint;
                track.ReferenceDistance = bestDistance == float.MaxValue
                    ? 50f
                    : bestDistance;
                track.HasReference = true;
                track.PreviousOrigin = origin;
                track.PreviousDesiredPitchYaw = PitchYawOfDirection(forward);
                track.HasPreviousOrigin = true;

                if (diagnosticLogConfig)
                {
                    log.Msg(
                        "Reference point at " +
                        track.ReferenceDistance.ToString("0.0") + "m | current state: " +
                        DescribeState(camera.currentState) + " | destino: " +
                        DescribeState(camera.lerpState));
                }
            }
            catch (Exception ex)
            {
                if (diagnosticLogConfig)
                    log.Error("Failed to capture reference point: " + ex.Message);
            }
        }

        private static string DescribeState(vThirdPersonCameraState state)
        {
            if (state == null)
                return "(none)";
            return state.Name +
                " forward=" + state.forward.ToString("0.###") +
                " right=" + state.right.ToString("0.###") +
                " height=" + state.height.ToString("0.###") +
                " dist=" + state.defaultDistance.ToString("0.###") +
                " fov=" + state.fov.ToString("0.#") +
                " rotOff=(" + state.rotationOffSet.x.ToString("0.###") + "," +
                state.rotationOffSet.y.ToString("0.###") + "," +
                state.rotationOffSet.z.ToString("0.###") + ")";
        }

        // A direcao central quase nao muda entre Default e Aiming; o que muda
        // e a posicao da camera (altura, distancia, ombro) e o FOV. Por isso
        // preservamos o PONTO mirado: ajustamos mouseX/mouseY para o raio
        // central continuar passando pelo ponto capturado no inicio da
        // transicao, mesmo com a camera se movendo.
        private static void PreserveReferencePoint(
            vThirdPersonCamera camera,
            CameraTrack track,
            GeometrySnapshot current)
        {
            if (MouseXField == null || MouseYField == null)
                return;

            float originalMouseX = (float)MouseXField.GetValue(camera);
            float originalMouseY = (float)MouseYField.GetValue(camera);
            Vector2 offsetMouse = camera.offsetMouse;

            Vector3 pivot = CurrentCPosField != null
                ? (Vector3)CurrentCPosField.GetValue(camera)
                : camera.transform.position;
            float distance = DistanceField != null
                ? (float)DistanceField.GetValue(camera)
                : 0f;

            Vector3 local = LocalVector(current, originalMouseX, originalMouseY, offsetMouse);
            Vector3 origin = local.sqrMagnitude > 0.0000001f
                ? pivot + local.normalized * distance
                : pivot;

            Vector2 desired = PitchYawOfDirection(track.ReferencePoint - origin);

            if (!track.HasPreviousOrigin)
            {
                track.PreviousOrigin = origin;
                track.PreviousDesiredPitchYaw = desired;
                track.HasPreviousOrigin = true;
                return;
            }

            // Correcao INCREMENTAL: so compensa a mudanca de direcao causada
            // pelo movimento da camera desde o frame anterior. Nao tenta
            // forcar um erro absoluto (que brigava com o mouse e acumulava
            // centenas de graus na v1.3.0).
            float deltaY = Mathf.DeltaAngle(
                track.PreviousDesiredPitchYaw.x, desired.x);
            float deltaX = Mathf.DeltaAngle(
                track.PreviousDesiredPitchYaw.y, desired.y);

            track.PreviousOrigin = origin;
            track.PreviousDesiredPitchYaw = desired;

            deltaX = Mathf.Clamp(deltaX * 1.25f, -1.25f, 1.25f);
            deltaY = Mathf.Clamp(deltaY * 1.25f, -1.25f, 1.25f);

            // Teto total por transicao, como protecao.
            if (Mathf.Abs(track.AccumulatedMouseX + deltaX) > 8f)
                deltaX = 0f;
            if (Mathf.Abs(track.AccumulatedMouseY + deltaY) > 8f)
                deltaY = 0f;
            if (!correctHorizontalConfig)
                deltaX = 0f;

            if (Mathf.Abs(deltaX) < 0.000001f && Mathf.Abs(deltaY) < 0.000001f)
                return;

            MouseXField.SetValue(camera, originalMouseX - deltaX);
            MouseYField.SetValue(camera, originalMouseY - deltaY);

            track.AccumulatedMouseX -= deltaX;
            track.AccumulatedMouseY -= deltaY;
        }

        private static Vector2 PitchYawOfDirection(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.0000001f)
                return Vector2.zero;
            direction.Normalize();
            float pitch = -Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            return new Vector2(pitch, yaw);
        }

        private static Vector3 LocalVector(
            GeometrySnapshot geometry,
            float mouseX,
            float mouseY,
            Vector2 offsetMouse)
        {
            float pitchRadians = (mouseY + offsetMouse.y) * Mathf.Deg2Rad;
            float yawRadians = (mouseX + offsetMouse.x) * Mathf.Deg2Rad;

            float cosPitch = Mathf.Cos(pitchRadians);
            Vector3 lookForward = new Vector3(
                Mathf.Sin(yawRadians) * cosPitch,
                -Mathf.Sin(pitchRadians),
                Mathf.Cos(yawRadians) * cosPitch);
            Vector3 lookRight = new Vector3(
                Mathf.Cos(yawRadians),
                0f,
                -Mathf.Sin(yawRadians));

            return geometry.Forward * lookForward +
                   geometry.Right * geometry.SwitchRight * lookRight;
        }

        private static void CompensateGeometryChange(
            vThirdPersonCamera camera,
            CameraTrack track,
            GeometrySnapshot oldGeometry,
            GeometrySnapshot newGeometry)
        {
            if (MouseXField == null || MouseYField == null)
                return;

            float originalMouseX = (float)MouseXField.GetValue(camera);
            float originalMouseY = (float)MouseYField.GetValue(camera);
            Vector2 offsetMouse = camera.offsetMouse;

            Vector2 targetPitchYaw = DirectionPitchYaw(
                oldGeometry, originalMouseX, originalMouseY, offsetMouse);

            float adjustedMouseX = originalMouseX;
            float adjustedMouseY = originalMouseY;

            // Resolve em poucas iteracoes porque a relacao entre mouseX/mouseY
            // e a direcao final nao e perfeitamente linear quando a camera esta
            // deslocada para o ombro.
            for (int i = 0; i < 8; i++)
            {
                Vector2 currentPitchYaw = DirectionPitchYaw(
                    newGeometry, adjustedMouseX, adjustedMouseY, offsetMouse);

                float pitchError = Mathf.DeltaAngle(currentPitchYaw.x, targetPitchYaw.x);
                float yawError = Mathf.DeltaAngle(currentPitchYaw.y, targetPitchYaw.y);

                adjustedMouseY += pitchError;
                if (correctHorizontalConfig)
                    adjustedMouseX += yawError;

                if (Mathf.Abs(pitchError) < 0.0001f &&
                    (!correctHorizontalConfig || Mathf.Abs(yawError) < 0.0001f))
                {
                    break;
                }
            }

            float deltaX = Mathf.Clamp(-(adjustedMouseX - originalMouseX) * 1.25f, -1.25f, 1.25f);
            float deltaY = Mathf.Clamp(-(adjustedMouseY - originalMouseY) * 1.25f, -1.25f, 1.25f);
            if (Mathf.Abs(track.AccumulatedMouseX + deltaX) > 15f)
                deltaX = 0f;
            if (Mathf.Abs(track.AccumulatedMouseY + deltaY) > 15f)
                deltaY = 0f;

            if (Mathf.Abs(deltaX) < 0.000001f && Mathf.Abs(deltaY) < 0.000001f)
                return;

            MouseXField.SetValue(camera, originalMouseX + deltaX);
            MouseYField.SetValue(camera, originalMouseY + deltaY);

            track.AccumulatedMouseX += deltaX;
            track.AccumulatedMouseY += deltaY;
        }

        // Reproduz apenas a parte do calculo do jogo que define a direcao
        // central da camera:
        //   local = forward * targetLookAt.forward
        //         + right * currentSwitchRight * targetLookAt.right
        //   direcao = -local.normalized, depois rotationOffSet.
        // Distancia, altura e FOV mudam o enquadramento/zoom, mas nao essa
        // direcao ideal; por isso nao precisam ser compensados.
        private static Vector2 DirectionPitchYaw(
            GeometrySnapshot geometry,
            float mouseX,
            float mouseY,
            Vector2 offsetMouse)
        {
            Vector3 local = LocalVector(geometry, mouseX, mouseY, offsetMouse);

            if (local.sqrMagnitude < 0.0000001f)
                return new Vector2(mouseY + offsetMouse.y, mouseX + offsetMouse.x);

            Vector3 direction = -local.normalized;
            float pitch = -Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

            pitch += geometry.RotationOffset.x;
            yaw += geometry.RotationOffset.y;

            return new Vector2(pitch, yaw);
        }
    }
}
