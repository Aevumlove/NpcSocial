using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using SFM_custom_mission_v2.UI;

namespace NpcSocial
{
    [BepInPlugin("NpcSocial", "NpcSocial", "0.1.5")]
    [BepInDependency("SFM_custom_mission_v2", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("PhotoMode", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BasePlugin
    {
#if DEFAULT_LANG_EN
        internal const string DefaultLanguage = "en";
#else
        internal const string DefaultLanguage = "zh";
#endif

        internal static ManualLogSource Log;
        internal static ConfigFile PluginConfig;
        internal static Harmony HarmonyInstance;
        internal static ConfigEntry<string> Language;
        internal static ConfigEntry<string> ToggleKey;
        internal static ConfigEntry<string> CameraKey;
        internal static ConfigEntry<bool> BlockGameShortcuts;
        internal static ConfigEntry<bool> ShowRelationDebug;
        internal static ConfigEntry<bool> ShowNpcHud;
        internal static ConfigEntry<bool> EnableShutterFlash;
        internal static ConfigEntry<bool> AutoEncounters;
        internal static ConfigEntry<bool> ProactiveDms;
        internal static ConfigEntry<bool> AutoAmbientFeed;
        internal static ConfigEntry<bool> EnableIntimateMode;
        internal static ConfigEntry<bool> EnableWitnessPosts;
        internal static ConfigEntry<bool> WitnessAutoMosaicFace;
        internal static ConfigEntry<bool> UseVisualExposureBridge;
        internal static ConfigEntry<bool> PauseBackgroundEvents;
        internal static ConfigEntry<bool> AiEnabled;
        internal static ConfigEntry<string> AiApiUrl;
        internal static ConfigEntry<string> AiApiKey;
        internal static ConfigEntry<string> AiModel;
        internal static ConfigEntry<float> AiTemperature;
        internal static ConfigEntry<int> AiTimeoutSeconds;
        internal static ConfigEntry<int> AiContextChatCount;
        internal static ConfigEntry<int> AiContextMemoryCount;
        internal static ConfigEntry<bool> JudgeEnabled;
        internal static ConfigEntry<string> JudgeApiUrl;
        internal static ConfigEntry<string> JudgeApiKey;
        internal static ConfigEntry<string> JudgeModel;
        internal static ConfigEntry<float> JudgeTemperature;
        internal static ConfigEntry<bool> JudgeVisionEnabled;
        internal static ConfigEntry<string> CustomSystemPrefix;
        internal static ConfigEntry<string> CustomPromptFile;
        internal static ConfigEntry<string> CustomPromptMode;
        internal static ConfigEntry<bool> CustomPromptApplyToJudge;

        public override void Load()
        {
            Log = base.Log;
            PluginConfig = base.Config;

            Language = base.Config.Bind<string>(
                "General",
                "Language",
                DefaultLanguage,
                "UI and AI prompt language: zh (Simplified Chinese) or en (English). Can also be switched in Settings.");

            ToggleKey = base.Config.Bind<string>(
                "Controls",
                "ToggleKey",
                "J",
                "游戏内打开/关闭 NPC 社交界面的快捷键（默认为 J，也可点击手机桌面按钮）。");

            CameraKey = base.Config.Bind<string>(
                "Controls",
                "CameraKey",
                "P",
                "游戏内自由取景拍照快捷键（默认为 P，轻按流动时间拍、长按时停拍；不与 B 键冲突，也可从相册/聊天触发）。");

            BlockGameShortcuts = base.Config.Bind<bool>(
                "Controls",
                "BlockGameShortcuts",
                true,
                "打开社交界面时屏蔽原版游戏菜单快捷键与已知插件热键（不影响打字；若遇兼容性问题可设为 false）。");

            ShowRelationDebug = base.Config.Bind<bool>(
                "UI",
                "ShowRelationDebug",
                false,
                "显示关系数值与调试进度条（关闭时仅显示自然行为线索）。");

            ShowNpcHud = base.Config.Bind<bool>(
                "UI",
                "ShowNpcHud",
                true,
                "3D 场景中显示简洁 NPC 位置标记与顶部状态角标（靠近时自动隐藏避免遮挡画面）。");

            EnableShutterFlash = base.Config.Bind<bool>(
                "UI",
                "EnableShutterFlash",
                true,
                "拍照确认瞬间显示白色快门闪光特效。");

            AutoEncounters = base.Config.Bind<bool>(
                "Gameplay",
                "AutoEncounters",
                true,
                "进入常去地点时有概率偶遇对应联系人（不会在你躲藏或被警觉时打扰）。");

            ProactiveDms = base.Config.Bind<bool>(
                "Gameplay",
                "ProactiveDms",
                true,
                "联系人在换地点、夜晚或长时间未联系时主动发私信关心你。");

            AutoAmbientFeed = base.Config.Bind<bool>(
                "Gameplay",
                "AutoAmbientFeed",
                true,
                "自动由 AI 定时在 Skyline（及少量现实动态）生成背景板网友帖子，保持社区活跃。");

            EnableIntimateMode = base.Config.Bind<bool>(
                "Gameplay",
                "EnableIntimateMode",
                false,
                "允许关系达到「亲密」阶段（好感≥80/信任≥60/欲望≥70）时在 3D 近身菜单解锁高阶亲密互动（男性 NPC 触发原生互动，女性 NPC 触发亲密贴近）。");

            EnableWitnessPosts = base.Config.Bind<bool>(
                "Gameplay",
                "EnableWitnessPosts",
                true,
                "在室外露出被路人发现时，有概率触发路人静默抓拍并发布目击帖到 Skyline。");

            WitnessAutoMosaicFace = base.Config.Bind<bool>(
                "Gameplay",
                "WitnessAutoMosaicFace",
                false,
                "路人偷拍发布到 Skyline 时自动对主角面部打马赛克（开启后视为未露脸、不涨现实熟人怀疑度）。");

            UseVisualExposureBridge = base.Config.Bind<bool>(
                "Gameplay",
                "UseVisualExposureBridge",
                true,
                "检测到工坊视觉判定插件（SfmFix.VisualExposure）时，优先联动其真实视觉视线与部位判定（路人偷拍/望风/现场挑战）。");

            PauseBackgroundEvents = base.Config.Bind<bool>(
                "Gameplay",
                "PauseBackgroundEvents",
                false,
                "开启免打扰模式：暂停后台主动私信、随机偶遇、自动刷动态与路人偷拍（零后台 AI 消耗，重启保持状态，手动操作不受影响）。");

            AiEnabled = base.Config.Bind<bool>(
                "AI",
                "Enabled",
                true,
                "是否启用 OpenAI 兼容接口生成 NPC 回复；关闭或未填写配置时自动使用本地测试回复。");

            AiApiUrl = base.Config.Bind<string>(
                "AI",
                "ApiUrl",
                "",
                "OpenAI 兼容接口地址，例如 https://api.openai.com/v1 或 http://127.0.0.1:11434/v1；留空则使用本地测试回复。");

            AiApiKey = base.Config.Bind<string>(
                "AI",
                "ApiKey",
                "",
                "API 密钥（仅保存在本地 BepInEx/config/NpcSocial.cfg，不会写入存档或日志）；留空则使用本地测试回复。");

            AiModel = base.Config.Bind<string>(
                "AI",
                "Model",
                "",
                "模型名称；留空则使用本地测试回复。");

            AiTemperature = base.Config.Bind<float>(
                "AI",
                "Temperature",
                0.85f,
                "AI 生成温度（0.0 - 2.0）。");

            AiTimeoutSeconds = base.Config.Bind<int>(
                "AI",
                "TimeoutSeconds",
                45,
                "AI 请求超时时间（秒）。");

            AiContextChatCount = base.Config.Bind<int>(
                "AI",
                "ContextChatMessages",
                40,
                "1v1 对话时发送给 AI 的最近聊天记录条数（建议 20~100，默认 40）。");

            AiContextMemoryCount = base.Config.Bind<int>(
                "AI",
                "ContextMemoryEntries",
                24,
                "1v1 对话时注入给 AI 的长期记忆条数（建议 10~60，默认 24）。");

            JudgeEnabled = base.Config.Bind<bool>(
                "AI_Judge",
                "Enabled",
                true,
                "是否启用副接口异步判定（好感/信任/欲望/怀疑度/说漏嘴检测/记忆提炼）；不影响聊天气泡出字速度。");

            JudgeApiUrl = base.Config.Bind<string>(
                "AI_Judge",
                "ApiUrl",
                "",
                "裁判模型接口地址（留空则自动复用 [AI] ApiUrl）。");

            JudgeApiKey = base.Config.Bind<string>(
                "AI_Judge",
                "ApiKey",
                "",
                "裁判模型 API Key（留空则自动复用 [AI] ApiKey；不写日志/存档）。");

            JudgeModel = base.Config.Bind<string>(
                "AI_Judge",
                "Model",
                "",
                "裁判/识图模型名称（留空则自动复用 [AI] Model，推荐 gemini-3.1-flash-lite）。");

            JudgeTemperature = base.Config.Bind<float>(
                "AI_Judge",
                "Temperature",
                0.25f,
                "裁判模型生成温度（建议 0.1 - 0.35，保证 JSON 判定稳定）。");

            JudgeVisionEnabled = base.Config.Bind<bool>(
                "AI_Judge",
                "VisionEnabled",
                true,
                "拍照配图或发图时调用支持识图的模型读取 3D 截图内容。");

            CustomSystemPrefix = base.Config.Bind<string>(
                "AI_Prompt",
                "CustomSystemPrefix",
                "",
                "自定义系统核心提示词（支持短文本直接填写；长文本建议写入 BepInEx/config/NpcSocial/custom_prompt.txt）。");

            CustomPromptFile = base.Config.Bind<string>(
                "AI_Prompt",
                "CustomPromptFile",
                "custom_prompt.txt",
                "位于 BepInEx/config/NpcSocial/ 下的多行自定义系统提示词文件名（UTF-8，# 开头行为注释）；若文件含有效内容会优先/合并注入。");

            CustomPromptMode = base.Config.Bind<string>(
                "AI_Prompt",
                "CustomPromptMode",
                "prepend",
                "自定义提示词生效方式：prepend（前置注入，默认）、append（后置追加）、replace（替换角色核心系统模板，支持 {{npc_name}} / {{default_prompt}} 等占位符）。");

            CustomPromptApplyToJudge = base.Config.Bind<bool>(
                "AI_Prompt",
                "ApplyToJudge",
                true,
                "是否同时将自定义前置提示词注入副接口（裁判/识图/背景帖）系统提示词，减少审查拦截。");

            string dataDir = Path.Combine(Paths.ConfigPath, "NpcSocial");
            SocialStore.Load(dataDir);
            ChatService.EnsureCustomPromptFile(dataDir);

            try
            {
                Harmony harmony = new Harmony("npcsocial.core");
                HarmonyInstance = harmony;
                int ok = 0;
                int fail = 0;
                Type[] corePatches = new Type[]
                {
                    typeof(TickPatch),
                    typeof(CursorSetDisplayPatch),
                    typeof(CameraLockPatch),
                    typeof(InputBlockPatch)
                };
                for (int i = 0; i < corePatches.Length; i++)
                {
                    Type t = corePatches[i];
                    try
                    {
                        harmony.CreateClassProcessor(t).Patch();
                        ok++;
                    }
                    catch (Exception pe)
                    {
                        fail++;
                        Log.LogWarning("NpcSocial: patch skipped for " + t.Name + ": " + pe.Message);
                    }
                }
                if (BlockGameShortcuts != null && BlockGameShortcuts.Value)
                {
                    Type[] shortcutPatches = new Type[]
                    {
                        typeof(InputManagerIsDownFramePatch),
                        typeof(InputManagerIsDownPatch),
                        typeof(InputManagerIsUpFramePatch),
                        typeof(InGameMenuOpenBlockPatch),
                        typeof(InventoryOpenBlockPatch),
                        typeof(MissionMenuOpenBlockPatch),
                        typeof(PlayerOpenClothesBlockPatch),
                        typeof(PlayerCloseClothesBlockPatch),
                        typeof(PlayerDropClothesBlockPatch),
                        typeof(PlayerChangeClothesBlockPatch)
                    };
                    for (int i = 0; i < shortcutPatches.Length; i++)
                    {
                        Type st = shortcutPatches[i];
                        try
                        {
                            harmony.CreateClassProcessor(st).Patch();
                            ok++;
                        }
                        catch (Exception pe)
                        {
                            fail++;
                            Log.LogWarning("NpcSocial: patch skipped for " + st.Name + ": " + pe.Message);
                        }
                    }
                    InputPatchExtras.TryPatchManagedThirdParty(harmony, ref ok, ref fail);
                }
                Log.LogInfo("NpcSocial: Harmony patches applied (ok=" + ok + ", fail=" + fail + ")");
            }
            catch (Exception e)
            {
                Log.LogWarning("NpcSocial: Harmony patch failed: " + e.Message);
            }

            PluginGUI.RegisterApp(new SocialApp());

            int contactCount = 0;
            lock (SocialStore.Sync)
            {
                if (SocialStore.Data != null && SocialStore.Data.Contacts != null)
                {
                    contactCount = SocialStore.Data.Contacts.Count;
                }
            }

            Log.LogInfo("NpcSocial loaded: contacts=" + contactCount + ", aiConfigured=" + (ChatService.IsConfigured() ? "yes" : "no") + ", judgeConfigured=" + (ChatService.IsJudgeConfigured() ? "yes" : "no"));
        }
    }
}
