# 活动页面参考图资源核对

参考：本次对话生成的三页竖屏设计稿；静态示意中的奖励、价格、数量不作为实际配置。

| 元素 | 文件或位置 | 状态与差距 |
| --- | --- | --- |
| 七日登录人物与背景 | `Assets/Resources/UI/ActivityRedesign/login.png` | 已导入并接入；重绘，人物和原图构图不一致。 |
| 寻宝宝炉与背景 | `Assets/Resources/UI/ActivityRedesign/lottery.png` | 已导入并接入；重绘，宝炉与背景构图不一致。 |
| 商店街景背景 | `Assets/Resources/UI/ActivityRedesign/shop.png` | 已导入并接入；重绘，建筑与原图不一致。 |
| 奖励栏、按钮、标题牌、日期牌 | `Assets/Resources/UI/ActivityRedesign/controls.png` | 已导入，部分以 UV 图集接入；未独立切片或设置九宫格，比例和状态仍需对照。 |
| 锁定、已领取和进度标记 | `Assets/Resources/UI/ActivityRedesign/indicators.png` | 已导入；锁定和进度标记已接入，已领取等状态尚无服务端数据。 |
| 寻宝与商店图标 | `Assets/Resources/UI/ActivityRedesign/items.png` | 已导入；当前配置内抽奖券、兑换币、两件装备已接入，映射仍是固定编号。 |
| 其他奖励图标 | `rewards_common.png`、`rewards_rare.png` | 已导入的图集源图；未按真实奖励配置绑定，未能用于七日奖励。 |
| 登录奖励及领取状态 | `SevenDayDetails` | 服务端尚未提供逐日奖励及领取状态，页面为真实的未接入提示；不能以示意图替代。 |
| 道具余额 | 抽奖、商店页面 | 真实余额未接入。 |
| 导航、标题及状态栏 | `LobbyFeaturePanel.Activity.cs` | 仍有额外的活动切换、状态与刷新区域，占用参考图主体空间。 |
| 图像对比 | `Captures/activity-*-live.png` 和 `activity-*-refined*.png` | 已有部分实际运行截图；尚未对三页进行统一分辨率和状态的叠图验收。 |
