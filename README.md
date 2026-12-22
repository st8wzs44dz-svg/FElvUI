<p align="center">
  <img src="images/banner.png" alt="FElvUI — Native FFXIV Combat HUD" width="100%" />
</p>

<h1 align="center">FElvUI</h1>

<p align="center">
  <strong>用游戏原生引擎重新绘制一套现代 FF14 战斗界面</strong><br />
  不是贴图换皮，也不是浮在画面上方的 ImGui 覆盖层 —— 而是直接构建在原生 <code>Atk</code> 节点树上的模块化 HUD
</p>

<p align="center">
  <img src="https://img.shields.io/badge/FFXIV-%E5%9B%BD%E6%9C%8D%20%2F%20%E5%9B%BD%E9%99%85%E6%9C%8D-38BDF8?style=flat-square" alt="FFXIV CN/Global" />
  <img src="https://img.shields.io/badge/Dalamud-API%2015-10B981?style=flat-square" alt="Dalamud API 15" />
  <img src="https://img.shields.io/badge/Renderer-Native%20Atk-0EA5E9?style=flat-square" alt="Native Atk" />
  <img src="https://img.shields.io/badge/License-MIT-64748B?style=flat-square" alt="MIT License" />
</p>

---

## 快速安装

### 卫月（Dalamud）自定义插件库（推荐）

```text
https://raw.githubusercontent.com/st8wzs44dz-svg/DalamudPlugins/main/pluginmaster.json
```

1. 游戏内输入 **`/xlsettings`**，切换到 **「实验性（Experimental）」**。
2. 在 **「自定义插件库（Custom Plugin Repositories）」** 中粘贴上方链接，点击 **`+`** 并保存。
3. 输入 **`/xlplugins`**，搜索 **`FElvUI`** 安装并启用。

### 手动安装 Release

