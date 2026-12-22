using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Timeline;
using UnityEngine.UI;
using UserClient;

namespace AtchmoMod
{
    /// <summary>Runtime diagnostics, triggered by "diag ..." lines in BepInEx\AtchmoMod.cmd.</summary>
    internal static class Diag
    {
        public static void Run(string line)
        {
            string[] a = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string sub = a.Length > 1 ? a[1].ToLowerInvariant() : "all";
            try
            {
                switch (sub)
                {
                    case "urp":
                        DumpUrp();
                        break;
                    case "cam":
                        DumpCameras();
                        break;
                    case "live":
                    case "actors":
                        DumpLive();
                        break;
                    case "tracks":
                        DumpTracks(a.Length > 2 ? a[2] : null);
                        break;
                    case "hud":
                        DumpHud();
                        break;
                    case "loops":
                        DumpLoops();
                        break;
                    case "canvas":
                        DumpCanvases();
                        break;
                    case "ui":
                        DumpUi();
                        break;
                    case "buttons":
                        DumpButtons(a.Length > 2 ? a[2] : null);
                        break;
                    case "click":
                        if (a.Length >= 4 && float.TryParse(a[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cx) &&
                            float.TryParse(a[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cy))
                        {
                            SimulateClick(cx, cy);
                        }
                        else
                        {
                            Log("usage: diag click x y");
                        }

                        break;
                    case "menu":
                        DumpMenuState();
                        break;
                    case "video":
                    case "gfx":
                        VideoSettings.LogStatus();
                        break;
                    case "sections":
                        DumpSections();
                        break;
                    case "fonts":
                        DumpFonts();
                        break;
                    case "switchcam":
                        TestSwitchCamera();
                        break;
                    case "input":
                        DumpInputState();
                        break;
                    default:
                        DumpUrp();
                        DumpLive();
                        DumpCameras();
                        break;
                }
            }
            catch (Exception e)
            {
                Log("failed: " + e);
            }
        }

        private static void Log(string s)
        {
            Plugin.Log.LogInfo("[Diag] " + s);
        }

        private static void DumpInputState()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            GameObject sel = es == null ? null : es.currentSelectedGameObject;
            Log($"input: typing={Hud.IsTypingInInputField()} eventSystem={(es == null ? "null" : es.GetType().Name)} selected={(sel == null ? "null" : sel.name)} selectedPath={(sel == null ? "" : PathOf(sel.transform))} " +
                $"cursorLock={Cursor.lockState} cursorVisible={Cursor.visible} activeFreeCam={FreeCam.Active} follow={FreeCam.FollowMode} menuOpen={DesktopMenu.IsOpen} videoOpen={VideoMenu.IsOpen}");
        }

        private static void TestSwitchCamera()
        {
            LiveCameraSetting lcs = UnityEngine.Object.FindObjectOfType<LiveCameraSetting>();
            if (lcs == null)
            {
                Log("switchcam: LiveCameraSetting not found");
                return;
            }

            MethodInfo m = typeof(LiveCameraSetting).GetMethod("ChangeCamera", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (m == null)
            {
                Log("switchcam: ChangeCamera not found");
                return;
            }

            Log($"switchcam: invoke ChangeCamera(0,0) freeCam={FreeCam.Active} follow={FreeCam.FollowMode}");
            try
            {
                var dm = new System.Reflection.Emit.DynamicMethod("AtchmoModTestChangeCamera", typeof(void),
                    new[] { typeof(LiveCameraSetting), typeof(int), typeof(int) }, typeof(Diag).Module, true);
                var il = dm.GetILGenerator();
                il.Emit(System.Reflection.Emit.OpCodes.Ldarg_0);
                il.Emit(System.Reflection.Emit.OpCodes.Ldarg_1);
                il.Emit(System.Reflection.Emit.OpCodes.Ldarg_2);
                il.Emit(System.Reflection.Emit.OpCodes.Call, m);
                il.Emit(System.Reflection.Emit.OpCodes.Ret);
                ((Action<LiveCameraSetting, int, int>)dm.CreateDelegate(typeof(Action<LiveCameraSetting, int, int>)))(lcs, 0, 0);
                Log("switchcam: invoked");
            }
            catch (Exception e)
            {
                Log("switchcam failed: " + (e.InnerException ?? e).Message);
            }
        }

        internal static string PathOf(Transform t)
        {
            var parts = new List<string>();
            int guard = 0;
            while (t != null && guard++ < 64)
            {
                parts.Add(t.name);
                t = t.parent;
            }

            parts.Reverse();
            return string.Join("/", parts);
        }

        private static void DumpUrp()
        {
            var assets = new List<UniversalRenderPipelineAsset>();
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset cur)
            {
                assets.Add(cur);
            }

            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset q && !assets.Contains(q))
            {
                assets.Add(q);
            }

            foreach (UniversalRenderPipelineAsset x in Resources.FindObjectsOfTypeAll<UniversalRenderPipelineAsset>())
            {
                if (!assets.Contains(x))
                {
                    assets.Add(x);
                }
            }

            Log($"GraphicsSettings.currentRenderPipeline={(GraphicsSettings.currentRenderPipeline == null ? "null" : GraphicsSettings.currentRenderPipeline.name)}; " +
                $"QualitySettings.renderPipeline={(QualitySettings.renderPipeline == null ? "null" : QualitySettings.renderPipeline.name)}; " +
                $"qualityLevel={QualitySettings.GetQualityLevel()}/{QualitySettings.names.Length}; Screen={Screen.width}x{Screen.height} fullScreenMode={Screen.fullScreenMode}; " +
                $"colorSpace={QualitySettings.activeColorSpace}; vSync={QualitySettings.vSyncCount}; targetFrameRate={Application.targetFrameRate}; " +
                $"renderPipelineType={GraphicsSettings.currentRenderPipeline?.GetType().FullName}");

            FieldInfo rendererListField = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            foreach (UniversalRenderPipelineAsset a in assets)
            {
                Log($"URP asset '{a.name}' id={a.GetInstanceID()}: renderScale={a.renderScale}, upscalingFilter={a.upscalingFilter}, " +
                    $"fsrOverrideSharpness={a.fsrOverrideSharpness}, fsrSharpness={a.fsrSharpness}, msaa={a.msaaSampleCount}, supportsHDR={a.supportsHDR}, " +
                    $"supportsCameraDepthTexture={a.supportsCameraDepthTexture}, supportsCameraOpaqueTexture={a.supportsCameraOpaqueTexture}, " +
                    $"shadowDistance={a.shadowDistance}");

                var list = rendererListField?.GetValue(a) as ScriptableRendererData[];
                if (list != null)
                {
                    for (int i = 0; i < list.Length; i++)
                    {
                        ScriptableRendererData rd = list[i];
                        if (rd == null)
                        {
                            continue;
                        }

                        string feats = string.Join(", ", rd.rendererFeatures.Where(f => f != null).Select(f => $"{f.GetType().Name}({f.name},active={f.isActive})"));
                        Log($"  renderer[{i}] '{rd.name}' type={rd.GetType().Name} features=[{feats}]");
                    }
                }
            }
        }

