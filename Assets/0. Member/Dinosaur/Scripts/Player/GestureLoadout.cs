using System;
using UnityEngine;

internal static class GestureLoadout
{
    private const string SaveKey = "GestureLoadout.v1";

    // 게임에 있는 제스처 전체 (시트 '제스처데이터' 순서). 레벨 보상 제스처는 보상을 받은 뒤에만 보유 목록에 들어간다
    private static readonly int[] allGestures =
    {
        PlayerAnimation.PointingGesture, PlayerAnimation.ThinkingGesture, PlayerAnimation.DisagreeGesture,
        PlayerAnimation.LaughGesture, PlayerAnimation.AgreeGesture, PlayerAnimation.ThumbsUpGesture,
        PlayerAnimation.FollowMeGesture, PlayerAnimation.PointRightGesture, PlayerAnimation.PointLeftGesture,
        PlayerAnimation.HelloGesture
    };

    internal static int[] ownedGestures => Array.FindAll(allGestures, PlayerLevelService.isGestureUnlocked);

    internal static int[] load(int count)
    {
        string saved = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
        return decode(count, saved);
    }

    internal static int[] decode(int count, string saved)
    {
        int[] slots = new int[count];
        int[] owned = ownedGestures;
        if (saved == null) // 처음에는 보유한 제스처를 앞 칸부터 등록
        {
            for (int i = 0; i < Math.Min(count, owned.Length); i++) slots[i] = owned[i];
            return slots;
        }

        string[] entries = saved.Split(',');
        for (int i = 0; i < Math.Min(count, entries.Length); i++)
        {
            if (int.TryParse(entries[i], out int id) && Array.IndexOf(owned, id) >= 0 &&
                Array.IndexOf(slots, id) < 0) slots[i] = id;
        }
        return slots;
    }

    internal static void save(int[] slots)
    {
        PlayerPrefs.SetString(SaveKey, encode(slots));
        PlayerPrefs.Save();
    }

    internal static string encode(int[] slots) => string.Join(",", slots);

    internal static bool equip(int[] slots, int id, int target)
    {
        if (target < 0 || target >= slots.Length || Array.IndexOf(ownedGestures, id) < 0) return false;

        int old = Array.IndexOf(slots, id);
        if (old == target) return true;
        if (old >= 0) slots[old] = slots[target];
        slots[target] = id;
        return true;
    }

    internal static string name(int id) => id switch
    {
        PlayerAnimation.ThumbsUpGesture => "엄지척",
        PlayerAnimation.PointingGesture => "지목하기",
        PlayerAnimation.ThinkingGesture => "생각하기",
        PlayerAnimation.LaughGesture => "폭소하기",
        PlayerAnimation.AgreeGesture => "동의하기",
        PlayerAnimation.FollowMeGesture => "따라와",
        PlayerAnimation.PointRightGesture => "오른쪽 지목",
        PlayerAnimation.PointLeftGesture => "왼쪽 지목",
        PlayerAnimation.DisagreeGesture => "절레절레",
        PlayerAnimation.HelloGesture => "인사",
        _ => "미등록"
    };
}