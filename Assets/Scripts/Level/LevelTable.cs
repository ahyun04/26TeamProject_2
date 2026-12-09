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
        internal readonly int gestureId;             // 제스처 보상이면 PlayerAnimation 제스처 ID, 외형 보상이면 0

        internal LevelReward(int itemId, PlayerAppearanceSlot slot, string name)
        {
            this.itemId = itemId;
            this.slot = slot;
            this.name = name;
            gestureId = 0;
        }

        internal LevelReward(int gestureId, string name) //제스처 보상
        {
            itemId = 0;
            slot = default;
            this.name = name;
            this.gestureId = gestureId;
        }
    }

    // 레벨 -> 보상. 시트에서 보상이 없거나 아직 게임에 없는 제스처인 레벨은 보상 없음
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
        { 12, new LevelReward(PlayerAnimation.ThinkingGesture, "생각하기") },
        { 13, new LevelReward(PlayerAnimation.LaughGesture, "폭소하기") },
        { 14, new LevelReward(PlayerAnimation.AgreeGesture, "동의하기") },
        { 15, new LevelReward(PlayerAnimation.ThumbsUpGesture, "엄지척") }, // Thumb_Up.fbx
        { 16, new LevelReward(PlayerAnimation.FollowMeGesture, "따라와") },
        { 18, new LevelReward(PlayerAnimation.PointRightGesture, "오른쪽 지목") },
        { 20, new LevelReward(PlayerAnimation.PointLeftGesture, "왼쪽 지목") },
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
            if (pair.Value.gestureId == 0 && pair.Value.itemId == itemId)
            {
                level = pair.Key;
                return true;
            }
        level = 0;
        return false;
    }

    /// <summary>제스처 ID 가 레벨 보상이면 그 보상을 주는 레벨을 돌려준다.</summary>
    internal static bool tryGetGestureRewardLevel(int gestureId, out int level)
    {
        foreach (KeyValuePair<int, LevelReward> pair in rewards)
            if (pair.Value.gestureId != 0 && pair.Value.gestureId == gestureId)
            {
                level = pair.Key;
                return true;
            }
        level = 0;
        return false;
    }
}