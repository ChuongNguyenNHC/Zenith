# Third-party notices / 第三方声明

This notice describes the full pack distributed by [MistyLake2077](https://mistylake2077.itch.io). Covered original assets use [LICENSE.md](LICENSE.md); the font below retains its independent OFL license. The free sample archive uses a separate notice matching its smaller contents.

本声明描述完整版。原创素材采用随附 `LICENSE.md`；下列字体采用独立 OFL 许可。免费样品包使用与其实际内容相符的单独声明。

## Noto Sans CJK SC Regular

- File: `source_dependencies/NotoSansCJKsc-Regular.otf`
- Family, verified from the font's embedded name table: **Noto Sans CJK SC**.
- Embedded copyright notice: **© 2014-2021 Adobe (http://www.adobe.com/).**
- License: **SIL Open Font License 1.1**. The complete unmodified license is supplied as `source_dependencies/OFL.txt`.
- Upstream project: <https://github.com/notofonts/noto-cjk>
- Source asset: <https://github.com/notofonts/noto-cjk/blob/main/Sans/OTF/SimplifiedChinese/NotoSansCJKsc-Regular.otf>
- Purpose: converting real Chinese text into mesh geometry in Blender. The shipped game models have mesh lettering and require no runtime font installation. Rebuilding that geometry requires the font file.

The bundled font is unmodified. Preserve its copyright notice and OFL when redistributing the font. The font may be bundled with the asset product under its own license; it must not be sold on its own. The asset pack's source-redistribution restrictions do not replace the OFL or limit rights granted by it. No font-author endorsement is implied.

该字体用于将可读中文转换为模型网格。游戏模型不需要运行时安装字体，重新构建文字才需要字体文件。字体保持原样，采用自身 OFL 1.1 许可；再次分发字体时须保留版权与许可文件。素材包的商业条款不替代也不限制 OFL 授予的权利。

## Reference-product separation

The public page of “Japanese Izakaya Low Poly 3D Asset Pack” by YumeForge was consulted to understand category coverage and delivery formats:

<https://yumeforge.itch.io/japanese-izakaya-low-poly-3d-asset-pack>

No model, material, texture, screenshot, source file or downloadable sample from that product is included. The teahouse's original geometry, Chinese signs and scene design were produced for this pack with procedural modelling and AI collaboration. This is not a collaboration with, endorsement by, or derivative asset release from the reference creator.

## Tooling and runtime dependencies

Blender is a build tool; the Blender application is not redistributed in this package. Construction scripts call its Python API. Game exports use basic PBR material parameters and no external bitmap textures or custom shader runtime. If an engine validation project is included, its final QA report identifies the tested engine and scope; the engine executable itself is not part of the asset license or asset count.
