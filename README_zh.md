[English](README.md) | **简体中文**

# NpcSocial (`v0.1.5`)

《Secret Flasher Manaka》的游戏内 **双身份 AI 社交平台 + 3D NPC 实体互动** BepInEx 6 (IL2CPP) Mod。

现已支持 **简体中文 / English 完整双语**（支持设置页一键实时切换，并提供中文默认版 `NpcSocial.dll` 与英文默认版 `NpcSocial_en.dll` 双构建）。无需外部 Node.js 后端，单 DLL 即装即用；未配置 API Key 时内置本地测试回复，接入任意 OpenAI 兼容接口（与可选副裁判/识图模型）即可解锁完整 AI 对话、记忆提炼、多模态识图与后台动态生成。

---

## 核心特性

- **双身份社交系统**：
  - **现实侧 `Message`**：与现实熟人（`藤原凛`、`白石彩` 等）私聊/群聊、线下见面、好感/信任/欲望与怀疑值机制；当怀疑值升高时触发否认/岔开话题/坦白等掉马危机应对（按是否存在 Skyline 知名度智能区分台词）。
  - **里世界 `Skyline`**：匿名账号 `M-chan`（初始搭档 `Ren`），支持发动态、配图、实时热搜话题榜（Top 5 热度排行/筛选/流量加成）、评论、点赞、搜索、拉黑与热帖联动。
- **混合性别背景板社区 & 懒转正**：定时由 AI 生成贴近真实口语的网友发帖与互动，点进任意网友主页发起私聊即可转正为长期联系人并约到 3D 线下。
- **真 3D 自由拍照（`P` 键）+ 本地相册 + 面部打码 + AI 识图**：支持公寓室内外时间流动 / 长按时停抓拍与快门闪光，提供一键面部打码/还原、手动编辑识图描述与 `[18+]` 切换，并支持私聊/发帖 AI 识图交互。
- **路人目击偷拍**：仅在未穿闭拢大衣/卫衣、确实有其他路人注意并直视玩家且眼到玩家 `Physics.Raycast` 视线无遮挡时才会触发路人静默抓拍并发布到 Skyline。
- **3D NPC 实体陪伴玩法**：约出角色走近交互，支持当面聊、一起逛街（跨场景切图跟随 & 地点打卡）、一起合照、帮我望风（排除同行 NPC 后的真实路人距测）、3 种现场挑战及可选开启的亲密互动（`EnableIntimateMode`）。
- **打字防误触 & 换装动作锁**：打开社交界面期间自动隔离原版菜单、`PhotoMode`（B 键）、`CMv2` 热键，并锁定原版穿脱衣/丢衣服动作与 `CosplayAsCoat` 热键，避免打字时误脱衣服。
- **双模型分工 & 自定义核心提示词 `[AI_Prompt]`**：支持主写手与副裁判/识图模型独立配置，并提供 `BepInEx/config/NpcSocial/custom_prompt.txt` 与设置页前置/后置/模板替换模式。

---

- **AI 费用实测参考**：作者连续一周高频测试完整流程（聊天 + 裁判 + 识图 + 背景动态）累计仅花费 **￥0.28（不到 3 毛钱）**；也可使用智谱免费模型（`glm-4-flash` / `glm-4.7-flash`）或本地 Ollama 零成本游玩，配合顶部栏「免打扰」按钮可随时暂停后台触发。

---

## 更新日志（`v0.1.5`）

- **全量中英双语支持（`Loc.cs`）**：完整本地化所有手机界面（OS 桌面/动态/消息/群聊/相册/通知/个人主页/设置）、3D 浮标/交互菜单、默认联系人/群聊存档、路人动态/偷拍文案、AI System Prompt / 裁判 / 多模态识图提示词以及本地离线回复。
- **设置页一键语言切换 & 双版本构建**：在设置页顶部新增语言一键切换按钮（写入 `[General] Language`），同时在 Releases 中提供英文默认版 `NpcSocial_en.dll`（`-Lang en` / `DEFAULT_LANG_EN`）与中文默认版 `NpcSocial.dll`（`-Lang zh`）。
- **API 地址自动补全 & HTML 错误诊断**：自动补全 `/v4`（如智谱 BigModel）和纯域名根路径至 `.../chat/completions`，并检测反代/404 返回 HTML 网页的情况直接给出明确提示，不再抛出 `JsonReaderException`。

### 更早更新（`v0.1.4`）

- **一键「免打扰 / 暂停后台」开关**：顶部栏与设置页随时切换（写入配置重启保持），关闭后台主动私信、偶遇、自动刷帖与路人偷拍，零未读打扰、零后台消耗。
- **工坊视觉判定 `SfmFix.VisualExposure` 零依赖软联动**：检测到 `SfmFix.VisualExposure.dll` 时自动接管路人偷拍、同行望风、露出挑战与熟人撞见的真实视线/部位判定（设置可关）。
- **NPC 上下文与记忆大幅扩容 + 三档预设**：单 NPC 记忆扩至 60 条（每条 200 字）、聊天存 300 条、群聊存 240 条；1v1 默认注入 24 记忆 / 40 聊天（可在设置切至最高 60 记忆 / 100 聊天），群聊注入最近 20 条群聊记录与发言人记忆。
- **思考型模型兼容 & 连接诊断优化**：兼容智谱 `glm-4.7-flash` 等思考模型（自动禁用思考链/剥离 `<think>`/放宽测试上限并报错诊断）。

