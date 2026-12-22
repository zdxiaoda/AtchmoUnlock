using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AtchmoMod
{
    /// <summary>
    /// M2: desktop free camera.
    ///
    /// The game's live program camera (CAM:Program) renders into a RenderTexture that the live UI presents on screen.
    /// Our camera copies the active program camera's settings (culling mask, URP post processing, volume mask,
    /// target texture, pixel rect, HDR...) and renders into the same target at a higher depth, so the existing
    /// presentation pipeline shows the free camera image while the UI canvases stay on top.
    /// </summary>
    internal static class FreeCam
    {
        private static readonly string[] UrpFieldsToCopy =
        {
            "m_RenderShadows", "m_RequiresDepthTextureOption", "m_RequiresOpaqueTextureOption", "m_CameraType",
            "m_RendererIndex", "m_VolumeLayerMask", "m_VolumeTrigger", "m_VolumeFrameworkUpdateModeOption",
            "m_RenderPostProcessing", "m_Antialiasing", "m_AntialiasingQuality", "m_StopNaN", "m_Dithering",
            "m_ClearDepth", "m_AllowHDROutput", "m_RequiresDepthTexture", "m_RequiresColorTexture"
        };

        private static GameObject _root;
        private static Camera _cam;
        private static UniversalAdditionalCameraData _urp;
        private static Camera _source;
        private static float _lastSyncedDepth = float.NaN;
        private static RenderTexture _lastSyncedRt;
        private static int _syncCounter;

        public static bool Active { get; private set; }
        public static bool OrbitMode { get; private set; }
        public static bool FollowMode { get; private set; }
        public static int SelectedActor { get; private set; } = -1;
        public static float Speed => _speed;

        private static Vector3 _pos;
        private static float _yaw;
        private static float _pitch;
        private static float _speed;
        private static Vector3 _savedPos;
        private static float _savedYaw;
        private static float _savedPitch;
        private static bool _hasSaved;
        private static CursorLockMode _savedLock;
        private static bool _savedVisible;
        private static Vector3 _orbitOffset;
        private static float _orbitDistance;
        private static Vector3 _lastRenderedPos;
        private static int _lastSession = -1;
        // Semi-free follow mode: follows the game program camera, mouse adds a clamped local look offset.
        private static float _followYaw;
        private static float _followPitch;
        private static Vector3 _followLocalOffset;

        // ------------------------------------------------------------------------------------
        // Public state helpers for the HUD
        // ------------------------------------------------------------------------------------
        public static string SelectedActorName
        {
            get
            {
                string n = LiveActors.GetActorName(SelectedActor);
                return string.IsNullOrEmpty(n) ? "none" : $"[{SelectedActor + 1}] {n}";
            }
        }

        public static string PositionText
        {
            get
            {
                Vector3 p = Active ? _lastRenderedPos : _pos;
                return Loc.T($"位置 ({p.x:F1}, {p.y:F1}, {p.z:F1})", $"pos ({p.x:F1}, {p.y:F1}, {p.z:F1})");
            }
        }

        public static string FollowText => Loc.T(
            $"水平 {_followYaw:F0}° 俯仰 {_followPitch:F0}° 偏移 {_followLocalOffset.magnitude:F1}m",
            $"yaw {_followYaw:F0} pitch {_followPitch:F0} offset {_followLocalOffset.magnitude:F1}m");

        public static string StatusText
        {
            get
            {
                if (!Active)
                {
                    return "OFF";
                }

                string mode = FollowMode ? " (follow)" : (OrbitMode ? " (orbit)" : "");
                return $"ON{mode} pos=({(_lastRenderedPos.x):F1},{(_lastRenderedPos.y):F1},{(_lastRenderedPos.z):F1}) speed={_speed:F1}";
            }
        }

        // ------------------------------------------------------------------------------------
        // Hotkeys & per-frame update
        // ------------------------------------------------------------------------------------
        public static void Update(float dt)
        {
            LiveActors.Tick();

            if (_lastSession != LiveActors.LiveSessionId)
            {
                _lastSession = LiveActors.LiveSessionId;
                SelectedActor = -1;
                if (OrbitMode)
                {
                    OrbitMode = false;
                }

                if (FollowMode)
                {
                    _followYaw = 0f;
                    _followPitch = 0f;
                    _followLocalOffset = Vector3.zero;
                }
            }

            if (SelectedActor >= LiveActors.ActorCount)
            {
                SelectedActor = -1;
            }

            // The desktop menu / video settings panel owns the mouse, cursor and keyboard while open.
            if (DesktopMenu.IsOpen || VideoMenu.IsOpen)
            {
                return;
            }

            PollHotkeys();

            if (!Active)
            {
                return;
            }

            if (LiveActors.LiveSessionId == 0 || LiveActors.ActorCount == 0)
            {
                // live was closed
                SetActive(false);
                return;
            }

            if (dt > 0.1f)
            {
                dt = 0.1f;
            }

            if (FollowMode)
            {
                UpdateFollow(dt);
                return;
            }

            float sens = Plugin.Cfg.FreeCamLookSensitivity.Value;
            float mx = Input.GetAxisRaw("Mouse X");
            float my = Input.GetAxisRaw("Mouse Y");
            _yaw += mx * sens;
            _pitch += (Plugin.Cfg.FreeCamInvertY.Value ? my : -my) * sens;
            _pitch = Mathf.Clamp(_pitch, -89f, 89f);
            if (_yaw > 360f)
            {
                _yaw -= 360f;
            }
            else if (_yaw < 0f)
            {
                _yaw += 360f;
            }

            bool boost = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool slow = Input.GetMouseButton(1);
            float wheel = Input.GetAxisRaw("Mouse ScrollWheel");

            Vector3 dir = Vector3.zero;
            if (Input.GetKey(KeyCode.W))
            {
                dir += Vector3.forward;
            }

            if (Input.GetKey(KeyCode.S))
            {
                dir += Vector3.back;
            }

            if (Input.GetKey(KeyCode.D))
            {
                dir += Vector3.right;
            }

            if (Input.GetKey(KeyCode.A))
            {
                dir += Vector3.left;
            }

            if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.Space))
            {
                dir += Vector3.up;
            }

            if (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C))
            {
                dir += Vector3.down;
            }

            if (OrbitMode && LiveActors.GetActor(SelectedActor) != null)
            {
                if (Mathf.Abs(wheel) > 1e-4f)
                {
                    _orbitDistance = Mathf.Clamp(_orbitDistance * (1f - wheel * 2.5f), 0.3f, 80f);
                }

                Vector3 pan = Quaternion.Euler(0f, _yaw, 0f) * dir;
                _orbitOffset += pan * (dt * _speed * (boost ? 2.5f : (slow ? 0.3f : 1f)));
            }
            else
            {
                if (Mathf.Abs(wheel) > 1e-4f)
                {
                    _speed = Mathf.Clamp(_speed * (1f + wheel * 2.5f), 0.2f, 50f);
                }

                float mult = boost ? Plugin.Cfg.FreeCamBoostMultiplier.Value : (slow ? Plugin.Cfg.FreeCamSlowMultiplier.Value : 1f);
                if (dir.sqrMagnitude > 1f)
                {
                    dir.Normalize();
                }

                _pos += Quaternion.Euler(_pitch, _yaw, 0f) * dir * (_speed * mult * dt);
            }
        }

        private static void UpdateFollow(float dt)
        {
            float sens = Plugin.Cfg.FreeCamLookSensitivity.Value;
            float yawLimit = Mathf.Max(5f, Plugin.Cfg.FreeCamFollowYawLimit.Value);
            float pitchLimit = Mathf.Max(5f, Plugin.Cfg.FreeCamFollowPitchLimit.Value);
            float mx = Input.GetAxisRaw("Mouse X");
            float my = Input.GetAxisRaw("Mouse Y");
            _followYaw = Mathf.Clamp(_followYaw + mx * sens, -yawLimit, yawLimit);
            _followPitch = Mathf.Clamp(_followPitch + (Plugin.Cfg.FreeCamInvertY.Value ? my : -my) * sens, -pitchLimit, pitchLimit);

            bool boost = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool slow = Input.GetMouseButton(1);
            float wheel = Input.GetAxisRaw("Mouse ScrollWheel");
            if (Mathf.Abs(wheel) > 1e-4f)
            {
                _speed = Mathf.Clamp(_speed * (1f + wheel * 2.5f), 0.2f, 50f);
            }

            Vector3 dir = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) dir += Vector3.forward;
            if (Input.GetKey(KeyCode.S)) dir += Vector3.back;
            if (Input.GetKey(KeyCode.D)) dir += Vector3.right;
            if (Input.GetKey(KeyCode.A)) dir += Vector3.left;
            if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.Space)) dir += Vector3.up;
            if (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C)) dir += Vector3.down;

            if (dir.sqrMagnitude < 1e-6f)
            {
                return;
            }

            Camera src = _source != null ? _source : FindSourceCamera();
            if (src == null)
            {
                return;
            }

            if (dir.sqrMagnitude > 1f)
            {
                dir.Normalize();
            }

            Quaternion baseRot = src.transform.rotation;
            Quaternion lookRot = baseRot * Quaternion.Euler(_followPitch, _followYaw, 0f);
            float mult = boost ? Plugin.Cfg.FreeCamBoostMultiplier.Value : (slow ? Plugin.Cfg.FreeCamSlowMultiplier.Value : 1f);
            Vector3 worldDelta = lookRot * dir * (_speed * mult * dt);
            _followLocalOffset += Quaternion.Inverse(baseRot) * worldDelta;
            float radius = Mathf.Max(0f, Plugin.Cfg.FreeCamFollowMoveRadius.Value);
            if (_followLocalOffset.sqrMagnitude > radius * radius)
            {
                _followLocalOffset = _followLocalOffset.normalized * radius;
            }
        }

        private static void PollHotkeys()
        {
            if (Hud.IsTypingInInputField())
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.F))
            {
                SetActive(!Active);
            }

            if (Input.GetKeyDown(KeyCode.B))
            {
                ToggleFollow();
            }

            if (Input.GetKeyDown(KeyCode.H))
            {
                Hud.Toggle();
            }

            if (Input.GetKeyDown(KeyCode.F5))
            {
                VideoSettings.ToggleFsr();
            }

            if (Input.GetKeyDown(KeyCode.F6))
            {
                VideoSettings.CycleQuality();
            }

            if (Input.GetKeyDown(KeyCode.Alpha0))
            {
                SelectActor(-1);
            }

            for (int i = 1; i <= 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0 + i))
                {
                    SelectActor(i - 1);
                }
            }

            if (!Active)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.V))
            {
                ToggleOrbit();
            }

            if (Input.GetKeyDown(KeyCode.G))
            {
                JumpToSelected();
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetPose();
            }
        }

        public static void SelectActor(int index)
        {
            if (index < 0 || index >= LiveActors.ActorCount)
            {
                SelectedActor = -1;
                if (OrbitMode)
                {
                    OrbitMode = false;
                }

                Plugin.Log.LogInfo("[FreeCam] actor selection cleared");
                return;
            }

            SelectedActor = index;
            Plugin.Log.LogInfo($"[FreeCam] selected actor [{index + 1}] '{LiveActors.GetActorName(index)}'");
        }

        // ------------------------------------------------------------------------------------
        // Toggle / pose
        // ------------------------------------------------------------------------------------
        public static void SetActive(bool on)
        {
            if (on)
            {
                TurnOn();
            }
            else
            {
                TurnOff();
            }
        }

        private static bool EnsureCamera()
        {
            if (_cam != null)
            {
                return true;
            }

            try
            {
                var go = new GameObject("AtchmoMod.FreeCam");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _cam = go.AddComponent<Camera>();
                _urp = go.AddComponent<UniversalAdditionalCameraData>();
                _cam.enabled = false;
                go.SetActive(false);
                _root = go;
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[FreeCam] could not create camera: " + e);
                return false;
            }
        }

        private static void TurnOn()
        {
            if (!EnsureCamera())
            {
                return;
            }

            Camera src = FindSourceCamera();
            if (src == null)
            {
                Plugin.Log.LogWarning("[FreeCam] no program camera found to take over");
                return;
            }

            _root.SetActive(true);
            SyncFromSource(src);
            _source = src;
            _lastSyncedRt = src.targetTexture;
            _lastSyncedDepth = src.depth;

            Vector3 srcPos = src.transform.position;
            Vector3 e = src.transform.eulerAngles;
            _pos = srcPos;
            _yaw = e.y;
            _pitch = NormalizePitch(e.x);
            _savedPos = _pos;
            _savedYaw = _yaw;
            _savedPitch = _pitch;
            _hasSaved = true;
            _speed = Plugin.Cfg.FreeCamSpeed.Value;
            OrbitMode = false;
            FollowMode = false;
            _followYaw = 0f;
            _followPitch = 0f;
            _followLocalOffset = Vector3.zero;
            _orbitOffset = Vector3.zero;

            _savedLock = Cursor.lockState;
            _savedVisible = Cursor.visible;
            if (!DesktopMenu.IsOpen)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            Active = true;
            ApplyPose();
            Plugin.Log.LogInfo($"[FreeCam] ON source='{Diag.PathOf(src.transform)}' rt={(src.targetTexture == null ? "screen" : src.targetTexture.width + "x" + src.targetTexture.height)} " +
                               $"pos=({_pos.x:F2},{_pos.y:F2},{_pos.z:F2}) yaw={_yaw:F1} pitch={_pitch:F1}");
        }

        private static void TurnOff()
        {
            if (!Active)
            {
                return;
            }

            Active = false;
            OrbitMode = false;
            FollowMode = false;
            _followYaw = 0f;
            _followPitch = 0f;
            _followLocalOffset = Vector3.zero;
            if (_cam != null)
            {
                _cam.enabled = false;
                _cam.targetTexture = null;
            }

            if (_root != null)
            {
                _root.SetActive(false);
            }

            if (_hasSaved)
            {
                Cursor.lockState = _savedLock;
                Cursor.visible = _savedVisible;
                _hasSaved = false;
            }

            Plugin.Log.LogInfo("[FreeCam] OFF");
        }

        public static void ResetPose()
        {
            if (FollowMode)
            {
                _followYaw = 0f;
                _followPitch = 0f;
                _followLocalOffset = Vector3.zero;
                Plugin.Log.LogInfo("[FreeCam] follow offsets reset");
                return;
            }

            if (!_hasSaved)
            {
                return;
            }

            _pos = _savedPos;
            _yaw = _savedYaw;
            _pitch = _savedPitch;
            OrbitMode = false;
            _orbitOffset = Vector3.zero;
        }

        public static void ToggleFollow()
        {
            SetFollow(!(Active && FollowMode));
        }

        public static void SetFollow(bool on)
        {
            if (!on)
            {
                if (!FollowMode)
                {
                    return;
                }

                LeaveFollowToNormal();
                Plugin.Log.LogInfo("[FreeCam] follow OFF (normal free camera)");
                return;
            }

            if (!Active)
            {
                SetActive(true);
                if (!Active)
                {
                    return;
                }
            }

            if (FollowMode)
            {
                return;
            }

            OrbitMode = false;
            FollowMode = true;
            _followYaw = 0f;
            _followPitch = 0f;
            _followLocalOffset = Vector3.zero;
            if (_source != null)
            {
                Transform st = _source.transform;
                _pos = st.position;
                Vector3 e = st.eulerAngles;
                _yaw = e.y;
                _pitch = NormalizePitch(e.x);
            }

            Plugin.Log.LogInfo("[FreeCam] follow ON (semi-free: follows the game camera, mouse = limited look offset, WASD = small local shift)");
        }

        private static void LeaveFollowToNormal()
        {
            if (!FollowMode)
            {
                return;
            }

            if (Active && _source != null)
            {
                Transform st = _source.transform;
                Quaternion baseRot = st.rotation;
                _pos = st.position + baseRot * _followLocalOffset;
                Quaternion rot = baseRot * Quaternion.Euler(_followPitch, _followYaw, 0f);
                Vector3 e = rot.eulerAngles;
                _yaw = e.y;
                _pitch = NormalizePitch(e.x);
            }

            FollowMode = false;
            _followYaw = 0f;
            _followPitch = 0f;
            _followLocalOffset = Vector3.zero;
        }

        public static void ToggleOrbit()
        {
            LeaveFollowToNormal();
            Transform actor = LiveActors.GetActor(SelectedActor);
            if (actor == null)
            {
                Plugin.Log.LogInfo("[FreeCam] orbit: select an actor first (1-9)");
                return;
            }

            if (!OrbitMode)
            {
                Vector3 center = LiveActors.GetActorCenter(SelectedActor);
                Vector3 fromCenterToCam = _pos - center;
                float dist = fromCenterToCam.magnitude;
                if (dist < 0.05f)
                {
                    fromCenterToCam = -actor.forward;
                    dist = Plugin.Cfg.FreeCamOrbitDistance.Value;
                }

                Vector3 d = fromCenterToCam / dist;
                _yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                _pitch = Mathf.Asin(Mathf.Clamp(d.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
                _orbitDistance = Mathf.Max(dist, Plugin.Cfg.FreeCamOrbitDistance.Value);
                _orbitOffset = Vector3.zero;
                OrbitMode = true;
            }
            else
            {
                _pos = _lastRenderedPos;
                OrbitMode = false;
                _orbitOffset = Vector3.zero;
            }
        }

        public static void JumpToSelected()
        {
            LeaveFollowToNormal();
            Transform actor = LiveActors.GetActor(SelectedActor);
            if (actor == null)
            {
                Plugin.Log.LogInfo("[FreeCam] jump: select an actor first (1-9)");
                return;
            }

            Vector3 center = LiveActors.GetActorCenter(SelectedActor);
            Vector3 forward = actor.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f)
            {
                forward = Quaternion.Euler(0f, actor.eulerAngles.y, 0f) * Vector3.forward;
            }

            forward.Normalize();
            float dist = Mathf.Max(0.5f, Plugin.Cfg.FreeCamJumpDistance.Value);
            Vector3 eye = center + forward * dist + Vector3.up * 0.15f;
            Vector3 fromCenter = eye - center;
            float len = fromCenter.magnitude;
            Vector3 d = fromCenter / Mathf.Max(len, 1e-4f);

            if (OrbitMode)
            {
                _yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                _pitch = Mathf.Asin(Mathf.Clamp(d.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
                _orbitDistance = len;
                _orbitOffset = Vector3.zero;
            }
            else
            {
                _pos = eye;
                Vector3 look = center - eye;
                _yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                _pitch = -Mathf.Asin(Mathf.Clamp(look.normalized.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
            }
        }

        public static void SetSelectedActor(int index)
        {
            SelectActor(index);
        }

        /// <summary>Command-line helper: place the free camera at an exact pose (used by the "pose" console command).</summary>
        public static void SetPose(float x, float y, float z, float yaw, float pitch)
        {
            LeaveFollowToNormal();
            _pos = new Vector3(x, y, z);
            _yaw = yaw;
            _pitch = Mathf.Clamp(NormalizePitch(pitch), -89f, 89f);
            OrbitMode = false;
            _orbitOffset = Vector3.zero;
            Plugin.Log.LogInfo($"[FreeCam] pose set to ({x:F2},{y:F2},{z:F2}) yaw={yaw:F1} pitch={_pitch:F1}");
        }

        // ------------------------------------------------------------------------------------
        // Rendering: LateUpdate copies/synchronises with the active program camera
        // ------------------------------------------------------------------------------------
        public static void LateUpdate()
        {
            if (!Active || _cam == null)
            {
                return;
            }

            Camera src = FindSourceCamera();
            if (src == null)
            {
                if (_cam.enabled)
                {
                    _cam.enabled = false;
                }

                return;
            }

            if (FollowMode)
            {
                // Mirror the game camera every frame (including its lens / FOV changes) while keeping our offset pose.
                _source = src;
                _lastSyncedRt = src.targetTexture;
                _lastSyncedDepth = src.depth;
                SyncFromSource(src);
                ApplyPose();
                return;
            }

            _syncCounter++;
            if (!ReferenceEquals(src, _source) || src.targetTexture != _lastSyncedRt || Mathf.Abs(src.depth - _lastSyncedDepth) > 0.01f || _syncCounter % 180 == 0)
            {
                SyncFromSource(src);
                _source = src;
                _lastSyncedRt = src.targetTexture;
                _lastSyncedDepth = src.depth;
            }

            ApplyPose();
        }

        private static void ApplyPose()
        {
            if (_cam == null)
            {
                return;
            }

            if (FollowMode)
            {
                Transform st = _source != null ? _source.transform : null;
                Vector3 basePos = st != null ? st.position : _pos;
                Quaternion baseRot = st != null ? st.rotation : Quaternion.identity;
                Quaternion frot = baseRot * Quaternion.Euler(_followPitch, _followYaw, 0f);
                Vector3 fpos = basePos + baseRot * _followLocalOffset;
                _lastRenderedPos = fpos;
                _cam.transform.SetPositionAndRotation(fpos, frot);
                // Keep the projection copied from the game camera (do not override FOV / clip planes).
                if (!_cam.enabled)
                {
                    _cam.enabled = true;
                }

                return;
            }

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 pos = _pos;
            if (OrbitMode)
            {
                Transform actor = LiveActors.GetActor(SelectedActor);
                if (actor != null)
                {
                    Vector3 center = LiveActors.GetActorCenter(SelectedActor) + _orbitOffset;
                    pos = center - rot * Vector3.forward * _orbitDistance;
                }
            }

            _lastRenderedPos = pos;
            _cam.transform.SetPositionAndRotation(pos, rot);
            _cam.fieldOfView = Plugin.Cfg.FreeCamFov.Value;
            _cam.nearClipPlane = Plugin.Cfg.FreeCamNearClip.Value;
            _cam.farClipPlane = Plugin.Cfg.FreeCamFarClip.Value;
            if (!_cam.enabled)
            {
                _cam.enabled = true;
            }
        }

        private static Camera FindSourceCamera()
        {
            Camera best = null;
            float bestDepth = float.NegativeInfinity;
            foreach (Camera c in Camera.allCameras)
            {
                if (c == null || c == _cam)
                {
                    continue;
                }

                if (c.depth >= 90f)
                {
                    continue; // UI camera renders on top of everything
                }

                if (c.cullingMask == 0)
                {
                    continue; // clear-only skybox camera
                }

                if (c.targetTexture != null)
                {
                    return c; // the live program camera renders into a RenderTexture
                }

                if (c.depth > bestDepth)
                {
                    bestDepth = c.depth;
                    best = c;
                }
            }

            return best;
        }

        private static void SyncFromSource(Camera source)
        {
            bool wasActive = _root.activeSelf;
            if (!wasActive)
            {
                _root.SetActive(true);
            }

            _cam.enabled = false;
            _cam.CopyFrom(source);
            _cam.tag = "Untagged";
            _cam.depth = source.depth + 10f;
            _cam.targetTexture = source.targetTexture;
            _cam.rect = source.rect;
            _cam.pixelRect = source.pixelRect;
            if (source.clearFlags == CameraClearFlags.Nothing || source.clearFlags == CameraClearFlags.Depth)
            {
                // CAM:Program uses clearFlags=Nothing because it shares its target with other passes. Our camera draws
                // the whole picture by itself, so give it a real sky colour clear to avoid stale pixels.
                _cam.clearFlags = CameraClearFlags.Skybox;
            }

            _cam.allowHDR = source.allowHDR;
            _cam.allowMSAA = source.allowMSAA;
            _cam.useOcclusionCulling = false;
            _cam.depthTextureMode = DepthTextureMode.None;

            UniversalAdditionalCameraData srcData = source.GetUniversalAdditionalCameraData();
            if (_urp == null)
            {
                _urp = _root.GetComponent<UniversalAdditionalCameraData>() ?? _root.AddComponent<UniversalAdditionalCameraData>();
            }

            CopyUrpData(srcData, _urp);
            _cam.enabled = true;
        }

        private static void CopyUrpData(UniversalAdditionalCameraData src, UniversalAdditionalCameraData dst)
        {
            if (src == null || dst == null)
            {
                return;
            }

            Type t = typeof(UniversalAdditionalCameraData);
            foreach (string name in UrpFieldsToCopy)
            {
                FieldInfo fi = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (fi != null)
                {
                    fi.SetValue(dst, fi.GetValue(src));
                }
            }

            FieldInfo xr = t.GetField("m_AllowXRRendering", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (xr != null)
            {
                xr.SetValue(dst, false);
            }
        }

        private static float NormalizePitch(float x)
        {
            if (x > 180f)
            {
                x -= 360f;
            }

            return Mathf.Clamp(x, -89f, 89f);
        }
    }
}