1. 前往 [GitHub Releases](https://github.com/st8wzs44dz-svg/FElvUI/releases/latest) 下载 `FElvUI.zip`。
2. 解压至插件目录（确保 `FElvUI.dll`、`FElvUI.json`、`KamiToolKit.dll`、`images/` 在同一目录）。
3. 在 `/xlsettings` →「实验性」→「开发插件路径」添加该目录并在 `/xlplugins` 启用。

---

## 核心亮点

- **真原生引擎渲染与交互**  
  基于 `KamiToolKit` 在游戏原生 `Atk` 节点树上构建，与原版界面同源渲染。打开背包、地图、角色面板、剧情动画或隐藏 UI 时自动避让与同步隐藏；完整支持原生左键选中、右键官方菜单（拖动旋视角不误触）、`<mo>` 悬停宏，以及状态图标的**原生多行 Tooltip**。

- **独立无损布局与全局编辑器（`/felvui edit`）**  
  采用独立的视口归一化坐标存储，**绝不改动游戏原版界面设置** —— 关闭或卸载插件即可无损回到原生 HUD。输入 `/felvui edit` 进入全局预览编辑模式，所有启用模块在真实位置显示预览：左键拖动与磁吸对齐、方向键微调、右键直达对应模块设置、底部控制台一键保存/导出/导入/取消；设置页内所有滑条支持 **`-` / `+`、方向键微调（`Shift` 10 倍）及直接输入数字**。

- **多预设管理与 `FELVUI1:` 分享码**  
  内置完整预设管理页（新建、切换、复制、覆盖、重命名、删除），支持生成与解析压缩分享码 `FELVUI1:`，可按模块自由勾选导入/导出范围，并可选是否包含模块位置。

---

## 与 DelvUI 的核心区别

| 对比维度 | FElvUI | DelvUI |
| :--- | :--- | :--- |
| **渲染方式** | **游戏原生 `Atk` 节点树**（`KamiToolKit`），与 FF14 原生 UI 同源渲染 | 外部 **ImGui 覆盖层** 独立绘制 |
| **窗口层级与遮挡** | 原生深度排序：地图、背包、角色面板、过场动画与隐藏 UI 自动避让/同步隐藏 | 上层覆盖层绘制，容易与原生窗口或剧情过场出现层级冲突 |
| **原生交互体验** | 完整原生左键选中、右键官方菜单、`<mo>` 悬停宏、**原生多行状态 Tooltip** | 部分交互需自行模拟 |
| **布局与恢复** | **独立归一化布局编辑器 `/felvui edit`**，不修改原版 HUD，禁用即无损恢复 | 插件独立坐标系统 |
| **字体表现** | 直接复用游戏内置全部 6 款字体，质感与系统原版浑然一体 | 依赖 ImGui 字体加载与单独管理 |
| **定位与体验** | 聚焦核心战斗 HUD，内置 **6 套现代主题**、**预设管理与分享码**，开箱即用 | 功能极广（含大量职业量谱、触发器等），定制项庞大 |

---

## 全套核心战斗模块

| 模块 | 核心特性 |
| :--- | :--- |
| **人物咏唱条** | 滑步窗口线与变色、实测延迟安全区、引导技能反向排空、中断淡出、前沿辉光、副本录像回放倍速/暂停与防误判中断 |
| **目标咏唱条** | 独立替换原版目标咏唱条（兼容分开与合并模式），可打断脉冲高亮、延迟保护、可选跳过自身与友方目标、回放适配 |
| **玩家 / 目标 / 焦点血条** | 悬浮极简风或内置风、吸收盾与溢出显示（Overshield + EHP）、受击延迟残影、MP/GP/CP 自适应折叠、无敌/死而不僵/低血提醒、目标距离与阈值刻度、可点击目标的目标（ToT）、焦点内嵌咏唱条、玩家与目标一键尺寸排版同步 |
| **小队列表** | 4/8 人纵排或横向网格（如 2×4 治疗方阵）、严格跟随原生顺序（含亲信战友 / 剧情辅助器 NPC）、左上角清晰仇恨顺位与迷你条、可驱散亮青框、队友独立咏唱条（默认复用底槽零跳动，自动识别复活目标名与极限技高亮）、最多 6 槽原生多层数状态图标与多行 Tooltip、双套内置职业图标 |
| **仇恨列表** | 最多 8 怪实时仇恨百分比与原版 A~G 编号、坦克智能反色（稳仇绿/青、漏仇红框警示）、每行清晰独立咏唱条（可打断脉冲高亮）、最多 3 槽自身 DoT / 团队减伤监控、焦点 `[F]` 标识 |
| **头顶名牌（敌对 + 友方 / 自身）** | 直接复用原生骨骼锚点与点击区域、严格渲染在所有 HUD 下方；默认仅战斗接管（可选常驻）。敌对名牌含原版 A~G 编号、敌人图标、独立头顶咏唱条、仇恨染色、斩杀线、最多 4 槽原生多层数图标、顶边夹紧与防重叠；友方/自身名牌支持纯名+掉血智能细条、独立缩放、护盾、可驱散提醒与双套内置职业图标 |

---

## 现代全局主题与视觉系统

- **6 套全局主题预设**（一键换装，不改动已调好的位置与尺寸）：
  1. **暗曜高难** — 深黑曜石暗底 + 暗黑血条 + 职业色名字，护盾与机制极度醒目
  2. **现代毛玻璃** — 半透明蓝灰底板 + 细白微光描边 + 冰白顶光玻璃材质
  3. **艾欧泽亚暗金** — 深海蓝炭底 + 典雅暗香槟金边框 + 丝绸微倒角质感
  4. **赛博战术** — 深靛黑底 + 霓虹青描边 + 微斜纹科技肌理 + 暗黑血条
  5. **北欧莫兰迪** — 柔和极夜蓝灰 + 低饱和护眼职业色 + 极简哑光质感
  6. **经典 ElvUI** — 经典柔和立体光泽 + 1px 纯黑框 + 暖橙读条
- **8 种程序化条体材质** + **暗黑血条模式** + **莫兰迪柔和职业色** + **双套游戏内置职业图标** + **6 种游戏原生字体**
- 可开关的 **现代深色圆角设置窗口皮肤**

---

## 常用命令

| 命令 | 说明 |
| :--- | :--- |
| **`/felvui`** | 打开 / 关闭 FElvUI 设置窗口（全局主题、预设管理、分享码、各模块精细配置） |
| **`/felvui edit`** | 进入 / 退出全局预览与布局编辑模式（全模块实景预览、拖动磁吸、右键打开模块设置、底部控制台保存/导出/导入/取消） |

---

## 自行编译

需要 .NET 10 SDK 及本地 Dalamud API 15 引用目录（默认读取 `%APPDATA%\XIVLauncherCN\addon\Hooks\dev`）：

```bash
dotnet build FElvUI.csproj -c Release
```

---

## 致谢与协议

- 原生 UI 节点框架：[KamiToolKit](https://github.com/MidoriKami/KamiToolKit)
- 协议：[MIT License](LICENSE)

> **免责声明**：*FINAL FANTASY is a registered trademark of Square Enix Holdings Co., Ltd.* 本项目为免费开源的第三方社区插件，与 Square Enix 无任何官方关联；仓库中的图标与插画均为社区二创素材，仅用于开源项目展示。
