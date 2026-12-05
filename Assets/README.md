# XiuXian Assets 目录规范

- `Scripts/Core`       游戏启动流程、全局单例管理
- `Scripts/Network`    WebSocket 网络层、消息编解码（对齐 gogs 后端 codec.ProtoCodec）
- `Scripts/UI`         各系统界面（境界、功法、装备、宗门、秘境等），按系统分子目录
- `Scripts/Data`       客户端本地数据模型/缓存（仅展示用，权威数据来自服务端）
- `Scripts/Proto`      protobuf 生成代码存放目录（后续通过 protoc --csharp_out 生成）
- `Scenes`             场景文件，Bootstrap 为启动场景
- `Resources`          运行时动态加载资源
- `Prefabs`            预制体

## 从 glconf 导出客户端配置

在客户端仓库根目录运行以下命令（Python 3.9 或更高版本）。

```sh
python3 tools/export_client_config.py
python3 tools/export_client_config.py --check
```

源表默认位于客户端仓库旁的 `glconf/`。第 2 行的 `c`、`cs` 表示客户端字段，第 3 行声明类型，第 4 行给出 C# 字段名，第 10 行开始是数据。需要客户端读取的表应将首列整型主键（`CfgID` 或 `ID`）也标为客户端字段。支持 int、long、float、double、bool、UTF-8 string、TypIDVal 和这些类型的一维数组。数组单元格使用 JSON 数组语法。

导出器按表生成二进制资源及 C# 类型，位于 `Packages/com.xiuxian.config/Runtime/`。主工程内嵌该包，仓库中的微信工程直接引用同一个包。提交源表修改时同步提交生成物。CI 可用 `--check` 检查过期或已撤销的表；也可用 `--source` 指定另一份 TSV 目录。

在 Unity 主线程通过 `XiuXian.Config.GameConfig` 按 ID 查询，首次读取时加载整张表，后续查询复用索引。例如：

```csharp
if (GameConfig.SoulJadeLevelCfg.TryGet(owned.Level, out var level))
{
    ShowUpgradeCost(level.UpgradeCost);
}
```

`TryGet` 对缺少的 ID 返回 false。资源缺失、结构版本不匹配或文件损坏会报错。玩家余额和已学节点等动态数据继续取服务端快照。
