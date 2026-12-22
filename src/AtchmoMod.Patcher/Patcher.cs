using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AtchmoMod.Patcher
{
    /// <summary>
    /// BepInEx 5 preloader patcher. Runs BEFORE Assembly-CSharp is loaded/JITed.
    ///
    /// Why IL patches instead of runtime Harmony patches for the offline unlock:
    /// the game starts its flow inside the first scene's Awake (before BepInEx's chainloader awakens plugins).
    /// Methods called from that already-JITed code keep direct calls to the original native code, so runtime
    /// Harmony detours of SteamManager_Ut8.Initialize / IPLConfig.OnReady were simply never hit.
    /// Rewriting the IL before the assembly loads avoids that problem completely.
    /// </summary>
    public static class Patcher
    {
        private static readonly ManualLogSource Log = Logger.CreateLogSource("AtchmoMod.Patcher");
        private static PatcherSettings _cfg;

        public static IEnumerable<string> TargetDLLs { get; } = new[]
        {
            "Assembly-CSharp.dll",
            "com.rlabrecque.steamworks.net.dll"
        };

        public static void Patch(ref AssemblyDefinition assembly)
        {
            if (_cfg == null)
            {
                _cfg = PatcherSettings.Load(out bool created);
                Log.LogInfo($"settings loaded from {PatcherSettings.ConfigPath}" + (created ? " (default file created)" : ""));
            }

            string name = assembly.Name.Name;
            try
            {
                if (name == "Assembly-CSharp")
                {
                    PatchGameAssembly(assembly.MainModule);
                }
                else if (name == "com.rlabrecque.steamworks.net")
                {
                    PatchSteamworksAssembly(assembly.MainModule);
                }
            }
            catch (Exception e)
            {
                Log.LogError($"patching {name} failed: {e}");
            }
        }

        // ----------------------------------------------------------------------------------------
        // Assembly-CSharp.dll
        // ----------------------------------------------------------------------------------------
        private static void PatchGameAssembly(ModuleDefinition module)
        {
            // --- Config override: IPLConfig.OnReady ---
            if (_cfg.ForceOffline || _cfg.DisableConfigOverrideRequest || _cfg.EnableErrorDetail || _cfg.DebugField || _cfg.MonitorMode != "Keep")
            {
                TypeDefinition iplConfig = RequireType(module, "IPLConfig");
                MethodDefinition onReady = RequireMethod(iplConfig, "OnReady", 0);
                PatchIplConfigOnReady(module, iplConfig, onReady);
            }

            // --- Steam bypass: SteamManager_Ut8 ---
            if (_cfg.SkipSteam)
            {
                TypeDefinition steamManager = RequireType(module, "SteamManager_Ut8");
                FieldDefinition initialized = steamManager.Fields.FirstOrDefault(f => f.Name == "m_bInitialized");
                if (initialized == null)
                {
                    Log.LogError("SteamManager_Ut8.m_bInitialized not found; Steam bypass skipped");
                }
                else
                {
                    MethodDefinition initialize = RequireMethod(steamManager, "Initialize", 1);
                    ILProcessor il = BeginReplace(initialize);
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Ldc_I4_1);
                    il.Emit(OpCodes.Stfld, initialized);
                    il.Emit(OpCodes.Ret);
                    Log.LogInfo("[IL] SteamManager_Ut8.Initialize -> m_bInitialized = true (no SteamAPI_Init)");

                    MethodDefinition onClose = RequireMethod(steamManager, "OnClose", 0);
                    BeginReplace(onClose).Emit(OpCodes.Ret);
                    Log.LogInfo("[IL] SteamManager_Ut8.OnClose -> ret (no SteamAPI.Shutdown)");

                    MethodDefinition storeOpen = RequireMethod(steamManager, "StoreOpen", 1);
                    BeginReplace(storeOpen).Emit(OpCodes.Ret);
                    Log.LogInfo("[IL] SteamManager_Ut8.StoreOpen -> ret (no Steam overlay call)");
                }
            }

            // --- DLC ownership: SerializableSteamDLC.get_Installed ---
            if (_cfg.UnlockSteamDlc)
            {
                TypeDefinition dlc = RequireType(module, "SerializableSteamDLC");
                MethodDefinition getInstalled = RequireMethod(dlc, "get_Installed", 0);
                ILProcessor il = BeginReplace(getInstalled);
                il.Emit(OpCodes.Ldc_I4_1);
                il.Emit(OpCodes.Ret);
                Log.LogInfo("[IL] SerializableSteamDLC.get_Installed -> true");
            }

            // --- Archive live gating: GUI_Audience_AtchmoEntrance_LiveWindow.SetPlayableBlock ---
            if (_cfg.UnlockArchiveLives)
            {
                TypeDefinition window = RequireType(module, "GUI_Audience_AtchmoEntrance_LiveWindow");
                MethodDefinition setPlayable = RequireMethod(window, "SetPlayableBlock", 0);
                PatchSetPlayableBlock(module, window, setPlayable);
            }

            // --- Desktop (Single) mode has no VRView, but VR HUD menus unconditionally create a world-space
            //     SubCanvas that dereferences VRView.Camera. Force LiveGUILoader.IndependentCanvas to false. ---
            if (_cfg.MonitorMode == "Single")
            {
                TypeDefinition liveGuiLoader = RequireType(module, "LiveGUILoader");
                PatchLiveGuiLoaderIndependentCanvas(liveGuiLoader);
                PatchOperationWindowForDesktop(module, liveGuiLoader);
                PatchMenuUiChapterNameForDesktop(module);
                PatchChapterEndForDesktop(module);
            }

            // --- GC finalizer safety: Ut8.Recyclable.Finalize calls Term()/OnClose()/Unity API on the finalizer
            //     thread when an object was not manually terminated (e.g. during shutdown), which native-crashes
            //     Unity (FindObjectsOfType off the main thread). Normal cleanup still happens through explicit Term(). ---
            PatchRecyclableFinalizeForThreadSafety(module);

            // --- Realtime tab: LiveContentsManager ---
            if (_cfg.HideRealtimeTab)
            {
                TypeDefinition liveContents = RequireType(module, "LiveContentsManager");
                MethodDefinition hasRealtime = RequireMethod(liveContents, "get_HasRealtimeLive", 0);
                ILProcessor il = BeginReplace(hasRealtime);
                il.Emit(OpCodes.Ldc_I4_0);
                il.Emit(OpCodes.Ret);
                Log.LogInfo("[IL] LiveContentsManager.get_HasRealtimeLive -> false");
            }

            if (_cfg.SkipWorldTimeSetup)
            {
                TypeDefinition liveContents = RequireType(module, "LiveContentsManager");
                MethodDefinition setupWorldTime = RequireMethod(liveContents, "SetupWorldTime", 0);
                BeginReplace(setupWorldTime).Emit(OpCodes.Ret);
                Log.LogInfo("[IL] LiveContentsManager.SetupWorldTime -> ret");
            }

            // Runtime toggle hook: suppress the game's WASD/stage-camera preset hotkeys while a mod camera
            // (free / orbit / semi-follow) or a mod menu/text field owns the keyboard.
            PatchCameraHotkeyConflict(module);
        }

        private static void PatchCameraHotkeyConflict(ModuleDefinition module)
        {
            TypeDefinition hook = module.GetType("AtchmoUnlock.Hook");
            if (hook == null)
            {
                hook = new TypeDefinition(
                    "AtchmoUnlock",
                    "Hook",
                    TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit,
                    module.TypeSystem.Object);
                module.Types.Add(hook);
            }

            FieldDefinition blockField = hook.Fields.FirstOrDefault(f => f.Name == "BlockCameraSwitch");
            if (blockField == null)
            {
                blockField = new FieldDefinition("BlockCameraSwitch", FieldAttributes.Public | FieldAttributes.Static, module.TypeSystem.Boolean);
                hook.Fields.Add(blockField);
            }

            TypeDefinition lcs = module.GetType("UserClient.LiveCameraSetting");
            MethodDefinition changeCamera = lcs?.Methods.FirstOrDefault(m =>
                m.Name == "ChangeCamera" && m.Parameters.Count == 2 &&
                m.Parameters[0].ParameterType.MetadataType == MetadataType.Int32 &&
                m.Parameters[1].ParameterType.MetadataType == MetadataType.Int32);
            if (changeCamera == null || !changeCamera.HasBody)
            {
                Log.LogWarning("[IL] UserClient.LiveCameraSetting.ChangeCamera not found; camera hotkey conflict patch skipped");
                return;
            }

            Instruction first = changeCamera.Body.Instructions[0];
            ILProcessor il = changeCamera.Body.GetILProcessor();
            il.InsertBefore(first, il.Create(OpCodes.Ldsfld, blockField));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse, first));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            if (changeCamera.Body.MaxStackSize < 8)
            {
                changeCamera.Body.MaxStackSize = 8;
            }

            Log.LogInfo("[IL] UserClient.LiveCameraSetting.ChangeCamera -> skipped while AtchmoUnlock.Hook.BlockCameraSwitch is true");
        }

        private static void PatchIplConfigOnReady(ModuleDefinition module, TypeDefinition iplConfig, MethodDefinition onReady)
        {
            FieldDefinition fOnline = FindField(iplConfig, "<Online>k__BackingField");
            FieldDefinition fMonitor = FindField(iplConfig, "<StageMonitorType>k__BackingField");
            FieldDefinition fOverrideRequest = FindField(iplConfig, "<ConfigOverrideRequest>k__BackingField");
            FieldDefinition fErrorDetail = FindField(iplConfig, "<ErrorDetail>k__BackingField");
            FieldDefinition fVrDebug = FindField(iplConfig, "<VRDebug>k__BackingField");

            ILProcessor il = onReady.Body.GetILProcessor();
            Instruction ret = onReady.Body.Instructions.LastOrDefault(i => i.OpCode == OpCodes.Ret);
            if (ret == null)
            {
                Log.LogError("IPLConfig.OnReady has no ret instruction; config override skipped");
                return;
            }

            // The C# compiler ends OnReady with:   brfalse.s RET ; <body of the last if> ; RET
            // So appending before RET alone would only run inside that if-branch. Collect the inserted
            // instructions and retarget every branch that pointed at RET to the first inserted instruction.
            var inserted = new List<Instruction>();

            if (_cfg.ForceOffline && fOnline != null)
            {
                inserted.Add(il.Create(OpCodes.Ldarg_0));
                inserted.Add(il.Create(OpCodes.Ldc_I4_0));
                inserted.Add(il.Create(OpCodes.Stfld, fOnline));
                Log.LogInfo("[IL] IPLConfig.OnReady -> Online = false");
            }

            if (_cfg.MonitorMode != "Keep" && fMonitor != null)
            {
                int monitorValue = _cfg.MonitorMode == "VR" ? 7 : 2; // StageMonitorType.VR = 7, Single = 2
                inserted.Add(il.Create(OpCodes.Ldarg_0));
                inserted.Add(il.Create(OpCodes.Ldc_I4, monitorValue));
                inserted.Add(il.Create(OpCodes.Stfld, fMonitor));
                Log.LogInfo($"[IL] IPLConfig.OnReady -> StageMonitorType = {_cfg.MonitorMode} ({monitorValue})");
            }

            if (_cfg.DisableConfigOverrideRequest && fOverrideRequest != null)
            {
                inserted.Add(il.Create(OpCodes.Ldarg_0));
                inserted.Add(il.Create(OpCodes.Ldstr, ""));
                inserted.Add(il.Create(OpCodes.Stfld, fOverrideRequest));
                Log.LogInfo("[IL] IPLConfig.OnReady -> ConfigOverrideRequest = \"\"");
            }

            if (_cfg.EnableErrorDetail && fErrorDetail != null)
            {
                inserted.Add(il.Create(OpCodes.Ldarg_0));
                inserted.Add(il.Create(OpCodes.Ldc_I4_1));
                inserted.Add(il.Create(OpCodes.Stfld, fErrorDetail));
                Log.LogInfo("[IL] IPLConfig.OnReady -> ErrorDetail = true");
            }

            if (_cfg.DebugField && fVrDebug != null)
            {
                inserted.Add(il.Create(OpCodes.Ldarg_0));
                inserted.Add(il.Create(OpCodes.Ldc_I4_1));
                inserted.Add(il.Create(OpCodes.Stfld, fVrDebug));
                Log.LogInfo("[IL] IPLConfig.OnReady -> VRDebug = true (debug command field)");
            }

            if (inserted.Count == 0)
            {
                return;
            }

            foreach (Instruction ins in inserted)
            {
                il.InsertBefore(ret, ins);
            }

            Instruction first = inserted[0];
            foreach (Instruction ins in onReady.Body.Instructions)
            {
                if (ReferenceEquals(ins.Operand, ret))
                {
                    ins.Operand = first;
                }
            }

            // Make sure the early-branch to RET cannot bypass the new code: in the original IL the only
            // branch targeting RET is the guard of the trailing if-block, which retargeting now runs through.
        }

        private static void PatchSetPlayableBlock(ModuleDefinition module, TypeDefinition window, MethodDefinition method)
        {
            FieldDefinition liveParam = FindField(window, "liveParamData");
            FieldDefinition status = FindField(window, "_status");
            FieldDefinition statusPrev = FindField(window, "_status_prev");
            MethodDefinition updateVariableObjects = window.Methods.FirstOrDefault(m =>
                m.Name == "UpdateVariableObjects" && m.Parameters.Count == 0 && !m.IsStatic);

            if (liveParam == null || status == null || statusPrev == null || updateVariableObjects == null)
            {
                Log.LogError("[IL] SetPlayableBlock: required fields/methods not found; patch skipped");
                return;
            }

            // Reuse the original string inequality method reference before clearing the body.
            MethodReference strNeq = method.Body.Instructions
                .Where(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference mr && mr.Name == "op_Inequality")
                .Select(i => (MethodReference)i.Operand)
                .FirstOrDefault();
            if (strNeq == null)
            {
                strNeq = module.ImportReference(typeof(string).GetMethod("op_Inequality", new[] { typeof(string), typeof(string) }));
            }

            // New body:
            //   if (this.liveParamData == null) return;
            //   this._status = "playable";
            //   if (this._status_prev != this._status) this.UpdateVariableObjects();
            ILProcessor il = BeginReplace(method);
            Instruction nonNull = il.Create(OpCodes.Ldarg_0);
            Instruction done = il.Create(OpCodes.Ret);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, liveParam);
            il.Emit(OpCodes.Brtrue, nonNull);
            il.Emit(OpCodes.Ret);

            il.Append(nonNull);
            il.Emit(OpCodes.Ldstr, "playable");
            il.Emit(OpCodes.Stfld, status);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, statusPrev);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, status);
            il.Emit(OpCodes.Call, strNeq);
            il.Emit(OpCodes.Brfalse, done);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, updateVariableObjects);
            il.Append(done);

            Log.LogInfo("[IL] GUI_Audience_AtchmoEntrance_LiveWindow.SetPlayableBlock -> always playable");
        }

        private static void PatchLiveGuiLoaderIndependentCanvas(TypeDefinition liveGuiLoader)
        {
            int patched = 0;
            foreach (MethodDefinition method in liveGuiLoader.Methods)
            {
                if (!method.HasBody)
                {
                    continue;
                }

                // "call get_Args(); ldfld IndependentCanvas" -> "call get_Args(); ldc.i4.0; pop"
                var hits = method.Body.Instructions
                    .Where(i => i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference fr && fr.Name == "IndependentCanvas")
                    .ToList();
                if (hits.Count == 0)
                {
                    continue;
                }

                ILProcessor il = method.Body.GetILProcessor();
                foreach (Instruction ins in hits)
                {
                    // "call get_Args(); ldfld IndependentCanvas; brfalse target"
                    // -> "call get_Args(); pop; ldc.i4.0; brfalse target"
                    il.InsertBefore(ins, il.Create(OpCodes.Pop));
                    ins.OpCode = OpCodes.Ldc_I4_0;
                    ins.Operand = null;
                    patched++;
                }

                if (method.Body.MaxStackSize < 16)
                {
                    method.Body.MaxStackSize = 16;
                }
            }

            Log.LogInfo($"[IL] LiveGUILoader.IndependentCanvas forced false in {patched} place(s) (desktop mode has no VRView)");
        }

        /// <summary>
        /// GUI_Live_OperationWindow.OnReady/OnClose build a delegate from _subCanvas.SetPosition, which is null
        /// in desktop mode (no VR SubCanvas). Keep only base.OnReady() + Close() / base.OnClose().
        /// </summary>
        private static void PatchOperationWindowForDesktop(ModuleDefinition module, TypeDefinition liveGuiLoader)
        {
            TypeDefinition window = module.GetType("GUI_Live_OperationWindow");
            if (window == null)
            {
                Log.LogWarning("GUI_Live_OperationWindow not found; desktop OnReady patch skipped");
                return;
            }

            MethodDefinition baseOnReady = liveGuiLoader.Methods.FirstOrDefault(m => m.Name == "OnReady" && m.Parameters.Count == 0);
            MethodDefinition baseOnClose = liveGuiLoader.Methods.FirstOrDefault(m => m.Name == "OnClose" && m.Parameters.Count == 0);
            MethodDefinition baseClose = liveGuiLoader.Methods.FirstOrDefault(m => m.Name == "Close" && m.Parameters.Count == 0);
            MethodDefinition onReady = window.Methods.FirstOrDefault(m => m.Name == "OnReady" && m.Parameters.Count == 0);
            MethodDefinition onClose = window.Methods.FirstOrDefault(m => m.Name == "OnClose" && m.Parameters.Count == 0);

            if (baseOnReady == null || baseOnClose == null || baseClose == null || onReady == null || onClose == null)
            {
                Log.LogWarning("GUI_Live_OperationWindow desktop patch skipped (method not found)");
                return;
            }

            ILProcessor il = BeginReplace(onReady);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, baseOnReady);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Callvirt, baseClose);
            il.Emit(OpCodes.Ret);

            il = BeginReplace(onClose);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, baseOnClose);
            il.Emit(OpCodes.Ret);

            Log.LogInfo("[IL] GUI_Live_OperationWindow.OnReady/OnClose -> desktop version (no VR SubCanvas delegate)");
        }

        /// <summary>
        /// GUI_MenuUI is the VR HUD menu (world-space SubCanvas + VR controller cursor). In desktop mode its
        /// _guideText is never initialized, so GUI_Audience_AtchmoChapter.ChangeChapter throws when it sets
        /// ChapterName and aborts the whole InPlay flow. Make the setter a no-op on desktop.
        /// </summary>
        private static void PatchMenuUiChapterNameForDesktop(ModuleDefinition module)
        {
            TypeDefinition menuUi = module.GetType("GUI_MenuUI");
            MethodDefinition setter = menuUi?.Methods.FirstOrDefault(m => m.Name == "set_ChapterName" && m.Parameters.Count == 1);
            if (setter == null)
            {
                Log.LogWarning("GUI_MenuUI.set_ChapterName not found; desktop patch skipped");
                return;
            }

            BeginReplace(setter).Emit(OpCodes.Ret);
            Log.LogInfo("[IL] GUI_MenuUI.set_ChapterName -> ret (desktop: VR HUD guide text not initialized)");
        }

        /// <summary>
        /// At the end of a chapter / song the game opens ChapterEnd, whose OnOpen/OnClose call
        /// AppUt8Global.Instance.VRView.UIViewInDark(...). Desktop (Single) mode has no VRView (null), so
        /// OnOpen throws NullReferenceException, gets trapped by the flow watchdog and shows the error dialog
        /// ("an error occurred, cannot continue"). Replace the callvirt with two pops: the null VRView reference
        /// and the bool argument are both on the stack, so no call is made and nothing is dereferenced.
        /// </summary>
        private static void PatchChapterEndForDesktop(ModuleDefinition module)
        {
            TypeDefinition flow = module.GetType("Flow_Audience_InLive_Pause_Rev1");
            TypeDefinition chapterEnd = flow?.NestedTypes.FirstOrDefault(t => t.Name == "ChapterEnd");
            if (chapterEnd == null)
            {
                Log.LogWarning("[IL] Flow_Audience_InLive_Pause_Rev1/ChapterEnd not found; desktop end-of-live patch skipped");
                return;
            }

            int patched = 0;
            foreach (MethodDefinition method in chapterEnd.Methods)
            {
                if (!method.HasBody || (method.Name != "OnOpen" && method.Name != "OnClose"))
                {
                    continue;
                }

                ILProcessor il = method.Body.GetILProcessor();
                var calls = method.Body.Instructions
                    .Where(i => (i.OpCode == OpCodes.Callvirt || i.OpCode == OpCodes.Call) &&
                                i.Operand is MethodReference mr && mr.Name == "UIViewInDark")
                    .ToList();
                foreach (Instruction call in calls)
                {
                    // Stack at this point: ..., VRView(this), bool on. Replace the call with pop; pop.
                    call.OpCode = OpCodes.Pop;
                    call.Operand = null;
                    il.InsertAfter(call, il.Create(OpCodes.Pop));
                    patched++;
                }
            }

            if (patched > 0)
            {
                Log.LogInfo($"[IL] Flow_Audience_InLive_Pause_Rev1+ChapterEnd VRView.UIViewInDark skipped in {patched} place(s) (desktop has no VRView -> fixes end-of-song NullReference)");
            }
            else
            {
                Log.LogWarning("[IL] ChapterEnd VRView.UIViewInDark call not found; desktop end-of-live patch skipped");
            }
        }

        private static void PatchRecyclableFinalizeForThreadSafety(ModuleDefinition module)
        {
            TypeDefinition recyclable = module.GetType("Ut8.Recyclable");
            MethodDefinition finalize = recyclable?.Methods.FirstOrDefault(m => m.Name == "Finalize" && m.Parameters.Count == 0 && m.HasBody);
            if (finalize == null)
            {
                Log.LogWarning("[IL] Ut8.Recyclable.Finalize not found; finalizer safety patch skipped");
                return;
            }

            BeginReplace(finalize).Emit(OpCodes.Ret);
            Log.LogInfo("[IL] Ut8.Recyclable.Finalize -> ret (no Term()/Unity API calls on the GC finalizer thread)");
        }

        // ----------------------------------------------------------------------------------------
        // com.rlabrecque.steamworks.net.dll
        // ----------------------------------------------------------------------------------------
        private static void PatchSteamworksAssembly(ModuleDefinition module)
        {
            if (!_cfg.SkipSteam)
            {
                return;
            }

            TypeDefinition steamApps = module.GetType("Steamworks.SteamApps");
            MethodDefinition getLanguage = steamApps?.Methods.FirstOrDefault(m => m.Name == "GetCurrentGameLanguage" && m.Parameters.Count == 0 && m.IsStatic);
            if (getLanguage == null)
            {
                Log.LogError("Steamworks.SteamApps.GetCurrentGameLanguage not found; language patch skipped");
                return;
            }

            ILProcessor il = BeginReplace(getLanguage);
            il.Emit(OpCodes.Ldstr, _cfg.SteamLanguage);
            il.Emit(OpCodes.Ret);
            Log.LogInfo($"[IL] SteamApps.GetCurrentGameLanguage -> \"{_cfg.SteamLanguage}\"");
        }

        // ----------------------------------------------------------------------------------------
        // Helpers
        // ----------------------------------------------------------------------------------------
        private static TypeDefinition RequireType(ModuleDefinition module, string fullName)
        {
            TypeDefinition type = module.GetType(fullName);
            if (type == null)
            {
                throw new InvalidOperationException("type not found: " + fullName);
            }

            return type;
        }

        private static MethodDefinition RequireMethod(TypeDefinition type, string name, int parameterCount)
        {
            MethodDefinition method = type.Methods.FirstOrDefault(m => m.Name == name && m.Parameters.Count == parameterCount);
            if (method == null)
            {
                throw new InvalidOperationException($"method not found: {type.FullName}.{name}/{parameterCount}");
            }

            return method;
        }

        private static FieldDefinition FindField(TypeDefinition type, string name)
        {
            FieldDefinition field = type.Fields.FirstOrDefault(f => f.Name == name);
            if (field == null)
            {
                Log.LogWarning($"field not found: {type.FullName}.{name}");
            }

            return field;
        }

        /// <summary>Clears a method body and returns a fresh IL processor.</summary>
        private static ILProcessor BeginReplace(MethodDefinition method)
        {
            MethodBody body = method.Body;
            body.Instructions.Clear();
            body.Variables.Clear();
            body.ExceptionHandlers.Clear();
            body.InitLocals = false;
            body.MaxStackSize = 8;

            try
            {
                method.DebugInformation.SequencePoints.Clear();
                method.DebugInformation.Scope = null;
            }
            catch
            {
                // Debug info is optional; ignore any Cecil version differences.
            }

            return body.GetILProcessor();
        }
    }
}
