# FElvUI

面向 **FFXIV（国服 / 国际服通用，Dalamud API 15）** 的原生游戏 UI 层模块化现代界面重绘插件。

基于 `KamiToolKit` 原生 Atk 节点与程序化纹理构建，**零 DX11 着色器修改冲突、无需任何前置字体 Mod**，直接复用游戏内置字体，并原生锚定游戏自带 **「系统 → 界面设置（HUD 布局）」** 拖动与缩放。

---

## 卫月（Dalamud）自定义插件库链接

```text
https://raw.githubusercontent.com/st8wzs44dz-svg/FElvUI/main/repo.json
```

### 安装方式一：卫月插件库（推荐）
1. 游戏内输入 **`/xlsettings`** 打开卫月设置。
2. 切换到 **「实验性（Experimental）」** 标签页。
3. 在 **「自定义插件库（Custom Plugin Repositories）」** 中粘贴上方链接并点击 `+` 添加，然后保存并关闭。
4. 输入 **`/xlplugins`**，搜索 **`FElvUI`** 并安装启用。

### 安装方式二：手动下载 Release
1. 前往 [Releases](https://github.com/st8wzs44dz-svg/FElvUI/releases/latest) 下载 `FElvUI.zip`。
2. 解压至你的插件目录（确保 `FElvUI.dll`、`FElvUI.json`、`KamiToolKit.dll` 位于同一目录）。
3. 在 `/xlsettings` →「实验性」→「开发插件路径」中添加该目录并在 `/xlplugins` 启用。

> [!TIP]
> 若此前安装了本地开发版 `ElvUiRedraw`，请在启用 `FElvUI` 前将其停用或移除，避免两个插件同时隐藏原版界面。

---

## 常用命令与布局

- **`/felvui`**：打开 / 关闭 FElvUI 设置窗口（顶部自带多种实况预览模式，所见即所得）。
- **拖动与缩放**：所有模块默认直接锚定游戏原版 HUD 控件（`_CastBar`、`_ParameterWidget`、`_TargetInfoMainTarget`、`_FocusTargetInfo`、`_PartyList`、`_EnemyList`），直接在 **「系统 → 界面设置」** 中拖动和缩放即可。

---

## 核心功能模块

| 模块 | 原版锚点 | 核心特性 |
| :--- | :--- | :--- |
| **人物咏唱条** | `_CastBar` | ElvUI / Forever Simple Castbar 风格、滑步窗口线与变色、零 Hook 实测 RTT 延迟安全区、引导技能反向排空、中断淡出、前沿辉光 |
| **玩家 / 目标 / 焦点血条** | `_ParameterWidget` / `_TargetInfoMainTarget` / `_FocusTargetInfo` | 悬浮极简风（可选内置）、Overshield + EHP 护盾、受击延迟残影、MP/GP/CP 自适应折叠、无敌/死而不僵/低血提醒、目标距离与阈值刻度、可点击目标的目标（ToT）、焦点内嵌咏唱条 |
| **小队列表** | `_PartyList` | 4/8 人纵排或横向网格（如 2×4 治疗方阵）、严格跟随原生 HUD 顺序（含亲信战友/剧情辅助器 NPC）、仇恨顺位与迷你条、可驱散亮青框、最多 6 槽状态图标（原版 3:4 盾形比例或中心 1:1 等比方框，倒计时与层数角标完全自定义，原生多行 Tooltip） |
| **仇恨列表** | `_EnemyList` | 最多 8 怪实时仇恨百分比、坦克智能反色（稳仇绿/青、漏仇红框 `!` 警示）、每行动态展开内嵌敌人咏唱条（可打断脉冲高亮）、最多 3 槽自身 DoT / 团队减伤监控（含原生多行 Tooltip）、焦点 `[F]` 标识 |

所有血条/列表均完整支持原生左键选中、右键菜单（拖动 `>6px` 旋视角不误触）及 `<mo>` 悬停宏。

---

## 现代全局主题系统

内置 **6 套现代全局主题预设** + **8 种程序化条体材质** + **暗黑血条模式（Dark Mode Health）** + **莫兰迪柔和职业色**，一键换装不破坏已调好的位置、尺寸与缩放：

1. **暗曜高难 (Obsidian Raid)** — 深黑曜石暗底 + 暗黑血条 + 职业色名字，护盾与机制极度醒目
2. **现代毛玻璃 (Frosted Glass)** — 半透明蓝灰底板 + 细白微光描边 + 冰白顶光玻璃材质
3. **艾欧泽亚暗金 (Eorzea Gold)** — 深海蓝炭底 + 典雅暗香槟金边框 + 丝绸微倒角质感
4. **赛博战术 (Neon Tactical)** — 深靛黑底 + 霓虹青描边 + 微斜纹科技肌理 + 暗黑血条
5. **北欧莫兰迪 (Nordic Matte)** — 柔和极夜蓝灰 + 低饱和护眼职业色 + 极简哑光质感
6. **经典 ElvUI (Classic)** — 经典柔和立体光泽 + 1px 纯黑框 + 暖橙读条

同时提供可开关的 **现代深色圆角设置窗口皮肤**，并已在插件卸载时自动还原 `KamiToolKit` 共享 Overlay 虚表，防止退出游戏崩溃。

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