        private static void DumpCameras()
        {
            Camera[] cams = Camera.allCameras;
            Log($"Camera.allCameras={cams.Length}; allCamerasCount={Camera.allCamerasCount}; Camera.main={(Camera.main == null ? "null" : Camera.main.name)}");

            foreach (Camera c in cams.OrderBy(c => c.depth))
            {
                try
                {
                    UniversalAdditionalCameraData d = c.GetUniversalAdditionalCameraData();
                    string extra = d == null
                        ? "urp=null"
                        : $"urp[renderType={d.renderType} post={d.renderPostProcessing} volMask=0x{d.volumeLayerMask.value:X} aa={d.antialiasing} allowXR={d.allowXRRendering} " +
                          $"requiresDepth={d.requiresDepthOption} requiresColor={d.requiresColorOption} stack={d.cameraStack?.Count}]";
                    string rt = c.targetTexture == null ? "null" : $"{c.targetTexture.name} {c.targetTexture.width}x{c.targetTexture.height}";
                    Log($"cam '{PathOf(c.transform)}' depth={c.depth} enabled={c.enabled} activeInHierarchy={c.gameObject.activeInHierarchy} clear={c.clearFlags} " +
                        $"bg={c.backgroundColor} fov={c.fieldOfView} near={c.nearClipPlane} far={c.farClipPlane} rt={rt} pixelRect={c.pixelRect} " +
                        $"culling=0x{c.cullingMask:X} allowHDR={c.allowHDR} allowMSAA={c.allowMSAA} {extra}");
                }
                catch (Exception e)
                {
                    Log($"cam '{PathOf(c.transform)}' error: {e.Message}");
                }
            }
        }

