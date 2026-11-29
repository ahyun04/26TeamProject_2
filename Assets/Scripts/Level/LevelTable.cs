using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 레벨 밸런스와 레벨 보상 데이터 (시트 '레벨데이터' 기준). 값을 바꾸려면 이 파일만 고치면 된다.
/// </summary>
internal static class LevelTable
{
    internal const int MaxLevel = 20;        // 시트의 마지막 레벨
    internal const int WinExperience = 150;  // 승리 시 지급 경험치
    internal const int LoseExperience = 20;  // 패배 시 지급 경험치

    internal readonly struct LevelReward
    {
        internal readonly int itemId;                // 아이템데이터 ID (PlayerCosmeticsCatalog 의 id)
        internal readonly PlayerAppearanceSlot slot; // 장착 부위
        internal readonly string name;               // 보상 이름

        internal LevelReward(int itemId, PlayerAppearanceSlot slot, string name)
        {
            this.itemId = itemId;
            this.slot = slot;
            this.name = name;
        }
    }

    // 레벨 -> 보상. 시트에 없는 레벨(1, 11~20)은 보상 없음
    private static readonly Dictionary<int, LevelReward> rewards = new()
    {
        { 2, new LevelReward(1002, PlayerAppearanceSlot.Face, "빨간코") },
        { 3, new LevelReward(1003, PlayerAppearanceSlot.Face, "별") },
        { 4, new LevelReward(1004, PlayerAppearanceSlot.Body, "개구리 가방") },
        { 5, new LevelReward(1005, PlayerAppearanceSlot.Head, "곰돌이 머리띠") },
        { 6, new LevelReward(1006, PlayerAppearanceSlot.Head, "고양이 머리띠") },
        { 7, new LevelReward(1007, PlayerAppearanceSlot.Head, "사슴 머리띠") },
        { 8, new LevelReward(1008, PlayerAppearanceSlot.Head, "강아지 머리띠") },
        { 9, new LevelReward(1009, PlayerAppearanceSlot.Head, "토끼 머리띠") },
        { 10, new LevelReward(1010, PlayerAppearanceSlot.Head, "개구리 모자") },
    };

    /// <summary>해당 레벨에서 다음 레벨로 가는 데 필요한 경험치 (시트: Lv1=100, Lv2=150 ... Lv20=1050).</summary>
    internal static int requiredExperience(int level)
    {
        return 50 * (Mathf.Max(1, level) + 1);
    }

    internal static bool tryGetReward(int level, out LevelReward reward)
    {
        return rewards.TryGetValue(level, out reward);
    }

    /// <summary>아이템 ID 가 레벨 보상이면 그 보상을 주는 레벨을 돌려준다.</summary>
    internal static bool tryGetRewardLevel(int itemId, out int level)
    {
        foreach (KeyValuePair<int, LevelReward> pair in rewards)
            if (pair.Value.itemId == itemId)
            {
                level = pair.Key;
                return true;
            }
        level = 0;
        return false;
    }
}