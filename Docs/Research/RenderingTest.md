# RenderingTest 渲染实验归档

Unity 2022.3.60f1c1，URP 14.0.12，使用项目现有的 2D Renderer。三个阶段依次验证了数据贴图编码、GPU 调色板解码和跨层静态阴影。归档代码包含第三阶段的完整管线，前两个阶段的截图记录了当时的输出。

## 第一阶段：数据贴图

第一阶段用矩形、圆形和树干剪影生成 960×540 测试贴图，并单独生成用于观察图形的 CPU 假彩色预览。数据贴图采用 Linear RGBA32、Point、Clamp，无 Mipmap，无压缩。第三阶段保留同一编码，并增加 1280×720 输出。

| 通道 | 字节值 | 含义 |
| --- | --- | --- |
| R | 0–29 | 深度编号，0 最近，29 最远 |
| G | 0–3 | 材质编号 |
| B | 0 或 1 | 0 为阴影，1 为受光。第一阶段手动标注，第三阶段由烘焙计算 |
| A | 0 或 255 | 0 为空白，255 为实体 |

像素数组以左下角为原点，索引为 `y * width + x`。空白像素初始化为 `(0, 0, 0, 0)`。最近实体覆盖同一位置上的远层实体，同层图形重合时保留列表中先绘制的材质。第一阶段的六个读回样本覆盖了空白、四种材质、受光位和重叠。

![第一阶段 CPU 假彩色预览](RenderingTest/DataTexturePreview.png)

## 第二阶段：GPU 解码与调色板

Unlit HLSL Shader 直接采样原始数据贴图。纹理采样得到归一化通道值，乘 255 并四舍五入后恢复编码字节。调色板每列对应一个深度，每种材质占两行，先阴影、后受光。半像素偏移将采样点放在色格中心。

```hlsl
float depth = round(data.r * 255.0);
float material = round(data.g * 255.0);
float lit = round(data.b * 255.0);
float row = material * 2.0 + lit;
float2 paletteUV = float2((depth + 0.5) / 30.0, (row + 0.5) / 8.0);
float3 color = SAMPLE_TEXTURE2D(_PaletteTex, sampler_PaletteTex, paletteUV).rgb;
return float4(color, data.a);
```

30×8 调色板使用 Point、Clamp、无 Mipmap。每行从深度 0 的材质色过渡到深度 29 的远景雾色。材质的受光色、阴影色和雾色都可在 Inspector 调整。第二阶段通过 URP 2D 相机读回原始数据、深度和调色板三个模式。每个模式检查 240 个实体和 16 个透明样本，共 768 个样本全部通过，覆盖所有深度、材质和受光状态。

![第二阶段 GPU 调色板预览](RenderingTest/GpuPalettePreview-1.png)

## 第三阶段：空间切片与静态阴影

树干、枝条、岩石和矩形分别栅格化到 30 层独立二值几何遮罩。固定的每层位移由 Inspector 中的投射方向和基准像素距离计算，并随分辨率缩放到整数像素。X 向右，Y 向上。正 X、负 Y 将阴影投向右下方。

```text
shadow[0] = 空遮罩
shadow[d] = 裁剪到画布(平移(geometry[d-1] OR shadow[d-1], offset))
对每个像素，从深度 0 到 29 找到首个实体
    B = 该层 shadow 中有遮挡 ? 0 : 1
    写入 RGBA = (深度, 材质, B, 255)
```

上一层的几何与累计阴影先取并集再平移。剪裁后的区域不会绕回画面另一侧。遮罩传播与最终合成分开，因此最终画面中被近层实体盖住的几何仍可在远层投影。

打开 [RenderingTest 场景](../../Assets/Game/Tests/RenderingTest/RenderingTest.unity)，选中 `Data Texture Generator`。组件启用时初始化烘焙一次，改动分辨率、几何或投射参数后点击 **Bake** 更新。用 `Preview Mode` 选择 `Geometry Mask`、`Shadow Mask`、`Palette`、`Raw Data` 或 `Depth`。前两个模式通过 `Debug Depth` 选层。[烘焙器](../../Assets/Game/Tests/RenderingTest/SliceShadowBaker.cs) · [贴图生成器](../../Assets/Game/Tests/RenderingTest/DataTextureGenerator.cs) · [调色板生成器](../../Assets/Game/Tests/RenderingTest/PaletteTextureGenerator.cs) · [Shader](../../Assets/Game/Tests/RenderingTest/DataPaletteUnlit.shader)

### 验证和性能

单次 Unity 编辑器会话记录。每种分辨率预热后各运行 3 次，耗时包括栅格化、遮罩传播、RGBA 合成和贴图上传。

| 分辨率 | 每层偏移 | 3 次耗时（ms，升序） | 可见受光像素 | 可见阴影像素 |
| --- | --- | --- | ---: | ---: |
| 960×540 | (3, −3) | 58.9 / **61.3** / 80.2 | 119,130 | 31,488 |
| 1280×720 | (4, −4) | 112.5 / **217.8** / 297.2 | 211,333 | 55,917 |

- 递推结果与直接投影参考逐点比较，5,250 个遮罩样本全部匹配，覆盖正向、反向、零位移和完全移出画面的情况。合成检查覆盖最近实体保留、跨层阴影、材质和透明区域。
- 每种分辨率的 3 次烘焙输出 RGBA 字节一致。两个 16:9 原生尺寸的相机输出均使用 Point 采样，GPU Alpha 与数据贴图逐像素一致。按同一归一化 320×180 网格抽样，57,555 / 57,600 个位置的 RGBA 编码一致。

![第三阶段 960×540 原生输出](RenderingTest/StaticShadows-960x540.png)

[1280×720 原生输出](RenderingTest/StaticShadows-1280x720.png) · [第 12 层几何遮罩](RenderingTest/Slice12-Geometry.png) · [第 12 层阴影遮罩](RenderingTest/Slice12-Shadow.png)

### 已知局限

- 模型采用固定方向、逐层整数位移和二值遮挡，仅从近层向远层投影。同层互相遮挡、半影、动态光照和复杂几何均留待后续设计。
- 单一全局雾色使深度 29 的各行颜色收敛。检查远层的材质与受光编码时，可切换原始数据预览。
- 两种画布分别栅格化并取整位移，轮廓处可能产生像素差异。烘焙使用与层数和像素数成正比的遮罩存储与遍历，较高分辨率会增加内存分配和编辑器停顿。
- 耗时来自单次会话的少量样本，1280×720 波动较大。验证覆盖了编辑器相机输出，性能和兼容性结论限于该环境。截至本阶段，实验使用 Inspector 中的测试图形，贴图在组件启用或手动烘焙时生成。
