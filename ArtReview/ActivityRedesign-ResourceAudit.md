# 活动页面参考图资源核对

当前客户端在 `LobbyFeaturePanel.Activity.cs` 中从 `UI/ActivityReferenceV2/` 加载七日登录、寻宝与商店三页的界面素材。原始参考图及图集位于 `ArtSource/ActivityReferenceV2/`，可通过 `tools/Split-ActivityReferenceAssets.ps1` 生成运行时切片。[活动页面代码](../Assets/Scripts/UI/LobbyFeaturePanel.Activity.cs) · [切片脚本](../tools/Split-ActivityReferenceAssets.ps1) · [当前素材目录](../Assets/Resources/UI/ActivityReferenceV2)

## 旧版 ActivityRedesign 评审记录

下表记录旧版与当时三页竖屏设计稿的差距。其中的文件名属于已退役的 `Assets/Resources/UI/ActivityRedesign/`，数据和验收状态均为当时的记录。

| 元素 | 旧版文件或位置 | 当时的评审结果 |
| --- | --- | --- |
| 七日登录人物与背景 | `login.png` | 重绘的人物和原图构图有差异。 |
| 寻宝宝炉与背景 | `lottery.png` | 重绘的宝炉和原图构图有差异。 |
| 商店街景背景 | `shop.png` | 重绘的建筑与原图不同。 |
| 奖励栏、按钮、标题牌、日期牌 | `controls.png` | 部分控件使用 UV 图集，缺少独立切片或九宫格，比例和状态仍待核对。 |
| 锁定、已领取和进度标记 | `indicators.png` | 已接入锁定和进度标记，领取状态当时缺少服务端数据。 |
| 寻宝与商店图标 | `items.png` | 当时按固定编号映射抽奖券、兑换币和两件装备。 |
| 其他奖励图标 | `rewards_common.png`、`rewards_rare.png` | 两张源图集尚未按实际七日奖励配置绑定。 |
| 七日奖励、领取状态及道具余额 | `SevenDayDetails`、抽奖页、商店页 | 当时缺少逐日奖励、领取状态和真实余额。 |
| 导航、标题及状态栏 | 活动页布局 | 活动切换、状态与刷新区域占用了参考图主体空间。 |
| 图像对比 | `activity-*-live.png`、`activity-*-refined*.png` | 当时已有部分运行截图，三页尚未在统一分辨率和状态下完成叠图验收。 |