        private static void DumpLive()
        {
            LiveSceneManager mgr = SingletonMonoBehaviour<LiveSceneManager>.Instance;
            if (mgr == null)
            {
                Log("LiveSceneManager: null");
                return;
            }

            LiveSetup ls = mgr.liveSetup;
            PlayableDirector director = mgr.playableDirector;
            Log($"LiveSceneManager: liveNum='{mgr.LiveNum}' liveSetup={(ls == null ? "null" : ls.name)} director={(director == null ? "null" : director.name)}");
            if (ls == null)
            {
                return;
            }

            GameObject models = ls.ModelsRoot;
            GameObject cameras = ls.CamerasRoot;
            Log($"ModelsRoot={(models == null ? "null" : models.name)}({(models == null ? 0 : models.transform.childCount)} children) " +
                $"CamerasRoot={(cameras == null ? "null" : cameras.name)}({(cameras == null ? 0 : cameras.transform.childCount)} children) " +
                $"CanvasRoot={(ls.CanvasRoot == null ? "null" : ls.CanvasRoot.name)}");

            if (models != null)
            {
                foreach (Transform child in models.transform)
                {
                    DumpActorRoot(child, director);
                }
            }

            if (cameras != null)
            {
                Log("--- CamerasRoot CameraData ---");
                foreach (UserClient.CameraData cd in cameras.GetComponentsInChildren<UserClient.CameraData>(true))
                {
                    Camera[] cc = cd.Cameras ?? new Camera[0];
                    Log($"CameraData '{cd.name}' activeSelf={cd.gameObject.activeSelf} cameras={cc.Length} " +
                        $"[{string.Join(", ", cc.Where(x => x != null).Select(x => $"{x.name}:depth={x.depth}:enabled={x.enabled}"))}]");
                }
            }
        }

