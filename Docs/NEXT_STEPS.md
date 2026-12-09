# 下次开发启动

## 当前停点

打开 [BlackForestPreview](../Assets/BlackForestPreview/BlackForestPreview.unity) 试玩。Layer 3 已同步，玩家从最左平台出生。右侧大鸟已验证双向位移、迈步、转身停顿、视野裁剪及接触隔离。魅惑渐暗 1.2 秒、环境光降到 10%、恢复 1.8 秒。

下一次试玩七组原画蓝果及大鸟近身受击。F 仅摘果，回血 25。大鸟看见玩家且近身时扣 25，僵直 1 秒、保护 2 秒。基础移速为原来的 50%，魅惑继续乘 0.25。

DarkForest V0.1 Demo 的 Windows x64 归档位于 Builds/DarkForest-v0.1.0-Windows.zip。解压后运行 DarkForest.exe。试玩顺序为开幕 → 黑森林 → 右端通关。ESC 暂停，死亡后可重试或返回菜单。

## 2026-12-09 交接

1. 单独打开 [EnvironmentRenderingTest](../Assets/Game/Tests/EnvironmentRenderingTest.unity)，先看 [V0.3 三阶段验证](Research/EnvironmentRenderingV03/README.md) 与 [A/B/C 存储对照](Research/EnvironmentStorageV03/README.md)。默认运行路径仍是 C。第一轮九组 GPU 采样已保存，待在独立 Player 与更多原创素材下复测 B。
2. 优先检查 B 的组内显露、DXT5 色差、动态角色遮挡和灯光。特殊物件确有需要时再增加附加切片。记录侧壁分带和细结构采样问题，暂不做正式迁移。
3. 大鸟美术 V1.0 与 HangingFruit V0.1 已验收冻结。原测试场景和正式地图继续作为回归基线。统一三屏地编工具和旧场景间的全局灯重复仍待处理。

完整收工记录见 [2026-12-09 开发日志](Devlogs/2026-12-09.md)。以下保留旧黑森林基线与入口。

使用 Unity **2022.3.60f1c1** 打开工程，在项目窗口打开 [BlackForestRooms](../Assets/Game/Rooms/BlackForestRooms.unity)。进入播放模式后从 Room01 出生，用方向键或 A/D 移动、空格跳跃，沿 Room01 ⇄ Room02 ⇄ Room03 双向试玩。

## 场景入口

| 场景 | 用途 |
| --- | --- |
| [BlackForestRooms](../Assets/Game/Rooms/BlackForestRooms.unity) | 三房间入口、正常通行和大鸟观察 |
| [BlackForestGraybox](../Assets/Game/Tests/BlackForestGraybox/BlackForestGraybox.unity) | 黑森林原灰盒与构图基线 |
| [BigBirdTest](../Assets/Game/Tests/BigBirdTest.unity) | 低速步态、长爪、灯笼与眼睛 |
| [AtmosphereTest](../Assets/Game/Tests/AtmosphereTest.unity) | 视野遮挡、暗化和恢复、局部光 |
| [RenderingTest](../Assets/Game/Tests/RenderingTest/RenderingTest.unity) | 深度切片、调色板和静态阴影 |
| [PlayerTest](../Assets/Game/Tests/PlayerTest.unity) | 基础移动和跳跃 |

## 重要代码

- 换房与相机由 [RoomWorld.cs](../Assets/Game/Rooms/RoomWorld.cs) 调度。房间源数据和深度图章在 [RoomData.cs](../Assets/Game/LevelEditor/RoomData.cs) 与 [DepthStamp.cs](../Assets/Game/LevelEditor/DepthStamp.cs)。从 **工具 → Abnormality → 房间编辑器** 打开房间。
- 渲染入口是 [RoomRaster.cs](../Assets/Game/LevelEditor/RoomRaster.cs)、[SliceShadowBaker.cs](../Assets/Game/Tests/RenderingTest/SliceShadowBaker.cs) 和 [DataPaletteUnlit.shader](../Assets/Game/Tests/RenderingTest/DataPaletteUnlit.shader)。
- 大鸟支撑、步态、感知和环境分别从 [BodyChunk.cs](../Assets/Game/Creatures/BigBird/BodyChunk.cs)、[BigBirdGait.cs](../Assets/Game/Creatures/BigBird/BigBirdGait.cs)、[VisionSensor.cs](../Assets/Game/Creatures/BigBird/VisionSensor.cs) 和 [BigBirdAtmosphereController.cs](../Assets/Game/Creatures/BigBird/BigBirdAtmosphereController.cs) 入手。[Inspector 基线](Design/BigBird.md)

## 开发优先级

1. **正式美术导入。** 先在独立测试场景用一套手绘眼球、躯干或植被 PNG 走通导入、遮罩、点采样与挂点检查。原始图和调试资产分别保留。[导入规范](Design/RenderingAndRoomEditor.md)
2. **地编与构图。** 等开发者提供手绘设计图，再确定具体地图尺寸、镜头比例、地形布局和出入口位置。正式版每个房间须容纳 **2～3 个屏幕宽度**。房间系统与地编须支持可变房间尺寸、多屏镜头移动、连续地形、跨屏深度渲染和生物活动。由开发者用 Room Editor 绘制正式房间。[多屏要求](Design/BlackForestRooms.md#正式版多屏要求)
3. **体验打磨。** 完整往返三间房，确认落点、相机、玩家跳跃、大鸟视线与魅惑恢复节奏。低台停步、长爪立面重叠和首进房的烘焙开销一起记录，等美术定版后再决定是否调整。

当前单屏灰盒保留为验收基线。多屏验收时，须确认镜头在同一房间内移动或离开生物所在区域后，地形与深度渲染仍连续，生物实例、位置、行为和感知记忆均未重置。关闭场景后从 Room01 重新开始。门口视觉提示、跨会话存档和碰撞遮罩同步仍待完善。[完整收工记录](Devlogs/2026-12-08.md)
