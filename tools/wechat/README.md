# 微信小游戏打包

在生成的微信 Unity 工程打开 **Tools → XiuXian → 微信小游戏打包设置**，确认游戏网关（默认 `wss://game.secure3.cn/ws`）和资源 CDN 根地址（默认 `https://game.secure3.cn/cdn`），点击 **保存并导出微信小游戏**。也可以点击 **仅保存**，之后用原有导出菜单或批处理复用已保存的地址。默认输出在工程旁的 `wx-export`。微信开发者工具导入 `wx-export/minigame`，将 `wx-export/webgl/` 下的内容按原目录结构上传到 `/www/cdn/`。本地模拟器调试时可将 CDN 改为 `http://127.0.0.1:18763` 加载资源。

## 从主客户端源码生成微信工程

从 `g1Client` 目录执行以下命令。目标目录需要是尚未创建的同级目录，以便 Unity 构建时读取同级的 `glconf`。

```powershell
python tools/wechat/prepare.py ../wx-unity-fresh --sdk ../wx-unity-sdk
```

`--sdk` 指向官方 SDK 的 Git 仓库。省略时脚本会从官方仓库下载。脚本取固定提交、应用本目录的补丁，再将 `project` 下的微信配置与构建代码叠加到当前游戏源码。微信网关配置在 `project/Assets/Resources/GateConfig.asset`。更换电脑时，需要安装 Git、Python 3、Node.js 以及项目指定的 Unity 编辑器和 WebGL Build Support。

用 Unity 打开生成的工程后，可用上面的菜单打包。批处理使用 `-buildTarget WebGL -executeMethod WeChatLocalBuild.Build`。可设置 `XIUXIAN_WECHAT_NODE` 指定 Node 可执行文件，设置 `XIUXIAN_WECHAT_OUTPUT` 为这次批处理指定独立输出目录。

微信 SDK 的常规 CDN 导出和项目菜单都会在导出完成前生成启动资源分块，并检查战斗音效使用的两种 Wasm 内存视图。任一视图缺失时，导出会报错。