        private static void DumpActorRoot(Transform root, PlayableDirector director)
        {
            Animator[] anims = root.GetComponentsInChildren<Animator>(true);
            Renderer[] renders = root.GetComponentsInChildren<Renderer>(true);
            SkinnedMeshRenderer[] smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Log($"  Root '{root.name}' activeSelf={root.gameObject.activeSelf} activeInHierarchy={root.gameObject.activeInHierarchy} " +
                $"pos={root.position:F2} rot={root.eulerAngles:F1} lossyScale={root.lossyScale:F2} anims={anims.Length} renderers={renders.Length} smrs={smrs.Length} " +
                $"components=[{string.Join(",", root.GetComponentsInChildren<Component>(true).Select(c => c == null ? "null" : c.GetType().Name).Distinct().Take(30))}]");

            foreach (Animator a in anims)
            {
                Avatar av = a.avatar;
                bool human = av != null && av.isHuman && av.isValid;
                string bones = "";
                if (human)
                {
                    var ok = new List<string>();
                    var missing = new List<string>();
                    foreach (HumanBodyBones hb in new[]
                             {
                                 HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftHand,
                                 HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm
                             })
                    {
                        Transform b = a.GetBoneTransform(hb);
                        (b != null ? ok : missing).Add(hb.ToString());
                    }

                    bones = $" humanScale={a.humanScale:F2} humanBones ok=[{string.Join(",", ok)}] missing=[{string.Join(",", missing)}]";
                }

                Log($"    Animator '{PathOf(a.transform)}' enabled={a.enabled} avatar={(av == null ? "null" : av.name + " human=" + av.isHuman + " valid=" + av.isValid)} " +
                    $"controller={(a.runtimeAnimatorController == null ? "null" : a.runtimeAnimatorController.name)} culling={a.cullingMode} applyRootMotion={a.applyRootMotion}{bones}");
            }

            foreach (SkinnedMeshRenderer s in smrs)
            {
                string[] shapes = new string[0];
                try
                {
                    Mesh m = s.sharedMesh;
                    if (m != null)
                    {
                        shapes = new string[m.blendShapeCount];
                        for (int i = 0; i < shapes.Length; i++)
                        {
                            shapes[i] = m.GetBlendShapeName(i);
                        }
                    }
                }
                catch
                {
                }

                Log($"    SMR '{PathOf(s.transform)}' enabled={s.enabled} active={s.gameObject.activeInHierarchy} mesh={(s.sharedMesh == null ? "null" : s.sharedMesh.name)} " +
                    $"blendShapes={shapes.Length}" + (shapes.Length > 0 ? $" first=[{string.Join("|", shapes.Take(8))}]" : ""));
            }
        }

