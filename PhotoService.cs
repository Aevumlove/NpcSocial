using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ExposureUnnoticed2.Master.Stage;
using ExposureUnnoticed2.Object3D.Camera;
using ExposureUnnoticed2.Object3D.Player.Scripts;
using ExposureUnnoticed2.Scripts.InGame;
using SFM_custom_mission_v2;
using UnityEngine;

namespace NpcSocial
{
    public class PhotoCaptureResult
    {
        public string RelPath;
        public string Desc;
        public bool IsNsfw;
        public float FinalAspect;
        public bool PlayerInFrame;
        public bool FaceVisible;
        public float FaceU;
        public float FaceV;
        public float FaceRadius;

        public PhotoCaptureResult()
        {
            RelPath = "";
            Desc = "";
            FinalAspect = 16f / 9f;
        }
    }

    public static class PhotoService
    {
        private const int MaxCacheCount = 16;
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static readonly List<string> CacheOrder = new List<string>();

        private static bool imgMethodsInit;
        private static MethodInfo encodeJpgMethod;
        private static MethodInfo loadImageMethod;
        private static Type il2CppByteArrayType;

        private static void EnsureImageConversionMethods()
        {
            if (imgMethodsInit) return;
            imgMethodsInit = true;
            try
            {
                Type icType = typeof(ImageConversion);
                encodeJpgMethod = icType.GetMethod(
                    "EncodeToJPG",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new Type[] { typeof(Texture2D), typeof(int) },
                    null);

                MethodInfo[] methods = icType.GetMethods(BindingFlags.Public | BindingFlags.Static);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo m = methods[i];
                    if (m.Name != "LoadImage") continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 2 && ps[0].ParameterType == typeof(Texture2D))
                    {
                        loadImageMethod = m;
                        il2CppByteArrayType = ps[1].ParameterType;
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial PhotoService reflection init error: " + e.Message);
            }
        }

        public static string PhotosDir
        {
            get
            {
                string root = string.IsNullOrEmpty(SocialStore.DataDir)
                    ? Path.Combine(BepInEx.Paths.ConfigPath, "NpcSocial")
                    : SocialStore.DataDir;
                return Path.Combine(root, "photos");
            }
        }

        public static string ResolveFullPath(string relOrFullPath)
        {
            if (string.IsNullOrWhiteSpace(relOrFullPath)) return "";
            string clean = relOrFullPath.Trim();
            if (Path.IsPathRooted(clean)) return clean;
            string root = string.IsNullOrEmpty(SocialStore.DataDir)
                ? Path.Combine(BepInEx.Paths.ConfigPath, "NpcSocial")
                : SocialStore.DataDir;
            return Path.Combine(root, clean.Replace('/', Path.DirectorySeparatorChar));
        }

        public static bool CaptureSnapshot(out string relPath, out string desc, out bool isNsfw, out string err)
        {
            PhotoCaptureResult res;
            bool ok = CaptureSnapshotEx(out res, out err);
            relPath = ok && res != null ? res.RelPath : "";
            desc = ok && res != null ? res.Desc : "";
            isNsfw = ok && res != null && res.IsNsfw;
            return ok;
        }

        public static bool CaptureSnapshotEx(out PhotoCaptureResult result, out string err)
        {
            result = null;
            err = "";

            Camera cam = ResolveActiveCamera();
            if (cam == null)
            {
                err = L.T("当前画面没有可用的 3D 镜头，请进入场景后再拍照", "No 3D camera available here; enter a playable scene first");
                return false;
            }

            return CaptureFromPoseEx(
                cam.transform.position,
                cam.transform.rotation,
                cam.fieldOfView,
                16f / 9f,
                out result,
                out err);
        }

