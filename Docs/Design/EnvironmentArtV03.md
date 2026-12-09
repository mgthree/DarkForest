# V0.3 环境美术制作规范

## 画布与位置

- 一屏用 1280 × 720 像素，对应 320 × 180 几何格。三屏连贯构图可用 3840 × 720 画布；可复用建筑、钢架、树木等以独立物件画布交付。
- 每件物件保存为单帧 32 位 RGBA 的 `.aseprite`，通道用根级普通像素层，图层和 cel 都用 100% 不透明度。通道共用画布和像素位置，数据层可以隐藏。建议宽高为 4 的倍数，边缘保留约 2 至 4 像素的透明边距。物件放置以画布左下角为基准，导入时会把 Aseprite 向下的 Y 转为房间网格向上的 Y。
- 手绘固有色与阴影细节保留在 Color。用 Alpha 表达轮廓，保留镂空像素。台阶、坡面和平台的可碰撞区域由 Geometry 编辑器绘制。

## 图层约定

| 图层 | 填写方式 | 可省略时的处理 |
|---|---|---|
| Color | 必需。RGBA，使用 sRGB。保留原始配色、锈蚀、笔触与局部明暗；预留灯光可以影响的亮暗空间。 | 每个素材都提供。 |
| Mask | Alpha 表达占用与镂空，常用 0 和 255；实心和透明边缘以 128 为判定阈值。 | 使用 Color 的 Alpha。 |
| Depth | 不透明像素以 R 的原始整数值保存局部深度 0–29；G、B 可用同值。0 最靠近。单看数据层很暗是正常的，用映射后的调试视图看梯度。 | 物件采用放置面作为默认深度。 |
| Material | R 的原始整数值 0–3，当前建议 0 默认，1 钢材，2 腐蚀，3 植被。允许在相同 Color 上更换材质响应。 | 使用朝向一致的默认材质。 |
| Emission | RGB 表达发光颜色，Alpha 表达相对强度。灯罩外溢光由场景灯计算。 | 无自发光。 |
| Slice_XX | 可选。XX 是两位数局部深度偏移，Alpha 给出截面。用于窗洞、凹槽、阶梯断面、错位钢梁。 | 将 Mask 作为基础截面；导入配置提供默认厚度。 |

实例深度等于放置深度加局部偏移，以房间允许的 0–29 范围裁切。程序对明确的关键截面之间使用分段保持，下一截面开始生效时切换形状。该默认方案会保持像素边界，复杂过渡可新增少数有意义的切片。例如前壁 00 开洞、侧壁从 02 开始、凹窗后壁在 06 封住，贯通窗在这些层保持透明。厚度、表面方向近似、投影、雾、视差、风和遮挡由程序或房间参数处理。

## 可用样件

- [VentedPlate.aseprite](../../Assets/Game/Tests/EnvironmentRenderingAssets/VentedPlate.aseprite) · 64 × 48，仅 Color。带镂空的简化通风盖，适合检查缺省通道和自动厚度。
- [RecessedBulkhead.aseprite](../../Assets/Game/Tests/EnvironmentRenderingAssets/RecessedBulkhead.aseprite) · 160 × 112，含六类通道和 00、02、06 三张关键切片。左、右窗贯通，中窗在 06 有后壁。[固有色预览](../../Assets/Game/Tests/EnvironmentRenderingAssets/RecessedBulkhead-Color.png)
- [旧编辑器兼容图章](../../Assets/Game/Tests/EnvironmentRenderingAssets/RecessedBulkhead-DepthStamp.asset) · 基于 4 像素每格的 40 × 28 格素材，可在 V0.2 房间编辑器的「深度图章」工具中选择，预览单个切片的占用。样件的三个切片分别由 PNG 提供，旧图章预览仍走材质调色板。

## 照着样件画一个窗

1. 在 Aseprite 打开 `RecessedBulkhead.aseprite`，单独显示 Color，观察完整正视外形、原始锈蚀和明暗。先画这层，再把真正贯通的窗格擦成透明。
2. 显示 `Slice_00`。窗口和凹槽正面都挖空。在 `Slice_02` 只补回凹槽侧壁，在 `Slice_06` 补回后壁。左右贯通窗始终保持透明。逐层开关检查栏杆的空隙和各层轮廓是否对齐。
3. Depth 层选择灰阶时直接输入 RGB 数值。比如深度 2 用 `#020202`，深度 6 用 `#060606`。靠内斜面可用相邻像素增加一档来表达渐变。窗洞、不同材质和轮廓边缘允许明确跳变，渲染器会跳过这些边缘的法线差分。关键切片决定占用，Depth 提供表面方向；没有关键切片时，Depth 决定每像素的起始截面。
4. 明暗和锈迹留在 Color。只有当金属、腐蚀或植被确实需要不同受光时，才增加 Material。需要一块自发光的橙色指示牌时，在 Emission 只画牌面，保留其他像素透明。
5. 在 Unity 项目窗口选中源文件，点 **资源 → 环境美术 → 导入 V0.3 通道**，生成相邻的 `.EnvironmentArt.asset`。保存已经绑定的 Aseprite 后，Unity 会更新它。把生成资产放入测试场景的 `V0.3 Environment` 组件 **Placements**，设定起始深度、包含的切片数和像素密度。想看到 06 层，厚度至少填 7。原生 1:1 构图使用 100 像素/世界单位，样件场景为便于观察使用了约 25 像素/世界单位。

用 **Albedo** 先对照原始色彩，再看 **Depth** 确认后壁和贯通孔。随后用 **Static Shadows** 和 **Lantern** 检查静态遮光及动态光照范围。渲染器保持原画通道的 Point 采样，固有色使用 sRGB，深度和材质数据使用线性采样。数据纹理不生成 Mipmap，也不使用纹理压缩。

用同一素材对照不同条件的运行画面。[固有色](../Research/EnvironmentRenderingV03/01-Albedo.png) · [深度切片合成](../Research/EnvironmentRenderingV03/01-Depth.png) · [跨屏侧看](../Research/EnvironmentRenderingV03/01-Across-Seam.png) · [正面灯位](../Research/EnvironmentRenderingV03/02-Lantern-Surface.png) · [右上方灯位](../Research/EnvironmentRenderingV03/02-Alternate-Light.png)
