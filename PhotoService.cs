using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SFM_custom_mission_v2;
using UnityEngine;

namespace NpcSocial
{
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
            relPath = "";
            desc = "";
            isNsfw = false;
            err = "";

            Camera cam = ResolveActiveCamera();
            if (cam == null)
            {
                err = "当前画面没有可用的 3D 镜头，请进入场景后再拍照";
                return false;
            }

            float unusedAspect;
            return CaptureFromPose(
                cam.transform.position,
                cam.transform.rotation,
                cam.fieldOfView,
                16f / 9f,
                out relPath,
                out desc,
                out isNsfw,
                out unusedAspect,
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
            relPath = "";
            desc = "";
            isNsfw = false;
            if (aspect <= 0.1f) aspect = 16f / 9f;
            if (aspect < 0.4f) aspect = 0.4f;
            if (aspect > 2.5f) aspect = 2.5f;
            finalAspect = aspect;
            err = "";

            Camera baseCam = ResolveActiveCamera();
            if (baseCam == null)
            {
                err = "当前画面没有可用的 3D 镜头，请进入场景后再拍照";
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

                camGo = new GameObject("NpcSocialPhotoCam");
                Camera snapCam = camGo.AddComponent<Camera>();
                snapCam.CopyFrom(baseCam);
                try
                {
                    if (PatchBaseCameraController.instance != null && PatchBaseCameraController.instance.tpsCameraMask != 0)
                    {
                        snapCam.cullingMask = PatchBaseCameraController.instance.tpsCameraMask;
                    }
                }
                catch
                {
                }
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
                    err = "图片编码接口不可用";
                    return false;
                }

                object encodedObj = encodeJpgMethod.Invoke(null, new object[] { tex, 86 });
                ICollection<byte> col = encodedObj as ICollection<byte>;
                if (col == null || col.Count == 0)
                {
                    err = "图片编码失败";
                    return false;
                }

                byte[] bytes = new byte[col.Count];
                col.CopyTo(bytes, 0);

                string fileName = "snap_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + (Environment.TickCount & 0xffff) + ".jpg";
                string fullPath = Path.Combine(dir, fileName);
                File.WriteAllBytes(fullPath, bytes);
                relPath = "photos/" + fileName;

                BuildScenePhotoMeta(out desc, out isNsfw);
                return true;
            }
            catch (Exception e)
            {
                err = "拍照失败：" + e.Message;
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

        private static Camera ResolveActiveCamera()
        {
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

        private static void BuildScenePhotoMeta(out string desc, out bool isNsfw)
        {
            string stage = StageNames.Display(PlayerData.stage.ToString());
            string timeText = PlayerData.isdaytime ? "白天" : "夜晚";
            bool exposed = false;
            try
            {
                exposed = PlayerData.exposed != ExposedParts.None
                    || PlayerData.isshowingoff
                    || PlayerData.inopentoilet
                    || PlayerData.isbukkake
                    || PlayerData.isecstasy;
            }
            catch
            {
                exposed = false;
            }

            isNsfw = exposed;

            NpcContact companion = NpcPresenceManager.ActiveContact;
            bool withCompanion = companion != null && NpcPresenceManager.Phase != VisitPhase.None;

            if (exposed)
            {
                if (withCompanion)
                {
                    desc = timeText + "在" + stage + "和" + companion.Name + "待在一起时偷偷拍下的大尺度露出抓拍（" + PlayerData.exposed + "）";
                }
                else
                {
                    desc = timeText + "在" + stage + "冒险拍下的大尺度露出抓拍（" + PlayerData.exposed + "）";
                }
            }
            else
            {
                if (withCompanion)
                {
                    desc = timeText + "在" + stage + "和" + companion.Name + "一起散步时拍下的留念";
                }
                else
                {
                    desc = timeText + "在" + stage + "随手拍下的现场照片";
                }
            }
        }
    }
}