        public static bool CaptureFromPose(
            Vector3 pos,
            Quaternion rot,
            float fov,
            float aspect,
            out string relPath,
            out string desc,
            out bool isNsfw,
            out float finalAspect,
            out string err)
        {
            PhotoCaptureResult res;
            bool ok = CaptureFromPoseEx(pos, rot, fov, aspect, out res, out err);
            relPath = ok && res != null ? res.RelPath : "";
            desc = ok && res != null ? res.Desc : "";
            isNsfw = ok && res != null && res.IsNsfw;
            finalAspect = ok && res != null ? res.FinalAspect : aspect;
            return ok;
        }

        private static bool ppChecked;
        private static MethodInfo getPpCompMethod;
        private static PropertyInfo ppFogProp;
        private static PropertyInfo ppFogEnabledProp;

        private static void TryDisablePostProcessFog(GameObject camGo)
        {
            if (camGo == null) return;
            try
            {
                if (!ppChecked)
                {
                    ppChecked = true;
                    Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                    Type ppType = null;
                    for (int i = 0; i < asms.Length; i++)
                    {
                        ppType = asms[i].GetType("UnityEngine.Rendering.PostProcessing.PostProcessLayer", false);
                        if (ppType != null) break;
                    }
                    if (ppType != null)
                    {
                        MethodInfo[] gmCandidates = typeof(GameObject).GetMethods(BindingFlags.Public | BindingFlags.Instance);
                        for (int i = 0; i < gmCandidates.Length; i++)
                        {
                            MethodInfo m = gmCandidates[i];
                            if (m.Name == "GetComponent" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0)
                            {
                                getPpCompMethod = m.MakeGenericMethod(new Type[] { ppType });
                                break;
                            }
                        }
                        ppFogProp = ppType.GetProperty("fog", BindingFlags.Public | BindingFlags.Instance);
                        if (ppFogProp != null)
                        {
                            ppFogEnabledProp = ppFogProp.PropertyType.GetProperty("enabled", BindingFlags.Public | BindingFlags.Instance);
                        }
                    }
                }
                if (getPpCompMethod != null && ppFogProp != null && ppFogEnabledProp != null)
                {
                    object ppl = getPpCompMethod.Invoke(camGo, null);
                    if (ppl != null)
                    {
                        object fogObj = ppFogProp.GetValue(ppl, null);
                        if (fogObj != null && ppFogEnabledProp.CanWrite)
                        {
                            ppFogEnabledProp.SetValue(fogObj, false, null);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static GameObject CreatePhotoCameraObject(Camera baseCam, out Camera snapCam)
        {
            GameObject camGo = null;
            snapCam = null;
            try
            {
                if (PatchBaseCameraController.instance != null && PatchBaseCameraController.instance.gameObject != null)
                {
                    camGo = UnityEngine.Object.Instantiate<GameObject>(PatchBaseCameraController.instance.gameObject);
                    if (camGo != null)
                    {
                        camGo.name = "NpcSocialPhotoCam";
                        camGo.tag = "Untagged";

                        BaseCameraController bcc = camGo.GetComponent<BaseCameraController>();
                        if (bcc != null) UnityEngine.Object.DestroyImmediate(bcc);

                        Component al = camGo.GetComponent("AudioListener");
                        if (al != null) UnityEngine.Object.DestroyImmediate(al);

                        SphereCollider sc = camGo.GetComponent<SphereCollider>();
                        if (sc != null) UnityEngine.Object.DestroyImmediate(sc);

                        Rigidbody rb = camGo.GetComponent<Rigidbody>();
                        if (rb != null) UnityEngine.Object.DestroyImmediate(rb);

                        TryDisablePostProcessFog(camGo);
                        snapCam = camGo.GetComponent<Camera>();
                    }
                }
            }
            catch
            {
                if (camGo != null)
                {
                    try { UnityEngine.Object.DestroyImmediate(camGo); } catch { }
                    camGo = null;
                }
                snapCam = null;
            }

            if (camGo == null)
            {
                camGo = new GameObject("NpcSocialPhotoCam");
            }
            if (snapCam == null)
            {
                snapCam = camGo.GetComponent<Camera>();
                if (snapCam == null) snapCam = camGo.AddComponent<Camera>();
            }
            snapCam.CopyFrom(baseCam);
            snapCam.cullingMask = 205520855;
            return camGo;
        }

        public static bool CaptureFromPoseEx(
            Vector3 pos,
            Quaternion rot,
            float fov,
            float aspect,
            out PhotoCaptureResult result,
            out string err)
        {
            result = null;
            if (aspect <= 0.1f) aspect = 16f / 9f;
            if (aspect < 0.4f) aspect = 0.4f;
            if (aspect > 2.5f) aspect = 2.5f;
            err = "";

            Camera baseCam = ResolveActiveCamera();
            if (baseCam == null)
            {
                err = L.T("当前画面没有可用的 3D 镜头，请进入场景后再拍照", "No 3D camera available here; enter a playable scene first");
                return false;
            }

            if (fov <= 1f) fov = baseCam.fieldOfView;
            if (fov < 20f) fov = 20f;
            if (fov > 110f) fov = 110f;

            int width;
            int height;
            if (aspect >= 1f)
            {
                height = 540;
                width = Math.Max(360, Math.Min(1280, Mathf.RoundToInt(540f * aspect)));
            }
            else
            {
                width = 540;
                height = Math.Max(360, Math.Min(1280, Mathf.RoundToInt(540f / aspect)));
            }

            RenderTexture rt = null;
            Texture2D tex = null;
            GameObject camGo = null;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                string dir = PhotosDir;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                rt = RenderTexture.GetTemporary(width, height, 24);
                tex = new Texture2D(width, height, TextureFormat.RGB24, false);

                Camera snapCam;
                camGo = CreatePhotoCameraObject(baseCam, out snapCam);
                snapCam.enabled = false;
                snapCam.aspect = aspect;
                snapCam.fieldOfView = fov;
                snapCam.farClipPlane = 1000f;
                snapCam.clearFlags = CameraClearFlags.Skybox;
                snapCam.targetTexture = rt;

                camGo.transform.position = pos;
                camGo.transform.rotation = rot;
                snapCam.Render();

                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                tex.Apply();

                EnsureImageConversionMethods();
                if (encodeJpgMethod == null)
                {
                    err = L.T("图片编码接口不可用", "Image encoder unavailable");
                    return false;
                }

                object encodedObj = encodeJpgMethod.Invoke(null, new object[] { tex, 86 });
                ICollection<byte> col = encodedObj as ICollection<byte>;
                if (col == null || col.Count == 0)
                {
                    err = L.T("图片编码失败", "Failed to encode JPG");
                    return false;
                }

                byte[] bytes = new byte[col.Count];
                col.CopyTo(bytes, 0);

                string fileName = "snap_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + (Environment.TickCount & 0xffff) + ".jpg";
                string fullPath = Path.Combine(dir, fileName);
                File.WriteAllBytes(fullPath, bytes);
                string relPath = "photos/" + fileName;

                bool playerInFrame, faceVisible;
                float faceU, faceV, faceRadius;
                EvaluatePlayerInFrame(snapCam, pos, out playerInFrame, out faceVisible, out faceU, out faceV, out faceRadius);

                string desc;
                bool isNsfw;
                BuildScenePhotoMeta(playerInFrame, out desc, out isNsfw);

                result = new PhotoCaptureResult
                {
                    RelPath = relPath,
                    Desc = desc,
                    IsNsfw = isNsfw,
                    FinalAspect = aspect,
                    PlayerInFrame = playerInFrame,
                    FaceVisible = faceVisible,
                    FaceU = faceU,
                    FaceV = faceV,
                    FaceRadius = faceRadius
                };
                return true;
            }
            catch (Exception e)
            {
                err = L.T("拍照失败：", "Capture failed: ") + e.Message;
                Plugin.Log.LogWarning("NpcSocial PhotoService.CaptureFromPose error: " + e);
                return false;
            }
            finally
            {
                try { RenderTexture.active = prevActive; } catch { }
                if (camGo != null) { try { UnityEngine.Object.Destroy(camGo); } catch { } }
                if (rt != null) { try { RenderTexture.ReleaseTemporary(rt); } catch { } }
                if (tex != null) { try { UnityEngine.Object.Destroy(tex); } catch { } }
            }
        }

        public static Texture2D LoadTextureCached(string relOrFullPath)
        {
            if (string.IsNullOrWhiteSpace(relOrFullPath)) return null;
            string fullPath = ResolveFullPath(relOrFullPath);
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath)) return null;

            Texture2D existing;
            if (Cache.TryGetValue(fullPath, out existing) && existing != null)
            {
                CacheOrder.Remove(fullPath);
                CacheOrder.Add(fullPath);
                return existing;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                if (bytes == null || bytes.Length == 0) return null;

                EnsureImageConversionMethods();
                if (loadImageMethod == null || il2CppByteArrayType == null) return null;

                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                object ilBytes = Activator.CreateInstance(il2CppByteArrayType, new object[] { bytes });
                object loaded = loadImageMethod.Invoke(null, new object[] { tex, ilBytes });
                if (!(loaded is bool) || !(bool)loaded)
                {
                    UnityEngine.Object.Destroy(tex);
                    return null;
                }

                Cache[fullPath] = tex;
                CacheOrder.Remove(fullPath);
                CacheOrder.Add(fullPath);

                while (CacheOrder.Count > MaxCacheCount)
                {
                    string oldest = CacheOrder[0];
                    CacheOrder.RemoveAt(0);
                    Texture2D oldTex;
                    if (Cache.TryGetValue(oldest, out oldTex))
                    {
                        Cache.Remove(oldest);
                        if (oldTex != null)
                        {
                            try { UnityEngine.Object.Destroy(oldTex); } catch { }
                        }
                    }
                }

                return tex;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial PhotoService.LoadTextureCached error: " + e.Message);
                return null;
            }
        }

        public static bool IsInPlayableScene()
        {
            try
            {
                if (PlayerData.stage != StageType.None) return true;
            }
            catch
            {
            }
            try
            {
                if (PlayerController.Instance != null) return true;
            }
            catch
            {
            }
            try
            {
                InGameManager igm = InGameManager.Instance;
                if (igm != null && igm.InGameReferencer != null && igm.InGameReferencer.BaseCameraController != null) return true;
            }
            catch
            {
            }
            return false;
        }

        public static bool EnsureGameCameraReference()
        {
            try
            {
                if (PatchBaseCameraController.instance != null) return true;
            }
            catch
            {
            }
            try
            {
                InGameManager igm = InGameManager.Instance;
                if (igm != null && igm.InGameReferencer != null && igm.InGameReferencer.BaseCameraController != null)
                {
                    PatchBaseCameraController.instance = igm.InGameReferencer.BaseCameraController;
                    return true;
                }
            }
            catch
            {
            }
            try
            {
                BaseCameraController found = UnityEngine.Object.FindObjectOfType<BaseCameraController>();
                if (found != null)
                {
                    PatchBaseCameraController.instance = found;
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static Camera ResolveActiveCamera()
        {
            EnsureGameCameraReference();
            try
            {
                if (PatchBaseCameraController.instance != null)
                {
                    Camera cam = PatchBaseCameraController.instance.camera;
                    if (cam == null) cam = PatchBaseCameraController.instance.Camera;
                    if (cam != null && cam.enabled) return cam;
                }
            }
            catch
            {
            }
            try
            {
                return Camera.main;
            }
            catch
            {
                return null;
            }
        }

        private static void EvaluatePlayerInFrame(
            Camera snapCam,
            Vector3 camPos,
            out bool playerInFrame,
            out bool faceVisible,
            out float faceU,
            out float faceV,
            out float faceRadius)
        {
            playerInFrame = false;
            faceVisible = false;
            faceU = 0.5f;
            faceV = 0.72f;
            faceRadius = 0.065f;
            if (snapCam == null) return;

            try
            {
                Vector3 playerPos = PlayerData.position;
                try
                {
                    PlayerController pcPos = PlayerController.Instance;
                    if (pcPos != null) playerPos = pcPos.transform.position;
                }
                catch
                {
                }
                bool crouch = PlayerData.iscrouch;
                float crouchMul = crouch ? 0.62f : 1.0f;
                Vector3[] pts = new Vector3[]
                {
                    new Vector3(playerPos.x, playerPos.y + 0.45f * crouchMul, playerPos.z),
                    new Vector3(playerPos.x, playerPos.y + 0.85f * crouchMul, playerPos.z),
                    new Vector3(playerPos.x, playerPos.y + 1.25f * crouchMul, playerPos.z)
                };

                for (int i = 0; i < pts.Length; i++)
                {
                    Vector3 vp = snapCam.WorldToViewportPoint(pts[i]);
                    if (vp.z <= 0.2f || vp.z >= 35f) continue;
                    if (vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.02f || vp.y > 0.98f) continue;
                    if (IsCameraPointClear(camPos, pts[i], 0.45f))
                    {
                        playerInFrame = true;
                        break;
                    }
                }

                Vector3 headPt = new Vector3(playerPos.x, playerPos.y + (crouch ? 0.80f : 1.23f), playerPos.z);
                try
                {
                    PlayerController pc = PlayerController.Instance;
                    bool usedHeadBone = false;
                    if (pc != null && pc.PlayerAvatarObjectReferencer != null && pc.PlayerAvatarObjectReferencer.Head != null)
                    {
                        Transform headTf = pc.PlayerAvatarObjectReferencer.Head;
                        Vector3 hPos = headTf.position + headTf.up * 0.055f;
                        if ((hPos - playerPos).sqrMagnitude < 4.84f && Math.Abs(hPos.y - playerPos.y) < 1.9f)
                        {
                            headPt = hPos;
                            usedHeadBone = true;
                        }
                    }
                    if (!usedHeadBone && pc != null && pc.FaceCameraTarget != null)
                    {
                        Vector3 fcPos = pc.FaceCameraTarget.position;
                        if ((fcPos - playerPos).sqrMagnitude < 4.0f && Math.Abs(fcPos.y - playerPos.y) < 1.8f)
                        {
                            headPt = fcPos;
                        }
                    }
                }
                catch
                {
                }

                if (!ExposureHelper.IsCameraFacingBackOfPlayer(camPos, playerPos))
                {
                    Vector3 vpHead = snapCam.WorldToViewportPoint(headPt);
                    if (vpHead.z > 0.25f && vpHead.z < 18f
                        && vpHead.x >= 0.03f && vpHead.x <= 0.97f
                        && vpHead.y >= 0.03f && vpHead.y <= 0.97f
                        && IsCameraPointClear(camPos, headPt, 0.45f))
                    {
                        faceVisible = true;
                        faceU = vpHead.x;
                        faceV = vpHead.y;
                        Vector3 vpTop = snapCam.WorldToViewportPoint(headPt + snapCam.transform.up * 0.095f);
                        float r = Math.Abs(vpTop.y - vpHead.y);
                        if (r < 0.025f) r = 0.025f;
                        if (r > 0.14f) r = 0.14f;
                        faceRadius = r;
                        Plugin.Log.LogInfo("NpcSocial: face projected dy=" + Math.Round(headPt.y - playerPos.y, 2) + " u=" + Math.Round(faceU, 3) + " v=" + Math.Round(faceV, 3) + " r=" + Math.Round(faceRadius, 3));
                    }
                }
            }
            catch
            {
            }
        }

        private static bool IsCameraPointClear(Vector3 camPos, Vector3 targetPt, float endMargin)
        {
            Vector3 diff = targetPt - camPos;
            float dist = diff.magnitude;
            if (dist < 0.6f) return true;
            float rayLen = dist - endMargin;
            if (rayLen <= 0.05f) return true;
            Vector3 dir = diff / dist;
            RaycastHit hit;
            return !Physics.Raycast(camPos + dir * 0.15f, dir, out hit, rayLen, ~4, QueryTriggerInteraction.Ignore);
        }

        public static bool CreateFaceMosaicCopy(string sourceRelPath, float faceU, float faceV, float faceRadius, out string censoredRelPath, out string err)
        {
            censoredRelPath = "";
            err = "";
            if (string.IsNullOrWhiteSpace(sourceRelPath))
            {
                err = L.T("原图路径无效", "Invalid source image path");
                return false;
            }
            string fullSrc = ResolveFullPath(sourceRelPath);
            if (string.IsNullOrEmpty(fullSrc) || !File.Exists(fullSrc))
            {
                err = L.T("原图文件不存在", "Source image file not found");
                return false;
            }

            EnsureImageConversionMethods();
            if (loadImageMethod == null || il2CppByteArrayType == null || encodeJpgMethod == null)
            {
                err = L.T("图片处理接口不可用", "Image processing API unavailable");
                return false;
            }

            Texture2D tex = null;
            try
            {
                byte[] srcBytes = File.ReadAllBytes(fullSrc);
                if (srcBytes == null || srcBytes.Length == 0)
                {
                    err = L.T("原图为空", "Source image is empty");
                    return false;
                }

                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                object ilBytes = Activator.CreateInstance(il2CppByteArrayType, new object[] { srcBytes });
                object loaded = loadImageMethod.Invoke(null, new object[] { tex, ilBytes });
                if (!(loaded is bool) || !(bool)loaded)
                {
                    err = L.T("无法解码原图", "Failed to decode source image");
                    return false;
                }

                int w = tex.width;
                int h = tex.height;
                if (w < 16 || h < 16)
                {
                    err = L.T("图片尺寸过小", "Image dimensions too small");
                    return false;
                }

                float cu = Math.Max(0.05f, Math.Min(0.95f, faceU > 0f ? faceU : 0.5f));
                float cv = Math.Max(0.05f, Math.Min(0.95f, faceV > 0f ? faceV : 0.72f));
                float cr = Math.Max(0.025f, Math.Min(0.15f, faceRadius > 0f ? faceRadius : 0.065f));

                // Both WorldToViewportPoint and Texture2D.GetPixel/SetPixel use bottom-left origin (y=0 at bottom)
                int cx = Mathf.RoundToInt(cu * w);
                int cy = Mathf.RoundToInt(cv * h);
                int halfW = Math.Max(10, Mathf.RoundToInt(cr * h * 0.95f));
                int halfH = Math.Max(10, Mathf.RoundToInt(cr * h * 1.00f));
                int x0 = Math.Max(0, cx - halfW);
                int x1 = Math.Min(w - 1, cx + halfW);
                int y0 = Math.Max(0, cy - halfH);
                int y1 = Math.Min(h - 1, cy + halfH);

                int rectW = Math.Max(1, x1 - x0 + 1);
                int block = Math.Max(5, rectW / 7);

                for (int by = y0; by <= y1; by += block)
                {
                    int byEnd = Math.Min(y1, by + block - 1);
                    for (int bx = x0; bx <= x1; bx += block)
                    {
                        int bxEnd = Math.Min(x1, bx + block - 1);
                        float rSum = 0f;
                        float gSum = 0f;
                        float bSum = 0f;
                        int pxCount = 0;
                        for (int py = by; py <= byEnd; py++)
                        {
                            for (int px = bx; px <= bxEnd; px++)
                            {
                                Color c = tex.GetPixel(px, py);
                                rSum += c.r;
                                gSum += c.g;
                                bSum += c.b;
                                pxCount++;
                            }
                        }
                        if (pxCount > 0)
                        {
                            Color avg = new Color(rSum / pxCount, gSum / pxCount, bSum / pxCount, 1f);
                            for (int py = by; py <= byEnd; py++)
                            {
                                for (int px = bx; px <= bxEnd; px++)
                                {
                                    tex.SetPixel(px, py, avg);
                                }
                            }
                        }
                    }
                }
                tex.Apply();

                object encodedObj = encodeJpgMethod.Invoke(null, new object[] { tex, 88 });
                ICollection<byte> col = encodedObj as ICollection<byte>;
                if (col == null || col.Count == 0)
                {
                    err = L.T("马赛克图片编码失败", "Failed to encode blurred image");
                    return false;
                }

                byte[] outBytes = new byte[col.Count];
                col.CopyTo(outBytes, 0);

                string dir = PhotosDir;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string fileName = "mosaic_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + (Environment.TickCount & 0xffff) + ".jpg";
                string outFull = Path.Combine(dir, fileName);
                File.WriteAllBytes(outFull, outBytes);
                censoredRelPath = "photos/" + fileName;
                return true;
            }
            catch (Exception e)
            {
                err = L.T("打码失败：", "Blur failed: ") + e.Message;
                Plugin.Log.LogWarning("NpcSocial CreateFaceMosaicCopy error: " + e.Message);
                return false;
            }
            finally
            {
                if (tex != null)
                {
                    try { UnityEngine.Object.Destroy(tex); } catch { }
                }
            }
        }

        private static void BuildScenePhotoMeta(bool playerInFrame, out string desc, out bool isNsfw)
        {
            bool isAtHome = false;
            try
            {
                isAtHome = PlayerData.stage == StageType.Apart
                    || (PlayerData.stage == StageType.None && PlayerController.Instance != null);
            }
            catch
            {
                isAtHome = false;
            }

            string stage = isAtHome ? L.T("公寓", "Apartment") : StageNames.Display(PlayerData.stage.ToString());
            string timeText = PlayerData.isdaytime ? L.T("白天", "Daytime") : L.T("夜晚", "Nighttime");
            ExposedParts eff = ExposureHelper.GetEffectiveExposedParts();
            bool exposed = ExposureHelper.IsPlayerActuallyExposed();

            isNsfw = playerInFrame && exposed;

            NpcContact companion = NpcPresenceManager.ActiveContact;
            bool withCompanion = companion != null && NpcPresenceManager.Phase != VisitPhase.None;

            if (!playerInFrame)
            {
                desc = isAtHome
                    ? L.T(timeText + "在公寓房间里随手拍下的室内照片", timeText + " indoor photo inside the apartment")
                    : L.T(timeText + "在" + stage + "拍下的环境风景照", timeText + " scenery shot at " + stage);
                return;
            }

            if (exposed)
            {
                string partText = eff != ExposedParts.None ? eff.ToString() : L.T("露出", "exposure");
                if (withCompanion)
                {
                    desc = L.T(
                        timeText + "在" + stage + "和" + companion.Name + "待在一起时偷偷拍下的大尺度露出抓拍（" + partText + "）",
                        timeText + " daring exposure snapshot with " + companion.Name + " at " + stage + " (" + partText + ")");
                }
                else if (isAtHome)
                {
                    desc = L.T(
                        timeText + "在公寓家里偷偷拍下的私密露出自拍（" + partText + "）",
                        timeText + " private exposed selfie at home in the apartment (" + partText + ")");
                }
                else
                {
                    desc = L.T(
                        timeText + "在" + stage + "冒险拍下的大尺度露出抓拍（" + partText + "）",
                        timeText + " risky public exposure snapshot at " + stage + " (" + partText + ")");
                }
            }
            else
            {
                if (withCompanion)
                {
                    desc = L.T(
                        timeText + "在" + stage + "和" + companion.Name + "一起散步时拍下的留念",
                        timeText + " snapshot hanging out with " + companion.Name + " at " + stage);
                }
                else if (isAtHome)
                {
                    desc = L.T(
                        timeText + "在公寓家里随手拍下的日常自拍",
                        timeText + " casual selfie at home in the apartment");
                }
                else
                {
                    desc = L.T(
                        timeText + "在" + stage + "随手拍下的自拍/现场照片",
                        timeText + " selfie/snapshot at " + stage);
                }
            }
        }
    }
}
