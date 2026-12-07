// 自动生成。请修改 glconf 源表后重新导出。
using System.IO;
using UnityEngine;

namespace XiuXian.Config
{
    public static class GameConfig
    {
        public static readonly ClientTable<Rows.ActvItemCfgRow> @ActvItemCfg =
            new ClientTable<Rows.ActvItemCfgRow>("ActvItemCfg", 0x17317B8B0688D035UL,
                reader => new Rows.ActvItemCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ActvLotteryPoolCfgRow> @ActvLotteryPoolCfg =
            new ClientTable<Rows.ActvLotteryPoolCfgRow>("ActvLotteryPoolCfg", 0x7A272104BAB9F3D2UL,
                reader => new Rows.ActvLotteryPoolCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ActvLotteryRewardCfgRow> @ActvLotteryRewardCfg =
            new ClientTable<Rows.ActvLotteryRewardCfgRow>("ActvLotteryRewardCfg", 0xC8EECAE954FB45D4UL,
                reader => new Rows.ActvLotteryRewardCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ActvOnlineCfgRow> @ActvOnlineCfg =
            new ClientTable<Rows.ActvOnlineCfgRow>("ActvOnlineCfg", 0x50468D4D79EFF7B9UL,
                reader => new Rows.ActvOnlineCfgRow(reader), row => row.@ID);

        public static readonly ClientTable<Rows.ActvRewardCfgRow> @ActvRewardCfg =
            new ClientTable<Rows.ActvRewardCfgRow>("ActvRewardCfg", 0x4E322435E3DA78A8UL,
                reader => new Rows.ActvRewardCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ActvShopCfgRow> @ActvShopCfg =
            new ClientTable<Rows.ActvShopCfgRow>("ActvShopCfg", 0xD279FBD0416A737DUL,
                reader => new Rows.ActvShopCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ActvShopGoodsCfgRow> @ActvShopGoodsCfg =
            new ClientTable<Rows.ActvShopGoodsCfgRow>("ActvShopGoodsCfg", 0x1A56DAD638E2E758UL,
                reader => new Rows.ActvShopGoodsCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ActvTaskCfgRow> @ActvTaskCfg =
            new ClientTable<Rows.ActvTaskCfgRow>("ActvTaskCfg", 0x380F8F6039449C92UL,
                reader => new Rows.ActvTaskCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ActvTaskLotteryCfgRow> @ActvTaskLotteryCfg =
            new ClientTable<Rows.ActvTaskLotteryCfgRow>("ActvTaskLotteryCfg", 0x53915236C3CCF932UL,
                reader => new Rows.ActvTaskLotteryCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleAttributeDisplayCfgRow> @BattleAttributeDisplayCfg =
            new ClientTable<Rows.BattleAttributeDisplayCfgRow>("BattleAttributeDisplayCfg", 0x1615D04C1D8CE97CUL,
                reader => new Rows.BattleAttributeDisplayCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleEquipCfgRow> @BattleEquipCfg =
            new ClientTable<Rows.BattleEquipCfgRow>("BattleEquipCfg", 0x704DAA700864F43FUL,
                reader => new Rows.BattleEquipCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleFanPositionCfgRow> @BattleFanPositionCfg =
            new ClientTable<Rows.BattleFanPositionCfgRow>("BattleFanPositionCfg", 0xF52B3148F6BEE4CBUL,
                reader => new Rows.BattleFanPositionCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleMonsterCfgRow> @BattleMonsterCfg =
            new ClientTable<Rows.BattleMonsterCfgRow>("BattleMonsterCfg", 0x365AB884DA0D0EAAUL,
                reader => new Rows.BattleMonsterCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleOutcomeDisplayCfgRow> @BattleOutcomeDisplayCfg =
            new ClientTable<Rows.BattleOutcomeDisplayCfgRow>("BattleOutcomeDisplayCfg", 0xBC36806EC95A0003UL,
                reader => new Rows.BattleOutcomeDisplayCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleProcDisplayCfgRow> @BattleProcDisplayCfg =
            new ClientTable<Rows.BattleProcDisplayCfgRow>("BattleProcDisplayCfg", 0x5AD6D81192945709UL,
                reader => new Rows.BattleProcDisplayCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleRigCfgRow> @BattleRigCfg =
            new ClientTable<Rows.BattleRigCfgRow>("BattleRigCfg", 0x209F2A612A11B257UL,
                reader => new Rows.BattleRigCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleSkillCfgRow> @BattleSkillCfg =
            new ClientTable<Rows.BattleSkillCfgRow>("BattleSkillCfg", 0x57ABE04BB1F18EA5UL,
                reader => new Rows.BattleSkillCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleStageDisplayCfgRow> @BattleStageDisplayCfg =
            new ClientTable<Rows.BattleStageDisplayCfgRow>("BattleStageDisplayCfg", 0xA63C9E355983929CUL,
                reader => new Rows.BattleStageDisplayCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleStatusCfgRow> @BattleStatusCfg =
            new ClientTable<Rows.BattleStatusCfgRow>("BattleStatusCfg", 0xA10C806693160F3DUL,
                reader => new Rows.BattleStatusCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BattleVisualRuleCfgRow> @BattleVisualRuleCfg =
            new ClientTable<Rows.BattleVisualRuleCfgRow>("BattleVisualRuleCfg", 0x90681E37A83F0504UL,
                reader => new Rows.BattleVisualRuleCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.BuffCfgRow> @BuffCfg =
            new ClientTable<Rows.BuffCfgRow>("BuffCfg", 0x545D42F75BF106E1UL,
                reader => new Rows.BuffCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.CharacterAppearanceCfgRow> @CharacterAppearanceCfg =
            new ClientTable<Rows.CharacterAppearanceCfgRow>("CharacterAppearanceCfg", 0xD6F1E4EC22613344UL,
                reader => new Rows.CharacterAppearanceCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ClientRuntimeCfgRow> @ClientRuntimeCfg =
            new ClientTable<Rows.ClientRuntimeCfgRow>("ClientRuntimeCfg", 0x997B0A5F65754508UL,
                reader => new Rows.ClientRuntimeCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.CultivationPillCfgRow> @CultivationPillCfg =
            new ClientTable<Rows.CultivationPillCfgRow>("CultivationPillCfg", 0xA1E4B821370ED47EUL,
                reader => new Rows.CultivationPillCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.CultivationRealmCfgRow> @CultivationRealmCfg =
            new ClientTable<Rows.CultivationRealmCfgRow>("CultivationRealmCfg", 0x2129BDC8852E4BECUL,
                reader => new Rows.CultivationRealmCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.CultivationRuleCfgRow> @CultivationRuleCfg =
            new ClientTable<Rows.CultivationRuleCfgRow>("CultivationRuleCfg", 0x5434AFC8B4275AFCUL,
                reader => new Rows.CultivationRuleCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.EquipmentSlotCfgRow> @EquipmentSlotCfg =
            new ClientTable<Rows.EquipmentSlotCfgRow>("EquipmentSlotCfg", 0xADBE377F05999122UL,
                reader => new Rows.EquipmentSlotCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ErrorMessageCfgRow> @ErrorMessageCfg =
            new ClientTable<Rows.ErrorMessageCfgRow>("ErrorMessageCfg", 0x8BA782C5BDC12D70UL,
                reader => new Rows.ErrorMessageCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.FeatureMenuCfgRow> @FeatureMenuCfg =
            new ClientTable<Rows.FeatureMenuCfgRow>("FeatureMenuCfg", 0x9EC58A03D430746FUL,
                reader => new Rows.FeatureMenuCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.FeatureTabCfgRow> @FeatureTabCfg =
            new ClientTable<Rows.FeatureTabCfgRow>("FeatureTabCfg", 0x5E8802E709860CE1UL,
                reader => new Rows.FeatureTabCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.GameTextCfgRow> @GameTextCfg =
            new ClientTable<Rows.GameTextCfgRow>("GameTextCfg", 0x1CD5F851A95751F6UL,
                reader => new Rows.GameTextCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ItemCfgRow> @ItemCfg =
            new ClientTable<Rows.ItemCfgRow>("ItemCfg", 0x97CD09C09A8FEFF7UL,
                reader => new Rows.ItemCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.LoadoutInitCfgRow> @LoadoutInitCfg =
            new ClientTable<Rows.LoadoutInitCfgRow>("LoadoutInitCfg", 0x4599E6940FA6A90AUL,
                reader => new Rows.LoadoutInitCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.LobbyNavigationCfgRow> @LobbyNavigationCfg =
            new ClientTable<Rows.LobbyNavigationCfgRow>("LobbyNavigationCfg", 0x0CE16BCB467C34CAUL,
                reader => new Rows.LobbyNavigationCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.QualityDisplayCfgRow> @QualityDisplayCfg =
            new ClientTable<Rows.QualityDisplayCfgRow>("QualityDisplayCfg", 0x8DAD86FBB75B3BC2UL,
                reader => new Rows.QualityDisplayCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.RarityDisplayCfgRow> @RarityDisplayCfg =
            new ClientTable<Rows.RarityDisplayCfgRow>("RarityDisplayCfg", 0x7EA285458C133E74UL,
                reader => new Rows.RarityDisplayCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.RealmEntranceCfgRow> @RealmEntranceCfg =
            new ClientTable<Rows.RealmEntranceCfgRow>("RealmEntranceCfg", 0x203E6399A93B90E3UL,
                reader => new Rows.RealmEntranceCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.SectMenuCfgRow> @SectMenuCfg =
            new ClientTable<Rows.SectMenuCfgRow>("SectMenuCfg", 0xD5E226853CBC4812UL,
                reader => new Rows.SectMenuCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.SettingsDisplayCfgRow> @SettingsDisplayCfg =
            new ClientTable<Rows.SettingsDisplayCfgRow>("SettingsDisplayCfg", 0x2AACB965613B250FUL,
                reader => new Rows.SettingsDisplayCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.ShopCategoryCfgRow> @ShopCategoryCfg =
            new ClientTable<Rows.ShopCategoryCfgRow>("ShopCategoryCfg", 0x1D7D7FBC5504A2AFUL,
                reader => new Rows.ShopCategoryCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.SkillDisplayCfgRow> @SkillDisplayCfg =
            new ClientTable<Rows.SkillDisplayCfgRow>("SkillDisplayCfg", 0x287CAAFEA0230036UL,
                reader => new Rows.SkillDisplayCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.SoulJadeCfgRow> @SoulJadeCfg =
            new ClientTable<Rows.SoulJadeCfgRow>("SoulJadeCfg", 0xD14290D659C78B85UL,
                reader => new Rows.SoulJadeCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.SoulJadeEffectAffixCfgRow> @SoulJadeEffectAffixCfg =
            new ClientTable<Rows.SoulJadeEffectAffixCfgRow>("SoulJadeEffectAffixCfg", 0x0C42EBE0DC2CDC12UL,
                reader => new Rows.SoulJadeEffectAffixCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.SoulJadeLevelCfgRow> @SoulJadeLevelCfg =
            new ClientTable<Rows.SoulJadeLevelCfgRow>("SoulJadeLevelCfg", 0x6598D819EC8C4F58UL,
                reader => new Rows.SoulJadeLevelCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.SoulJadeSocketCfgRow> @SoulJadeSocketCfg =
            new ClientTable<Rows.SoulJadeSocketCfgRow>("SoulJadeSocketCfg", 0x5B2BD748A0E2831DUL,
                reader => new Rows.SoulJadeSocketCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.SpellMotionCfgRow> @SpellMotionCfg =
            new ClientTable<Rows.SpellMotionCfgRow>("SpellMotionCfg", 0x3D922D0FA9988C18UL,
                reader => new Rows.SpellMotionCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.TalentBranchCfgRow> @TalentBranchCfg =
            new ClientTable<Rows.TalentBranchCfgRow>("TalentBranchCfg", 0xA73E2B2C799363B7UL,
                reader => new Rows.TalentBranchCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.TalentNodeCfgRow> @TalentNodeCfg =
            new ClientTable<Rows.TalentNodeCfgRow>("TalentNodeCfg", 0x4E2C6C8A6F73DA24UL,
                reader => new Rows.TalentNodeCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.TaskCfgRow> @TaskCfg =
            new ClientTable<Rows.TaskCfgRow>("TaskCfg", 0x80C2D88A85E23C42UL,
                reader => new Rows.TaskCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.TrailBossCfgRow> @TrailBossCfg =
            new ClientTable<Rows.TrailBossCfgRow>("TrailBossCfg", 0xCC4165E40FBCFA26UL,
                reader => new Rows.TrailBossCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.TrailNodeCfgRow> @TrailNodeCfg =
            new ClientTable<Rows.TrailNodeCfgRow>("TrailNodeCfg", 0x223CF78DC4E42AECUL,
                reader => new Rows.TrailNodeCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.UiMetricsCfgRow> @UiMetricsCfg =
            new ClientTable<Rows.UiMetricsCfgRow>("UiMetricsCfg", 0xAD563C92190B3F3AUL,
                reader => new Rows.UiMetricsCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.UiPaletteCfgRow> @UiPaletteCfg =
            new ClientTable<Rows.UiPaletteCfgRow>("UiPaletteCfg", 0xD6BF5D4F24082AF1UL,
                reader => new Rows.UiPaletteCfgRow(reader), row => row.@CfgID);

        public static readonly ClientTable<Rows.WxTrailNodeCfgRow> @WxTrailNodeCfg =
            new ClientTable<Rows.WxTrailNodeCfgRow>("WxTrailNodeCfg", 0x4BEBCB6201FEF77DUL,
                reader => new Rows.WxTrailNodeCfgRow(reader), row => row.@CfgID);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetConfigTables()
        {
            @ActvItemCfg.Clear();
            @ActvLotteryPoolCfg.Clear();
            @ActvLotteryRewardCfg.Clear();
            @ActvOnlineCfg.Clear();
            @ActvRewardCfg.Clear();
            @ActvShopCfg.Clear();
            @ActvShopGoodsCfg.Clear();
            @ActvTaskCfg.Clear();
            @ActvTaskLotteryCfg.Clear();
            @BattleAttributeDisplayCfg.Clear();
            @BattleEquipCfg.Clear();
            @BattleFanPositionCfg.Clear();
            @BattleMonsterCfg.Clear();
            @BattleOutcomeDisplayCfg.Clear();
            @BattleProcDisplayCfg.Clear();
            @BattleRigCfg.Clear();
            @BattleSkillCfg.Clear();
            @BattleStageDisplayCfg.Clear();
            @BattleStatusCfg.Clear();
            @BattleVisualRuleCfg.Clear();
            @BuffCfg.Clear();
            @CharacterAppearanceCfg.Clear();
            @ClientRuntimeCfg.Clear();
            @CultivationPillCfg.Clear();
            @CultivationRealmCfg.Clear();
            @CultivationRuleCfg.Clear();
            @EquipmentSlotCfg.Clear();
            @ErrorMessageCfg.Clear();
            @FeatureMenuCfg.Clear();
            @FeatureTabCfg.Clear();
            @GameTextCfg.Clear();
            @ItemCfg.Clear();
            @LoadoutInitCfg.Clear();
            @LobbyNavigationCfg.Clear();
            @QualityDisplayCfg.Clear();
            @RarityDisplayCfg.Clear();
            @RealmEntranceCfg.Clear();
            @SectMenuCfg.Clear();
            @SettingsDisplayCfg.Clear();
            @ShopCategoryCfg.Clear();
            @SkillDisplayCfg.Clear();
            @SoulJadeCfg.Clear();
            @SoulJadeEffectAffixCfg.Clear();
            @SoulJadeLevelCfg.Clear();
            @SoulJadeSocketCfg.Clear();
            @SpellMotionCfg.Clear();
            @TalentBranchCfg.Clear();
            @TalentNodeCfg.Clear();
            @TaskCfg.Clear();
            @TrailBossCfg.Clear();
            @TrailNodeCfg.Clear();
            @UiMetricsCfg.Clear();
            @UiPaletteCfg.Clear();
            @WxTrailNodeCfg.Clear();
        }
    }
}

namespace XiuXian.Config.Rows
{
    public sealed class ActvItemCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @IconKey;

        internal ActvItemCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@IconKey = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class ActvLotteryPoolCfgRow
    {
        public readonly int @CfgID;
        public readonly int @CostItemID;
        public readonly long @CostCount;
        public readonly int[] @DrawCounts;
        public readonly int @RewardGroupID;

        internal ActvLotteryPoolCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@CostItemID = reader.ReadInt32();
            this.@CostCount = reader.ReadInt64();
            this.@DrawCounts = ConfigBinary.ReadArray(reader, r => r.ReadInt32());
            this.@RewardGroupID = reader.ReadInt32();
        }
    }

    public sealed class ActvLotteryRewardCfgRow
    {
        public readonly int @CfgID;
        public readonly int @GroupID;
        public readonly int @RewardGroupID;

        internal ActvLotteryRewardCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@GroupID = reader.ReadInt32();
            this.@RewardGroupID = reader.ReadInt32();
        }
    }

    public sealed class ActvOnlineCfgRow
    {
        public readonly int @ID;
        public readonly int @ContentID;
        public readonly int @Tab;
        public readonly int @NewTab;
        public readonly int @Type;
        public readonly int @AcrossServerGroup;
        public readonly string @CardResource;
        public readonly string @DisplayName;
        public readonly string @DetailSkin;
        public readonly int @SignDays;

        internal ActvOnlineCfgRow(BinaryReader reader)
        {
            this.@ID = reader.ReadInt32();
            this.@ContentID = reader.ReadInt32();
            this.@Tab = reader.ReadInt32();
            this.@NewTab = reader.ReadInt32();
            this.@Type = reader.ReadInt32();
            this.@AcrossServerGroup = reader.ReadInt32();
            this.@CardResource = ConfigBinary.ReadString(reader);
            this.@DisplayName = ConfigBinary.ReadString(reader);
            this.@DetailSkin = ConfigBinary.ReadString(reader);
            this.@SignDays = reader.ReadInt32();
        }
    }

    public sealed class ActvRewardCfgRow
    {
        public readonly int @CfgID;
        public readonly int @GroupID;
        public readonly int @RewardType;
        public readonly int @RewardID;
        public readonly long @Count;

        internal ActvRewardCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@GroupID = reader.ReadInt32();
            this.@RewardType = reader.ReadInt32();
            this.@RewardID = reader.ReadInt32();
            this.@Count = reader.ReadInt64();
        }
    }

    public sealed class ActvShopCfgRow
    {
        public readonly int @CfgID;
        public readonly int @GoodsGroupID;

        internal ActvShopCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@GoodsGroupID = reader.ReadInt32();
        }
    }

    public sealed class ActvShopGoodsCfgRow
    {
        public readonly int @CfgID;
        public readonly int @GroupID;
        public readonly string @Name;
        public readonly int @CostItemID;
        public readonly long @CostCount;
        public readonly int @RewardGroupID;
        public readonly int @Limit;
        public readonly int @LimitResetType;
        public readonly int @Sort;
        public readonly int @CategoryID;
        public readonly int @PurchaseCount;

        internal ActvShopGoodsCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@GroupID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@CostItemID = reader.ReadInt32();
            this.@CostCount = reader.ReadInt64();
            this.@RewardGroupID = reader.ReadInt32();
            this.@Limit = reader.ReadInt32();
            this.@LimitResetType = reader.ReadInt32();
            this.@Sort = reader.ReadInt32();
            this.@CategoryID = reader.ReadInt32();
            this.@PurchaseCount = reader.ReadInt32();
        }
    }

    public sealed class ActvTaskCfgRow
    {
        public readonly int @CfgID;
        public readonly int @GroupID;
        public readonly string @Name;
        public readonly int @GoalType;
        public readonly int[] @GoalParams;
        public readonly long @Target;
        public readonly int @ResetType;
        public readonly int @RewardGroupID;
        public readonly int @Sort;
        public readonly string @Description;

        internal ActvTaskCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@GroupID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@GoalType = reader.ReadInt32();
            this.@GoalParams = ConfigBinary.ReadArray(reader, r => r.ReadInt32());
            this.@Target = reader.ReadInt64();
            this.@ResetType = reader.ReadInt32();
            this.@RewardGroupID = reader.ReadInt32();
            this.@Sort = reader.ReadInt32();
            this.@Description = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class ActvTaskLotteryCfgRow
    {
        public readonly int @CfgID;
        public readonly int @LotteryPoolID;

        internal ActvTaskLotteryCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@LotteryPoolID = reader.ReadInt32();
        }
    }

    public sealed class BattleAttributeDisplayCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @CharacterLabel;
        public readonly string @IconKey;
        public readonly int @Sort;

        internal BattleAttributeDisplayCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@CharacterLabel = ConfigBinary.ReadString(reader);
            this.@IconKey = ConfigBinary.ReadString(reader);
            this.@Sort = reader.ReadInt32();
        }
    }

    public sealed class BattleEquipCfgRow
    {
        public readonly int @CfgID;
        public readonly int @Slot;
        public readonly string @Rarity;
        public readonly string @ActivityIcon;

        internal BattleEquipCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Slot = reader.ReadInt32();
            this.@Rarity = ConfigBinary.ReadString(reader);
            this.@ActivityIcon = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class BattleFanPositionCfgRow
    {
        public readonly int @CfgID;
        public readonly int @X;
        public readonly int @Y;

        internal BattleFanPositionCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@X = reader.ReadInt32();
            this.@Y = reader.ReadInt32();
        }
    }

    public sealed class BattleMonsterCfgRow
    {
        public readonly int @CfgID;
        public readonly float @SoloScale;
        public readonly string @SoloModel;

        internal BattleMonsterCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@SoloScale = reader.ReadSingle();
            this.@SoloModel = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class BattleOutcomeDisplayCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Title;
        public readonly string @Scene;
        public readonly string @Tint;

        internal BattleOutcomeDisplayCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Title = ConfigBinary.ReadString(reader);
            this.@Scene = ConfigBinary.ReadString(reader);
            this.@Tint = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class BattleProcDisplayCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Art;
        public readonly string @Name;
        public readonly float @Duration;
        public readonly string @Tint;

        internal BattleProcDisplayCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Art = ConfigBinary.ReadString(reader);
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Duration = reader.ReadSingle();
            this.@Tint = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class BattleRigCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Basic;
        public readonly string @Skill;
        public readonly string @Bless;
        public readonly string @Followup;
        public readonly string @Sweep;
        public readonly string @Idle;
        public readonly string @Guard;
        public readonly string @Death;
        public readonly string @Walk;
        public readonly string @Run;
        public readonly float @BasicRelease;
        public readonly float @SkillRelease;
        public readonly float @SweepRelease;
        public readonly float @FollowRelease;
        public readonly float @BlessSeconds;
        public readonly float @SupportRelease;
        public readonly float @HammerStrike;
        public readonly float @HammerHeavy;

        internal BattleRigCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Basic = ConfigBinary.ReadString(reader);
            this.@Skill = ConfigBinary.ReadString(reader);
            this.@Bless = ConfigBinary.ReadString(reader);
            this.@Followup = ConfigBinary.ReadString(reader);
            this.@Sweep = ConfigBinary.ReadString(reader);
            this.@Idle = ConfigBinary.ReadString(reader);
            this.@Guard = ConfigBinary.ReadString(reader);
            this.@Death = ConfigBinary.ReadString(reader);
            this.@Walk = ConfigBinary.ReadString(reader);
            this.@Run = ConfigBinary.ReadString(reader);
            this.@BasicRelease = reader.ReadSingle();
            this.@SkillRelease = reader.ReadSingle();
            this.@SweepRelease = reader.ReadSingle();
            this.@FollowRelease = reader.ReadSingle();
            this.@BlessSeconds = reader.ReadSingle();
            this.@SupportRelease = reader.ReadSingle();
            this.@HammerStrike = reader.ReadSingle();
            this.@HammerHeavy = reader.ReadSingle();
        }
    }

    public sealed class BattleSkillCfgRow
    {
        public readonly int @CfgID;
        public readonly int @Cooldown;
        public readonly int @TargetRule;
        public readonly ConfigEffect[] @Effects;
        public readonly int @AutoPriority;

        internal BattleSkillCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Cooldown = reader.ReadInt32();
            this.@TargetRule = reader.ReadInt32();
            this.@Effects = ConfigBinary.ReadArray(reader, r => new ConfigEffect(r));
            this.@AutoPriority = reader.ReadInt32();
        }
    }

    public sealed class BattleStageDisplayCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Scene;

        internal BattleStageDisplayCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Scene = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class BattleStatusCfgRow
    {
        public readonly int @CfgID;
        public readonly int @Kind;

        internal BattleStatusCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Kind = reader.ReadInt32();
        }
    }

    public sealed class BattleVisualRuleCfgRow
    {
        public readonly int @CfgID;
        public readonly string @HeroModel;
        public readonly string @StoneModel;
        public readonly string[] @MonsterModels;
        public readonly float @TrailHeroHeight;
        public readonly float @EngageDistance;
        public readonly string @Sanctum;
        public readonly string @Alternate;
        public readonly string @Trail;
        public readonly string @WideTrail;

        internal BattleVisualRuleCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@HeroModel = ConfigBinary.ReadString(reader);
            this.@StoneModel = ConfigBinary.ReadString(reader);
            this.@MonsterModels = ConfigBinary.ReadArray(reader, r => ConfigBinary.ReadString(r));
            this.@TrailHeroHeight = reader.ReadSingle();
            this.@EngageDistance = reader.ReadSingle();
            this.@Sanctum = ConfigBinary.ReadString(reader);
            this.@Alternate = ConfigBinary.ReadString(reader);
            this.@Trail = ConfigBinary.ReadString(reader);
            this.@WideTrail = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class BuffCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly int @Attr;
        public readonly int @ValueType;
        public readonly string @IconKey;

        internal BuffCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Attr = reader.ReadInt32();
            this.@ValueType = reader.ReadInt32();
            this.@IconKey = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class CharacterAppearanceCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @Title;
        public readonly string @Figure;
        public readonly string @Scene;
        public readonly string @Portrait;
        public readonly string @Avatar;
        public readonly string @LobbyFigure;
        public readonly string @LobbyAvatar;

        internal CharacterAppearanceCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Title = ConfigBinary.ReadString(reader);
            this.@Figure = ConfigBinary.ReadString(reader);
            this.@Scene = ConfigBinary.ReadString(reader);
            this.@Portrait = ConfigBinary.ReadString(reader);
            this.@Avatar = ConfigBinary.ReadString(reader);
            this.@LobbyFigure = ConfigBinary.ReadString(reader);
            this.@LobbyAvatar = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class ClientRuntimeCfgRow
    {
        public readonly int @CfgID;
        public readonly int @GatePort;
        public readonly string @GatePath;
        public readonly string @LocalGate;
        public readonly float @Heartbeat;
        public readonly float @RequestTimeout;
        public readonly float @Volume;
        public readonly float @JourneyRefresh;
        public readonly int[] @PoolLimits;

        internal ClientRuntimeCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@GatePort = reader.ReadInt32();
            this.@GatePath = ConfigBinary.ReadString(reader);
            this.@LocalGate = ConfigBinary.ReadString(reader);
            this.@Heartbeat = reader.ReadSingle();
            this.@RequestTimeout = reader.ReadSingle();
            this.@Volume = reader.ReadSingle();
            this.@JourneyRefresh = reader.ReadSingle();
            this.@PoolLimits = ConfigBinary.ReadArray(reader, r => r.ReadInt32());
        }
    }

    public sealed class CultivationPillCfgRow
    {
        public readonly int @CfgID;
        public readonly int @Gain;

        internal CultivationPillCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Gain = reader.ReadInt32();
        }
    }

    public sealed class CultivationRealmCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly int @NextID;
        public readonly long @Required;
        public readonly int @PerMinute;

        internal CultivationRealmCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@NextID = reader.ReadInt32();
            this.@Required = reader.ReadInt64();
            this.@PerMinute = reader.ReadInt32();
        }
    }

    public sealed class CultivationRuleCfgRow
    {
        public readonly int @CfgID;
        public readonly int @InitialRealm;
        public readonly int @OfflineSeconds;

        internal CultivationRuleCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@InitialRealm = reader.ReadInt32();
            this.@OfflineSeconds = reader.ReadInt32();
        }
    }

    public sealed class EquipmentSlotCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @IconKey;

        internal EquipmentSlotCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@IconKey = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class ErrorMessageCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Message;

        internal ErrorMessageCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Message = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class FeatureMenuCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @Art;
        public readonly string @Description;
        public readonly int @MenuOrder;
        public readonly string @EmptyText;
        public readonly string @Background;
        public readonly string @Scene;

        internal FeatureMenuCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Art = ConfigBinary.ReadString(reader);
            this.@Description = ConfigBinary.ReadString(reader);
            this.@MenuOrder = reader.ReadInt32();
            this.@EmptyText = ConfigBinary.ReadString(reader);
            this.@Background = ConfigBinary.ReadString(reader);
            this.@Scene = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class FeatureTabCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Page;
        public readonly int @TabID;
        public readonly string @Name;
        public readonly string @Icon;

        internal FeatureTabCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Page = ConfigBinary.ReadString(reader);
            this.@TabID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Icon = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class GameTextCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Go;
        public readonly string @View;
        public readonly string @Claim;
        public readonly string @Claimed;
        public readonly string @Sync;
        public readonly string @Use;
        public readonly string @Consumed;
        public readonly string @Complete;
        public readonly string @Breakthrough;
        public readonly string @Training;
        public readonly string @FullRealm;
        public readonly string @Waiting;
        public readonly string @MaxRealm;
        public readonly string @Ready;
        public readonly string @Accumulating;
        public readonly string @ContinueAfter;
        public readonly string @RealmComplete;
        public readonly string @BreakSuccess;
        public readonly string @PillUsed;
        public readonly string @RewardReceived;
        public readonly string @Refresh;
        public readonly string @ChangeAppearance;
        public readonly string @EquipStorage;
        public readonly string @EquipHint;
        public readonly string @Donate;
        public readonly string @ShopBuy;
        public readonly string @LoginReached;
        public readonly string @Locked;
        public readonly string @TalentReset;
        public readonly string @Settings;
        public readonly string @Hour;
        public readonly string @Minute;

        internal GameTextCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Go = ConfigBinary.ReadString(reader);
            this.@View = ConfigBinary.ReadString(reader);
            this.@Claim = ConfigBinary.ReadString(reader);
            this.@Claimed = ConfigBinary.ReadString(reader);
            this.@Sync = ConfigBinary.ReadString(reader);
            this.@Use = ConfigBinary.ReadString(reader);
            this.@Consumed = ConfigBinary.ReadString(reader);
            this.@Complete = ConfigBinary.ReadString(reader);
            this.@Breakthrough = ConfigBinary.ReadString(reader);
            this.@Training = ConfigBinary.ReadString(reader);
            this.@FullRealm = ConfigBinary.ReadString(reader);
            this.@Waiting = ConfigBinary.ReadString(reader);
            this.@MaxRealm = ConfigBinary.ReadString(reader);
            this.@Ready = ConfigBinary.ReadString(reader);
            this.@Accumulating = ConfigBinary.ReadString(reader);
            this.@ContinueAfter = ConfigBinary.ReadString(reader);
            this.@RealmComplete = ConfigBinary.ReadString(reader);
            this.@BreakSuccess = ConfigBinary.ReadString(reader);
            this.@PillUsed = ConfigBinary.ReadString(reader);
            this.@RewardReceived = ConfigBinary.ReadString(reader);
            this.@Refresh = ConfigBinary.ReadString(reader);
            this.@ChangeAppearance = ConfigBinary.ReadString(reader);
            this.@EquipStorage = ConfigBinary.ReadString(reader);
            this.@EquipHint = ConfigBinary.ReadString(reader);
            this.@Donate = ConfigBinary.ReadString(reader);
            this.@ShopBuy = ConfigBinary.ReadString(reader);
            this.@LoginReached = ConfigBinary.ReadString(reader);
            this.@Locked = ConfigBinary.ReadString(reader);
            this.@TalentReset = ConfigBinary.ReadString(reader);
            this.@Settings = ConfigBinary.ReadString(reader);
            this.@Hour = ConfigBinary.ReadString(reader);
            this.@Minute = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class ItemCfgRow
    {
        public readonly int @CfgID;
        public readonly int @Type;
        public readonly string @Name;
        public readonly string @IconKey;
        public readonly string @Description;

        internal ItemCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Type = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@IconKey = ConfigBinary.ReadString(reader);
            this.@Description = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class LoadoutInitCfgRow
    {
        public readonly int @CfgID;
        public readonly int @EssenceItemID;
        public readonly int @SoulJadeSlotCount;

        internal LoadoutInitCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@EssenceItemID = reader.ReadInt32();
            this.@SoulJadeSlotCount = reader.ReadInt32();
        }
    }

    public sealed class LobbyNavigationCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @Icon;
        public readonly string @Control;
        public readonly int @Size;
        public readonly float @Offset;

        internal LobbyNavigationCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Icon = ConfigBinary.ReadString(reader);
            this.@Control = ConfigBinary.ReadString(reader);
            this.@Size = reader.ReadInt32();
            this.@Offset = reader.ReadSingle();
        }
    }

    public sealed class QualityDisplayCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Key;
        public readonly string @Name;

        internal QualityDisplayCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Key = ConfigBinary.ReadString(reader);
            this.@Name = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class RarityDisplayCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @Tint;

        internal RarityDisplayCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Tint = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class RealmEntranceCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Node;
        public readonly int @Enabled;
        public readonly string @Hint;

        internal RealmEntranceCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Node = ConfigBinary.ReadString(reader);
            this.@Enabled = reader.ReadInt32();
            this.@Hint = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class SectMenuCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @Icon;

        internal SectMenuCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Icon = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class SettingsDisplayCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @Icon;
        public readonly string @AlternateIcon;

        internal SettingsDisplayCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Icon = ConfigBinary.ReadString(reader);
            this.@AlternateIcon = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class ShopCategoryCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;

        internal ShopCategoryCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class SkillDisplayCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @Art;
        public readonly string @Caption;
        public readonly string @Tint;
        public readonly int @EffectMask;
        public readonly int @MinTargets;
        public readonly int @Priority;

        internal SkillDisplayCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Art = ConfigBinary.ReadString(reader);
            this.@Caption = ConfigBinary.ReadString(reader);
            this.@Tint = ConfigBinary.ReadString(reader);
            this.@EffectMask = reader.ReadInt32();
            this.@MinTargets = reader.ReadInt32();
            this.@Priority = reader.ReadInt32();
        }
    }

    public sealed class SoulJadeCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Rarity;

        internal SoulJadeCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Rarity = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class SoulJadeEffectAffixCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;

        internal SoulJadeEffectAffixCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class SoulJadeLevelCfgRow
    {
        public readonly int @CfgID;
        public readonly long @UpgradeCost;
        public readonly long @RefineCost;
        public readonly int @AffixCount;
        public readonly int @UpgradePermille;
        public readonly int @NewAffixPermille;
        public readonly int[] @AllowedAttributes;

        internal SoulJadeLevelCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@UpgradeCost = reader.ReadInt64();
            this.@RefineCost = reader.ReadInt64();
            this.@AffixCount = reader.ReadInt32();
            this.@UpgradePermille = reader.ReadInt32();
            this.@NewAffixPermille = reader.ReadInt32();
            this.@AllowedAttributes = ConfigBinary.ReadArray(reader, r => r.ReadInt32());
        }
    }

    public sealed class SoulJadeSocketCfgRow
    {
        public readonly int @CfgID;
        public readonly int @X;
        public readonly int @Y;
        public readonly int @WxX;
        public readonly int @WxY;

        internal SoulJadeSocketCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@X = reader.ReadInt32();
            this.@Y = reader.ReadInt32();
            this.@WxX = reader.ReadInt32();
            this.@WxY = reader.ReadInt32();
        }
    }

    public sealed class SpellMotionCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @Source;
        public readonly float @Release;

        internal SpellMotionCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Source = ConfigBinary.ReadString(reader);
            this.@Release = reader.ReadSingle();
        }
    }

    public sealed class TalentBranchCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly string @IconKey;

        internal TalentBranchCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@IconKey = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class TalentNodeCfgRow
    {
        public readonly int @CfgID;
        public readonly int @BranchID;
        public readonly int @UIIndex;
        public readonly int @ParentID;
        public readonly int @PointCost;
        public readonly bool @IsRoot;
        public readonly string @Name;
        public readonly string @Effect;
        public readonly string @IconKey;

        internal TalentNodeCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@BranchID = reader.ReadInt32();
            this.@UIIndex = reader.ReadInt32();
            this.@ParentID = reader.ReadInt32();
            this.@PointCost = reader.ReadInt32();
            this.@IsRoot = reader.ReadBoolean();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Effect = ConfigBinary.ReadString(reader);
            this.@IconKey = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class TaskCfgRow
    {
        public readonly int @CfgID;
        public readonly int @Category;
        public readonly string @Name;
        public readonly string @Description;
        public readonly string @IconKey;
        public readonly string @Route;
        public readonly int @TaskType;
        public readonly int[] @Params;
        public readonly long @Target;
        public readonly int @NextID;
        public readonly int @Sort;
        public readonly ConfigReward[] @Rewards;

        internal TaskCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Category = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Description = ConfigBinary.ReadString(reader);
            this.@IconKey = ConfigBinary.ReadString(reader);
            this.@Route = ConfigBinary.ReadString(reader);
            this.@TaskType = reader.ReadInt32();
            this.@Params = ConfigBinary.ReadArray(reader, r => r.ReadInt32());
            this.@Target = reader.ReadInt64();
            this.@NextID = reader.ReadInt32();
            this.@Sort = reader.ReadInt32();
            this.@Rewards = ConfigBinary.ReadArray(reader, r => new ConfigReward(r));
        }
    }

    public sealed class TrailBossCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Name;
        public readonly int @Node;
        public readonly float @Height;
        public readonly string @Tint;
        public readonly string @WxTint;
        public readonly string @MainModel;
        public readonly string @WxModel;
        public readonly int @StageID;

        internal TrailBossCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Name = ConfigBinary.ReadString(reader);
            this.@Node = reader.ReadInt32();
            this.@Height = reader.ReadSingle();
            this.@Tint = ConfigBinary.ReadString(reader);
            this.@WxTint = ConfigBinary.ReadString(reader);
            this.@MainModel = ConfigBinary.ReadString(reader);
            this.@WxModel = ConfigBinary.ReadString(reader);
            this.@StageID = reader.ReadInt32();
        }
    }

    public sealed class TrailNodeCfgRow
    {
        public readonly int @CfgID;
        public readonly int @Parent;
        public readonly float @X;
        public readonly float @Y;
        public readonly float @WideX;
        public readonly float @WideY;

        internal TrailNodeCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Parent = reader.ReadInt32();
            this.@X = reader.ReadSingle();
            this.@Y = reader.ReadSingle();
            this.@WideX = reader.ReadSingle();
            this.@WideY = reader.ReadSingle();
        }
    }

    public sealed class UiMetricsCfgRow
    {
        public readonly int @CfgID;
        public readonly float @TextScale;
        public readonly float @TopPadding;
        public readonly float @FooterHeight;
        public readonly int @MinButtonSize;

        internal UiMetricsCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@TextScale = reader.ReadSingle();
            this.@TopPadding = reader.ReadSingle();
            this.@FooterHeight = reader.ReadSingle();
            this.@MinButtonSize = reader.ReadInt32();
        }
    }

    public sealed class UiPaletteCfgRow
    {
        public readonly int @CfgID;
        public readonly string @Paper;
        public readonly string @Ink;
        public readonly string @Muted;
        public readonly string @Jade;
        public readonly string @Blue;
        public readonly string @Gold;
        public readonly string @Cinnabar;
        public readonly string @LineColor;

        internal UiPaletteCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Paper = ConfigBinary.ReadString(reader);
            this.@Ink = ConfigBinary.ReadString(reader);
            this.@Muted = ConfigBinary.ReadString(reader);
            this.@Jade = ConfigBinary.ReadString(reader);
            this.@Blue = ConfigBinary.ReadString(reader);
            this.@Gold = ConfigBinary.ReadString(reader);
            this.@Cinnabar = ConfigBinary.ReadString(reader);
            this.@LineColor = ConfigBinary.ReadString(reader);
        }
    }

    public sealed class WxTrailNodeCfgRow
    {
        public readonly int @CfgID;
        public readonly int @Parent;
        public readonly float @X;
        public readonly float @Y;
        public readonly float @WideX;
        public readonly float @WideY;

        internal WxTrailNodeCfgRow(BinaryReader reader)
        {
            this.@CfgID = reader.ReadInt32();
            this.@Parent = reader.ReadInt32();
            this.@X = reader.ReadSingle();
            this.@Y = reader.ReadSingle();
            this.@WideX = reader.ReadSingle();
            this.@WideY = reader.ReadSingle();
        }
    }

}