### 更早更新（`v0.1.3`）

- **修复点右上角 `×` 关闭手机后无法转动视角/隐藏鼠标**：追踪打开界面时关闭的原版菜单状态，关闭后强制恢复锁定并隐藏鼠标。
- **修复穿闭合大衣/短裙仍反复触发望风刷屏与线下光圈涨怀疑度**：统一实际露出判定（排除闭合大衣/卫衣及 `HipCrouch` 假阳性），望风改为仅在风险升档或真实露出恢复后提醒。
- **修复拍照时头发与脸部错位 & 支持家里公寓拍照**：拍照时暂停 `LookAtController`，非时停时解除 `PhotoMode` 锁头骨骼与 `DynamicBone` 冲突，克隆主相机渲染管线（`cullingMask = 205520855`），并解锁公寓（`Apart`）自由取景。
- **拍照、面部打码与隐私升级**：修复空景误判 R18、新增快门闪光（`EnableShutterFlash`）、基于头部骨骼投影的面部打码/还原与偷拍自动打码（`WitnessAutoMosaicFace`）、偷拍背面不露脸判定、相册手动编辑 AI 识图描述与 `[18+]` 切换，并强化发图认出玩家本人。
- **Skyline 热搜榜 & 活人感发帖优化**：新增 Top 5 实时热搜话题榜与流量加成，精简动态生成接口修复 `TaskCanceledException` 超时并重写为高活人感口语风格，修复作者栏间距、字体符号方块及群聊/AI 报错提示。

### 更早更新（`v0.1.2`）

- **修复穿大衣/无人看到也会触发路人偷拍**：移除把 `PlayerData.BaseDetection >= 0.42`（裸体度）当成路人发现进度的误判，增加大衣/卫衣闭合覆盖判定，要求真实其他路人注视起疑且眼到玩家射线无遮挡才会拍照。
- **修复望风模式误报“有人看过来”**：望风预警改为检查其他路人真实注视状态，不再误读裸体度。
- **防止打字触发第三方穿脱衣快捷键**：锁定 `PlayerClothesAction.OpenClothes/CloseClothes`、`PlayerClothes.DropClothes/OnChangeClothes` 及可选 `CosplayAsCoat` 更新循环。
- **切图邀约防护**：禁止在 `PlayerData.stagechanged` 切图过渡帧生成 NPC。

---

## 运行环境与前置依赖

- **游戏版本**：`Secret Flasher Manaka` v1.1.3（Unity 2022.3.62 / IL2CPP）
- **必需前置**：
  - `BepInEx 6 (Unity.IL2CPP)` —— 推荐 `be.788+`
  - `SFM_custom_mission_v2.dll` (`2.4.0`) —— 提供手机入口、字体与基础交互封装
- **可选适配**：
  - `SfmFix.VisualExposure.dll`（存在时自动软联动真实视觉视线与可见部位判定）
  - `PhotoMode.dll` / `CosplayAsCoat.dll`（存在时在打开手机期间自动屏蔽 B 键拍照与脱衣快捷键误触）

---

## 模块结构（24 个 `.cs` 源码文件）