        private static void DumpTracks(string filter)
        {
            LiveSceneManager mgr = SingletonMonoBehaviour<LiveSceneManager>.Instance;
            PlayableDirector d = mgr?.playableDirector;
            if (d == null)
            {
                Log("tracks: no live director");
                return;
            }

            var asset = d.playableAsset as TimelineAsset;
            if (asset == null)
            {
                Log($"tracks: playableAsset is {d.playableAsset?.GetType().FullName ?? "null"} (not TimelineAsset)");
                return;
            }

            var tracks = asset.GetOutputTracks().ToList();
            Log($"tracks: director='{d.name}' asset='{asset.name}' tracks={tracks.Count} duration={d.duration:F1} time={d.time:F1} state={d.state}");
            var byType = tracks.GroupBy(t => t.GetType().Name).Select(g => $"{g.Key}={g.Count()}");
            Log("tracks: types " + string.Join(", ", byType));

            foreach (TrackAsset track in tracks)
            {
                foreach (PlayableBinding pb in track.outputs)
                {
                    UnityEngine.Object bound = d.GetGenericBinding(pb.sourceObject) as UnityEngine.Object;
                    Component comp = bound as Component;
                    string target = bound == null ? "null" : (comp != null ? $"{bound.GetType().Name}:{PathOf(comp.transform)}" : bound.GetType().Name);
                    string line = $"track {track.GetType().Name} '{track.name}' muted={track.muted} -> {target}";
                    if (!string.IsNullOrEmpty(filter) && line.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    Log("  " + line);
                }
            }
        }

        private static void DumpMenuState()
        {
            AudienceArchivePlayManager archive = Ut8.Singleton<AudienceArchivePlayManager>.Instance;
            MenuUIManager mum = Ut8.Singleton<MenuUIManager>.Instance;
            LiveSceneManager mgr = SingletonMonoBehaviour<LiveSceneManager>.Instance;
            LiveSetup setup = mgr == null ? null : mgr.liveSetup;
            NetRoom room = setup == null ? null : setup.Room;
            NetLive live = room == null ? null : room.Live;
            PlayableDirector d = mgr == null ? null : mgr.playableDirector;
            Log($"menu-state: archive={(archive == null ? "null" : "ok")} inPause={(archive != null && archive.InPause)} hasData={(archive != null && archive.HasData)} " +
                $"hasPrev={(archive != null && archive.HasPrevChapter)} hasNext={(archive != null && archive.HasNextChapter)} " +
                $"chapters={(archive != null && archive.CurrentArchiveLive != null && archive.CurrentArchiveLive.Chapters != null ? archive.CurrentArchiveLive.Chapters.Length : -1)} " +
                $"currentChapterIdx={(archive != null && archive.CurrentChapter != null ? archive.CurrentChapter.Index : -1)} " +
                $"menuUI={(mum == null ? "null" : "ok")} liveExitAction={(mum != null && mum.LiveExitAction != null)} room={(room == null ? "null" : "ok")} netLive={(live == null ? "null" : "ok")} " +
                $"director={(d == null ? "null" : d.state + "@" + d.time.ToString("F1"))} menuOpen={DesktopMenu.IsOpen} menuPaused={DesktopMenu.ShowPaused}");
        }

        private static void DumpButtons(string filter)
        {
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            Log($"buttons: EventSystem={(es == null ? "null" : es.name)} mousePos={Input.mousePosition} cursorLock={Cursor.lockState}");
            int shown = 0;
            foreach (Button b in Resources.FindObjectsOfTypeAll<Button>())
            {
                if (b == null || !b.gameObject.scene.IsValid() || !b.gameObject.activeInHierarchy || !b.enabled)
                {
                    continue;
                }

                string path = PathOf(b.transform);
                if (!string.IsNullOrEmpty(filter) && path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 && b.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                RectTransform rt = b.GetComponent<RectTransform>();
                Canvas bc = b.GetComponentInParent<Canvas>();
                Camera rayCam = null;
                if (bc != null)
                {
                    Canvas rootCanvas = bc.rootCanvas != null ? bc.rootCanvas : bc;
                    if (rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                    {
                        rayCam = rootCanvas.worldCamera;
                    }
                }

                Vector2 screen = RectTransformUtility.WorldToScreenPoint(rayCam, rt.TransformPoint(rt.rect.center));
                string top = "n/a";
                bool ok = false;
                if (es != null)
                {
                    var ped = new UnityEngine.EventSystems.PointerEventData(es) { position = screen };
                    var results = new List<UnityEngine.EventSystems.RaycastResult>();
                    es.RaycastAll(ped, results);
                    if (results.Count > 0)
                    {
                        GameObject hitGo = results[0].gameObject;
                        top = hitGo.name + " <- " + PathOf(hitGo.transform);
                        ok = hitGo == b.gameObject || hitGo.transform.IsChildOf(b.transform);
                    }
                    else
                    {
                        top = "MISS";
                    }
                }

                if (shown++ < 40)
                {
                    string label = "";
                    try
                    {
                        label = string.Join("|", b.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t => t == null ? "" : t.text));
                    }
                    catch
                    {
                    }

                    Log($"button '{b.name}' text='{label}' interactable={b.interactable} screen=({screen.x:F0},{screen.y:F0}) topHitOk={ok} top='{top}' path='{path}'");
                }
            }

            Log($"buttons: shown={shown}");
        }

        private static void SimulateClick(float x, float y)
        {
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null)
            {
                Log($"click ({x:F0},{y:F0}): EventSystem is null");
                return;
            }

            var ped = new UnityEngine.EventSystems.PointerEventData(es)
            {
                position = new Vector2(x, y),
                button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
            };
            var results = new List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(ped, results);
            if (results.Count == 0)
            {
                Log($"click ({x:F0},{y:F0}): MISS");
                return;
            }

            GameObject hit = results[0].gameObject;
            Log($"click ({x:F0},{y:F0}): top='{hit.name}' path='{PathOf(hit.transform)}' results={results.Count}");
            GameObject handler = UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(hit);
            if (handler != null)
            {
                UnityEngine.EventSystems.ExecuteEvents.Execute(handler, ped, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                Log($"click -> executed pointerClick on '{handler.name}'");
            }
            else
            {
                Log("click: no IPointerClickHandler on top hit");
            }
        }

        private static void DumpUi()
        {
            Log("--- UI ---");
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            string mod = es == null || es.currentInputModule == null ? "null" : es.currentInputModule.GetType().FullName;
            Log($"EventSystem={(es == null ? "null" : PathOf(es.transform))} module={mod} sendNav={(es != null && es.sendNavigationEvents)} selected={(es == null || es.currentSelectedGameObject == null ? "null" : es.currentSelectedGameObject.name)}");
            foreach (Canvas c in Resources.FindObjectsOfTypeAll<Canvas>())
            {
                if (c == null || !c.gameObject.scene.IsValid() || !c.gameObject.activeInHierarchy)
                {
                    continue;
                }

                RectTransform rt = c.GetComponent<RectTransform>();
                var comps = new List<string>();
                foreach (Component comp in c.GetComponents<Component>())
                {
                    if (comp == null) continue;
                    string tn = comp.GetType().Name;
                    if (tn.IndexOf("Scaler") >= 0 || tn.IndexOf("Raycaster") >= 0) comps.Add(tn);
                }

                Log($"canvas '{PathOf(c.transform)}' mode={c.renderMode} order={c.sortingOrder} worldCam={(c.worldCamera == null ? "null" : c.worldCamera.name)} " +
                    $"pos={rt.position} lossyScale={rt.lossyScale} rectSize={rt.rect.size} anchors=({rt.anchorMin},{rt.anchorMax}) pivot={rt.pivot} comps=[{string.Join(",", comps)}] children={rt.childCount}");
                int shown = 0;
                foreach (Transform ch in rt)
                {
                    if (!ch.gameObject.activeSelf || shown++ >= 12) continue;
                    RectTransform crt = ch as RectTransform;
                    Log($"    child '{ch.name}' size={(crt == null ? Vector2.zero : crt.rect.size)} pos={ch.position} scale={ch.lossyScale} layer={ch.gameObject.layer}");
                }
            }
        }

        private static void DumpCanvases()
        {
            Canvas[] all = Resources.FindObjectsOfTypeAll<Canvas>();
            Log($"canvases total={all.Length}");
            foreach (Canvas c in all.OrderByDescending(c => c.sortingOrder).Take(40))
            {
                if (c == null)
                {
                    continue;
                }

                bool sceneValid = c.gameObject.scene.IsValid();
                Log($"canvas '{PathOf(c.transform)}' sceneValid={sceneValid} mode={c.renderMode} order={c.sortingOrder} layer='{c.sortingLayerName}' activeInHierarchy={c.gameObject.activeInHierarchy} enabled={c.enabled} " +
                    $"root={c.isRootCanvas} pixelRect={c.pixelRect} worldCam={(c.worldCamera == null ? "null" : c.worldCamera.name)}");
            }
        }

        private static void DumpLoops()
        {
            UnityEngine.LowLevel.PlayerLoopSystem root = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
            foreach (UnityEngine.LowLevel.PlayerLoopSystem top in root.subSystemList ?? new UnityEngine.LowLevel.PlayerLoopSystem[0])
            {
                string subs = top.subSystemList == null
                    ? ""
                    : string.Join(", ", top.subSystemList.Select(s => s.type == null ? "null" : s.type.Name));
                Log($"loop {top.type?.Name}: [{subs}]");
            }
        }

        private static void DumpSections()
        {
            Matrix.Timeline.SectionSettings[] all = Resources.FindObjectsOfTypeAll<Matrix.Timeline.SectionSettings>();
            Log($"sections: SectionSettings objects={all.Length} staticPlaying={(Matrix.Timeline.SectionSettings.PlayingSections == null ? -1 : Matrix.Timeline.SectionSettings.PlayingSections.Count)}");
            foreach (Matrix.Timeline.SectionSettings ss in all)
            {
                if (ss == null || ss.sections == null)
                {
                    continue;
                }

                Log($"  SectionSettings '{PathOf(ss.transform)}' player={(ss.player == null ? "null" : ss.player.name + " t=" + ss.player.time.ToString("F2") + "/" + ss.player.duration.ToString("F2"))} sections={ss.sections.Count}");
                for (int i = 0; i < ss.sections.Count; i++)
                {
                    Matrix.Timeline.SectionSettings.SectionInfo si = ss.sections[i];
                    Log($"    [{i}] isStart={si.isStart} start={si.starttime:F2} len={si.length:F2} end={si.starttime + si.length:F2} emitter={(si.emitter == null ? "null" : si.emitter.time.ToString("F2"))} caption='{si.caption}'");
                }
            }
        }

        private static void DumpFonts()
        {
            try
            {
                TMPro.TMP_FontAsset def = TMPro.TMP_Settings.defaultFontAsset;
                Log($"fonts: default={(def == null ? "null" : def.name)} zh={(def != null && def.HasCharacter('中'))} atlasPopulationMode={(def == null ? "?" : def.atlasPopulationMode.ToString())} fallbackCount={(def == null || def.fallbackFontAssetTable == null ? 0 : def.fallbackFontAssetTable.Count)}");
            }
            catch (Exception e)
            {
                Log("fonts: default error " + e.Message);
            }

            foreach (TMPro.TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>())
            {
                if (f == null)
                {
                    continue;
                }

                bool zh = false;
                bool zh2 = false;
                try
                {
                    zh = f.HasCharacter('中');
                    zh2 = f.HasCharacter('画');
                }
                catch
                {
                }

                string extra = "";
                try
                {
                    var sf = typeof(TMPro.TMP_FontAsset).GetProperty("sourceFontFile");
                    object sfv = sf?.GetValue(f);
                    extra = $" multiAtlas={f.isMultiAtlasTexturesEnabled} atlas={f.atlasWidth}x{f.atlasHeight} chars={(f.characterTable == null ? 0 : f.characterTable.Count)} glyphs={(f.glyphTable == null ? 0 : f.glyphTable.Count)} source={(sfv == null ? "null" : sfv.ToString())}";
                }
                catch (Exception ex) { extra = " extraErr=" + ex.Message; }
                Log($"font '{f.name}' zh(中)={zh} zh(画)={zh2} mode={f.atlasPopulationMode} fallbacks={(f.fallbackFontAssetTable == null ? 0 : f.fallbackFontAssetTable.Count)}{extra}");
            }

            try
            {
                string[] paths = UnityEngine.Font.GetPathsToOSFonts();
                Log($"fonts: OS paths={paths?.Length ?? 0}");
                if (paths != null)
                {
                    int shown = 0;
                    foreach (string path in paths)
                    {
                        if (path == null || !(path.IndexOf("NotoSansSC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              path.IndexOf("NotoSansCJK", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              path.IndexOf("msyh", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              path.IndexOf("DroidSansFallback", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            continue;
                        }

                        if (shown++ >= 6) break;
                        try
                        {
                            UnityEngine.Font f1 = new UnityEngine.Font(path);
                            TMPro.TMP_FontAsset a1 = TMPro.TMP_FontAsset.CreateFontAsset(f1);
                            Log($"font path '{path}' -> f1={(f1 == null ? "null" : f1.name)} dyn={f1?.dynamic} asset={(a1 == null ? "null" : a1.name + " zh=" + a1.HasCharacter('中', false, true))}");
                        }
                        catch (Exception ex) { Log($"font path '{path}' error: {ex.Message}"); }
                    }
                }
            }
            catch (Exception ex) { Log("fonts: OS paths error " + ex.Message); }
        }

        private static void DumpHud()
        {
            RuntimeBehaviour rb = RuntimeBehaviour.Instance;
            if (rb == null)
            {
                Log("RuntimeBehaviour: null");
                return;
            }

            Log($"RuntimeBehaviour '{rb.name}': activeInHierarchy={rb.gameObject.activeInHierarchy} enabled={rb.enabled} update={rb.UpdateCount} late={rb.LateUpdateCount} onGUI={rb.OnGuiCount} tick={rb.TickCount}");
            Log(Hud.DebugState());
        }
    }
}
