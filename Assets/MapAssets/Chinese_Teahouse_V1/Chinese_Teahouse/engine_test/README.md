# Independent Godot validation / 独立 Godot 验证

This small project validates the exported complete scene and ten representative
assets. It is separate from any game project and contains no gameplay scripts,
collision meshes, navigation setup or performance certification.

本项目只验证导入、材质、真实运行绘制和尺度；不表示已经验证碰撞、导航、
游戏交互或目标设备性能。完整场景与 10 个代表单件由验证脚本从本包的
`exports` 目录复制，模型不在测试项目内另行修改。

From PowerShell, run the package's `scripts/validate_godot.ps1`. If Godot is
installed elsewhere, pass `-GodotExe 'C:\path\to\godot.exe'`.

The script first uses Godot's headless editor import, then starts a separate
**graphical Windows Compatibility renderer** to load the scene. After 35 actual
runtime frames it saves `previews/07_godot_runtime.png`. The screenshot is not a
headless image. The generated JSON report records source GLB SHA-256 hashes,
engine and display information, triangle and material counts, dimensions,
sample import results and host startup diagnostics. The log files remain in
the package's `qa` directory.

验证程序先执行无窗口资源导入，再启动真正的 Windows 图形渲染进程，等待
35 帧后保存运行截图。SHA-256 记录用于确认截图和验收对应哪一版导出。

`.runtime/` is a local copy of the installed Godot program and its working
cache, created only to isolate the Steam build's editor settings. `.godot/` is
Godot's generated import cache. **Exclude both directories from distribution
archives.** Neither is a required dependency of the 3D assets. Re-running the
script recreates them. Do not redistribute the local tool cache as original
asset content.

`.runtime/` 和 `.godot/` 都是本机验证缓存，不应放入素材包 ZIP。重新运行
验证脚本会自动重建。Windows 受限会话中的证书库/用户缓存启动提示会保留
在日志及报告中，不能据此声称完全没有运行环境警告。
