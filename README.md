# 忆西游（YiXiYou）— 3D 东方神话动作冒险游戏开源工程

> 基于 **Unity 2022.3 LTS + URP 14** 打造的第三人称 3D 西游动作冒险游戏开源代码仓。包含完整的战斗系统、自研零 GC 实时 XPBD 布料物理、筋斗云御空飞行、三幕幽冥地府与九重天场景架构、多槽位统一存档系统、披挂装备界面以及 114 套自定义 URP Shader。

<p align="center">
  <img src="docs/images/nine_heaven_sunset_gallery.jpg" alt="九重天·落日长廊实机画面" width="92%" />
</p>

<p align="center">
  <img src="docs/images/nine_heaven_jianmu_cliff.jpg" alt="九重天·建木崖云海奇峰" width="45%" />
  <img src="docs/images/nine_heaven_cloud_mountain.jpg" alt="九重天·云海山门与石狮古阶" width="45%" />
</p>

<p align="center">
  <img src="docs/images/nine_heaven_palace_gate.jpg" alt="九重天·凌霄天门云海华表" width="45%" />
  <img src="docs/images/nimbus_cloud_flight.jpg" alt="筋斗云御空飞行体积云拖尾" width="45%" />
</p>

---

## 核心特性（Highlights）

- **全量生产级 C# 源码（407 个脚本 / 180,000+ 行代码）**：覆盖角色控制、战斗连招、蓄力棍势、闪身与完美闪避、Boss AI、法术技能、多存档、任务与界面全链路。
- **自研零 GC Proxy-Cage XPBD 实时布料物理（`WukongV4XPBDCloth.cs`）**：
  - 针对高模唐袍（`Body_OuterSkirt`）与猩红肩披风（`Wukong_Cape_Cloth`），采用空间代理笼（Proxy-Cage）解算 + 3 邻域反距离加权位移迁移（Delta-Skinning）+ 解析骨骼胶囊碰撞，零每帧 GC，实机 CPU 耗时稳定在 `~1.5–2.3 ms`；
  - 支持 `Time.timeScale == 0` 下的 `UnscaledTime` 披挂界面实时垂坠展示。
- **三幕东方神话场景与自定义渲染管线（114 个自定义 URP 14 Shader）**：
  - **第一幕 · 幽冥地府·转轮殿**（`Underworld_URP_Candidate.unity`）
  - **第二幕 · 九重天前段 T1–T2**（`NineHeaven_V6_T1_J1_T2.unity`）
  - **第三幕 · 九重天高阶 T3–T9**（`NineHeaven_V6_T3_to_T9_URP.unity`）
  - 自定义皮肤/毛发/活眼/水墨破空刀光/破碎披风/体积云海/冰川熔岩/书法印章特效等 114 个 URP Shader。
- **丰富玩法系统**：
  - 普攻五连击、三段蓄力劈棍重击、完美闪身与受击反馈；
  - 筋斗云自由御空飞行系统（`CloudSomersaultController.cs` + `CloudFlightHUD.cs`）；
  - 多槽位统一存档与「再续前缘」水墨平滑无缝衔接（`UnifiedSaveManager.cs` / `UnifiedSaveStorage.cs`）；
  - 披挂/行囊/神通/游记一体化中枢 UI（`NineHeavenUnifiedHubUI.cs`）与土地庙打坐休整（`ShrineRestUI.cs`）。

---

## 仓库目录结构

```text
YiXiYou-OpenSource/
├── UnityProject/
│   ├── Assets/
│   │   └── _Game/
│   │       ├── Scripts/            # 全部核心运行时 C# 源码（Audio/Camera/Combat/Core/Enemy/Player/Realms/Systems/UI/World）
│   │       ├── Editor/             # Unity 编辑器装配、自动化验证与 Windows 64 位独立打包器
│   │       ├── Shaders/            # 核心自定义 URP Shader
│   │       ├── Scenes/             # 第一幕幽冥地府 URP 正式场景
│   │       ├── Candidates/         # 悟空 V4 角色专属 URP Shader
│   │       ├── Models/Realms/      # 第二、三幕九重天 URP 正式场景与地形/天穹 Shader
│   │       └── Resources/          # UI3A / VFX3A / NineHeavenV4 专属 Shader
│   ├── Packages/                   # Unity Package Manager 依赖清单
│   └── ProjectSettings/            # Unity 2022.3 LTS 与 URP 管线配置
├── docs/
│   └── images/                     # 实机展示截图
├── LICENSE
└── README.md
```

---

## 关于大体积美术资源与可执行试玩包

由于完整的 3D 高模资产、4K PBR 贴图、语音音效与 1080p 过场视频合计超过 **10 GB**（超出 GitHub 仓库与免费 LFS 限额），本仓库**仅包含核心源码、Shader、场景文件与工程配置（~63 MB）**，以便开发者秒速克隆阅读与二次开发。

- **可直接双点游玩的 Windows 64 位体验包（`YiXiYou.exe`）** 与 **完整美术资源包**：请前往本仓库右侧的 **GitHub Releases** 页面下载。
- 若需在 Unity 编辑器中打开完整带美术资产的工程：
  1. 安装 **Unity `2022.3.62f2c1`**（或相近的 2022.3 LTS 版本，需勾选 Windows Build Support）；
  2. `git clone` 本仓库；
  3. 从 Releases 下载美术资源包并解压覆盖到 `UnityProject/Assets/_Game/`；
  4. 使用 Unity Hub 打开 `UnityProject/` 即可运行与构建（独立包构建入口：`Zaomeng.EditorTools.BuildYiXiYouV4FullStandalone.RunBatchBuild`）。

---

## 基础操作按键（默认键位）

| 按键 | 功能 |
| :--- | :--- |
| `W / A / S / D` | 移动 / 常态奔跑 |
| `Shift`（点按 / 长按） | 闪身 / 疾跑加速 |
| `Space` | 跳跃 / 二段跳 |
| `鼠标左键` / `J` | 普攻五连击 |
| `鼠标右键`（长按蓄力） | 蓄力劈棍重击 |
| `E` / `R` / `F` | 角色法术技能 |
| `C` / `G` | 召唤筋斗云御空飞行 |
| `Esc` / `Tab` | 披挂装备与系统菜单 |

---

## 版权与使用说明（License）

- 本仓库中的 **C# 源码、Shader、编辑器工具与文档** 保留所有权利（All Rights Reserved），采用 **[非商业源码可见协议（仅限个人学习与技术交流，严禁任何商业使用与二次分发）](LICENSE)**。
- 如需商业合作或授权，请联系仓库作者；随 Releases 另行分发的 3D 模型、贴图、音频与视频资产同样仅限个人学习与体验，禁止商业用途。
