# AtmosphereTest · 大鸟环境魅惑与动态光照

2026 年 12 月 8 日

## 场景与数据流

- 新增独立 `AtmosphereTest`，使用临时地形、现有大鸟和蓝色视觉测试标记。原 `BigBirdTest` 场景继续用于生物实验。
- `BigBirdAtmosphereController` 只读取 `VisionSensor.Visible`。获得确认后约 4 秒进入全暗，失去确认后约 3 秒恢复，过渡中反向时从当前强度继续。大鸟的停止意图沿用现有 Utility AI。
- 地形继续使用 RGBA 数据贴图。正常与暗色调色板在 Shader 内插值，暗化系数按材质和深度设定。转场只更新材质参数，数据贴图与静态阴影可继续复用。
- `DataPaletteUnlit` 的 `Universal2D` Pass 不读取 URP 形状光纹理。灯笼保留动态 `Light2D` 和独立亮芯，地形由 Shader 按灯笼世界坐标、半径及深度衰减计算暖色局部光。该局部光暂不投射动态阴影。
- 身体、腿、长爪、灯笼的物理参数及眼睛颜色独立于环境美术变化。音量与低通参数可通过 `AudioStateChanged`、`EnvironmentVolume` 和 `LowPassHz` 接入音频系统。

## 播放模式验证

重复进出视野、地形遮挡、中途反向和记忆隔离均通过。确认时原 Utility AI 仍输出零移动意图。试验中数据贴图实例及最后一次烘焙耗时均保持原值。

相机 GPU 读回以 RGB 三通道之和对比像素。远侧样本从正常的 241 降到暗化后的 115。同一个近侧地形像素关闭局部灯光时为 204，仅打开 `Light2D` 仍为 204，启用 Shader 合成后升至 356。测试由此区分了 Unity 灯光组件和实际照亮 Unlit 地形的路径。

在当前编辑器中，控制器参数更新约 0.004 ms/次，包含反射调用。800×450 相机渲染加同步单像素读回，关闭和打开效果分别约 1.26 和 1.33 ms/次。该测量包含编辑器和读回开销，作为本次比较记录。控制台错误为 0。

## 试玩

在 `AtmosphereTest` 的播放模式下，拖动 `Terrain/Vision Test Target` 观察正常与暗化状态。调整大鸟根对象上的 `Big Bird Atmosphere Controller` 可改变过渡、材质暗化、灯笼范围和光强。灯笼照亮区域与地形遮挡感知分别计算，眼睛颜色继续由眼球系统控制。
