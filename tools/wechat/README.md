# 微信小游戏打包

在生成的微信 Unity 工程打开 **Tools → XiuXian → 微信小游戏打包设置**，确认游戏网关和资源 CDN 根地址，点击 **保存并导出微信小游戏**。也可以点击 **仅保存**，之后用原有导出菜单或批处理复用已保存的地址。默认输出在工程旁的 `wx-export`。微信开发者工具导入 `wx-export/minigame`。当前模板使用 `wss://game.secure3.cn/ws` 和 COS 的 `game/webgl/` 目录，交付包中 `cos-upload/webgl/` 的文件按原目录结构对应这个 CDN 根地址。本地模拟器调试时可将 CDN 改为 `http://127.0.0.1:18763` 加载资源。

## 从主客户端源码生成微信工程

关闭微信工程，在主工程 `g1Client` 的 Unity 菜单点击 **Tools → XiuXian → 生成微信小游戏工程**。菜单固定更新 `g1Client/wx-unity-secure3`，首次使用时创建该目录。更新会从主工程和微信模板重新生成 `Assets`、`Packages`、`ProjectSettings` 和 `tools`，保留微信工程已有的网关和小游戏配置文件。仅在微信工程上述目录内修改的其他文件会被替换。完成后点击 **打开微信工程** 即可继续打包。菜单会使用与主工程同级的 `wx-unity-sdk` Git 仓库（如有），否则由准备脚本下载 SDK。

从 `g1Client` 目录执行以下命令。选择源工程以外尚未创建的目录。准备工具会复制已经导出的客户端配置包。

```powershell
python tools/wechat/prepare.py ../wx-unity-fresh --sdk ../wx-unity-sdk
```

`--sdk` 指向官方 SDK 的 Git 仓库。省略时脚本会从官方仓库下载。脚本取固定提交、应用本目录的补丁，再将 `project` 下的微信配置与构建代码叠加到当前游戏源码。微信网关配置在 `project/Assets/Resources/GateConfig.asset`。更换电脑时，需要安装 Git、Python 3、Node.js 以及项目指定的 Unity 编辑器和 WebGL Build Support。

用 Unity 打开生成的工程后，可用上面的菜单打包。批处理使用 `-buildTarget WebGL -executeMethod WeChatLocalBuild.Build`。可设置 `XIUXIAN_WECHAT_NODE` 指定 Node 可执行文件，设置 `XIUXIAN_WECHAT_OUTPUT` 为这次批处理指定独立输出目录。

微信 SDK 的常规 CDN 导出和项目菜单都会在导出完成前生成启动资源分块，并检查战斗音效使用的两种 Wasm 内存视图。任一视图缺失时，导出会报错。

秘境地图和战斗场景、界面图通过按需资源包加载。发布时把本次导出的 `webgl/StreamingAssets/gameplay/` 按原层级上传到 COS 的 `game/webgl/StreamingAssets/gameplay/`，然后再上传小游戏代码包。文件名带有内容哈希，旧版仍在使用的文件需要保留。登录阶段不下载这些包，首次进入对应页面时会显示进度，网络失败可以重试或返回。

启动时微信 SDK 优先预取最多四个完整分片，归档加载器最多六路并发读取。分片按归档版本复用微信 SDK 文件缓存，最多使用配置容量的 64%，上限 128 MiB，其余分片直接从 CDN 读取。支持 Brotli 分包的设备从小游戏 `data-package` 读取压缩的启动元数据。旧基础库使用 CDN 中同版本的 `.webgl.data.unityweb.bin.txt`，发布时需一并上传。体验版默认开启性能检测和优化建议弹窗，详细记录可在开发者工具中查看。