| 文件 | 职责 |
|---|---|
| `Plugin.cs` | BepInEx 插件入口、配置绑定（`General` / `Controls` / `UI` / `Gameplay` / `AI` / `AI_Judge` / `AI_Prompt`）与显式 Harmony 补丁注册 |
| `Loc.cs` | 中英双语本地化核心（`zh` / `en`）、`DEFAULT_LANG_EN` 默认语言切换、玩家名与频道标签适配 |
| `SocialModels.cs` | 存档、联系人、动态帖、评论、相册、背景账号与群聊数据结构 |
| `SocialStore.cs` | `save.json` 线程安全持久化、预设角色、外观池与背景网友转正逻辑 |
| `ChatService.cs` | OpenAI 兼容写手/裁判/Vision 识图请求、异步好感/怀疑度/记忆判定、自定义提示词注入、掉马危机结算 |
| `NpcPresenceManager.cs` | 3D `Object_NPC` 生成（含 `IncRef/DecRef` 生命周期）、寻路、近身交互菜单、望风检测、切图跟随与现场挑战 |
| `NpcBeaconHud.cs` | 3D 场景精简半透明浮标与右上角状态角标（近身 4.8m 内自动隐藏） |
| `AmbientDirector.cs` | 偶遇、主动私信与 Skyline 背景网友自动发帖调度 |
| `WitnessPaparazziDirector.cs` | 室外露出被发现时的路人静默偷拍与 `Physics.Raycast` 避障取景 |
| `PhotoService.cs` | 独立虚拟相机离屏渲染拍照与本地相册 PNG 保存 |
| `PhotoCameraDirector.cs` | `P` 键自由取景相机控制（WASD/鼠标视角/滚轮缩放/时停） |
| `VisualExposureBridge.cs` | 工坊视觉判定插件 `SfmFix.VisualExposure` 零强依赖反射桥接 |
| `SocialApp.cs` | 注册到 `SFM_custom_mission_v2` 手机桌面入口 |
| `SocialOverlay.cs` | 手机界面开关状态、鼠标锁定保存/恢复与关闭后防串键缓冲期 |
| `SocialOverlayView.cs` | 主窗口框架、顶部栏、桌面屏幕、输入焦点判定与全局按键处理 |
| `SocialOverlayView.Feed.cs` | Skyline / 现实动态流、发帖编辑器与帖子详情页 |
| `SocialOverlayView.Chat.cs` | 私信列表、泡泡聊天、危机摊牌卡与多人主题群聊 |
| `SocialOverlayView.Album.cs` | 本地相册浏览、大图灯箱、AI 识图与选图配图 |
| `SocialOverlayView.Extras.cs` | 通知中心、路人个人主页与转正交互 |
| `SocialOverlayView.ProfileSettings.cs` | 个人档案编辑、主/副 AI 设置、`[AI_Prompt]` 管理与数据清理 |
| `UiKit.cs` | UGUI / TextMeshPro 组件封装 |
| `ActionFactories.cs` | IL2CPP `UnityAction` / `Il2CppSystem.Action` 委托桥接 |
| `InputAndCursorPatch.cs` | 鼠标显隐、镜头冻结、`InputResolver`、`InputManager` 与菜单/`CMv2`/`PhotoMode` 按键隔离补丁 |
| `TickPatch.cs` | 挂接 `PluginGUI.Update` 的主线程队列与游戏内各子系统帧更新 |

---

## 本地编译方式

项目使用 **C# 5 (`/langversion:5`)**（通过系统自带 .NET Framework `csc.exe` 编译，直接引用游戏运行时 `.NET 6` 与 `BepInEx\interop` 程序集，无需额外安装完整 .NET SDK）：

```powershell
# 中文默认版 -> bin\NpcSocial.dll
powershell -ExecutionPolicy Bypass -File .\build.ps1 -GameDir "D:\Games\SecretFlasherManaka" -Lang zh

# 英文默认版 -> bin\NpcSocial_en.dll
powershell -ExecutionPolicy Bypass -File .\build.ps1 -GameDir "D:\Games\SecretFlasherManaka" -Lang en
```

也支持通过环境变量或额外参数指定路径：

```powershell
$env:SFM_GAME_DIR = "D:\Games\SecretFlasherManaka"
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

如果系统自带的 `.NET 6` 运行时不在默认 `C:\Program Files\dotnet\shared\Microsoft.NETCore.App\6.*`（且游戏目录下无 `dotnet\`），可加 `-DotNetDir "你的 .NET 6 目录"`。  
编译成功后会输出到 `bin\NpcSocial.dll`（或加 `-Lang en` 输出 `bin\NpcSocial_en.dll`），按需二选一复制到游戏 `BepInEx\plugins\` 即可运行。

---

## 二次开发 / IL2CPP 避坑指南

欢迎提 Issue 或 PR，改动核心逻辑前请务必注意以下 IL2CPP 坑点：

1. **保持 C# 5 语法**：构建脚本使用 `/langversion:5`，请勿使用 `?.`、`$""`、`out var`、表达式体成员或模式匹配。
2. **`Object_NPC` 引用计数**：通过 `SFM_custom_mission_v2.Objects.Object_NPC` 生成的 3D NPC 继承自 `ProgramReferencedObject`，生成后必须调用 `IncRef()`，清理时调用 `DecRef()`，否则会在下一帧被本体 `CleanupObjects()` 销毁。
3. **慎用底层原生 Harmony 补丁**：
   - 切勿 hook `CursorController.OnUpdate`（在部分环境下第一帧会触发 `AccessViolationException / 0xc0000005`）；
   - 切勿全局 hook `ButtonControl.get_isPressed` / `get_wasPressedThisFrame` 或 `UnityEngine.Input.GetKey*`（易导致 `be.738` 栈溢出并误伤 `TMP_InputField` 打字）；
   - 如需屏蔽快捷键，请在游戏逻辑层（`InputManager.IsDown*`、`*View.Open`、`InputResolver.Resolve`）处理，并用显式补丁列表逐一挂载；
   - 不要调用 `Camera.allCameras`（`unity-libs` 与 `interop` 的返回数组类型签名不一致，运行时会报 `MissingMethodException`）。
4. **隐私安全**：提交 PR 时请勿携带个人 `*.cfg`、API Key、`save.json` 或截图文件。

---

## 开源协议

本项目基于 [MIT License](LICENSE) 开源，欢迎自由 Fork、二次开发与提交贡献。
