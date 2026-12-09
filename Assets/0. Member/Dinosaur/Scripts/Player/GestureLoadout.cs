using System;
using UnityEngine;

internal static class GestureLoadout
{
    private const string SaveKey = "GestureLoadout.v1";

    // These are the gestures already available in the team build. Level rewards are not granted here.
    internal static readonly int[] ownedGestures =
    {
        PlayerAnimation.ThumbsUpGesture, PlayerAnimation.PointingGesture, PlayerAnimation.ThinkingGesture
    };

    internal static int[] load(int count)
    {
        string saved = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
        return decode(count, saved);
    }

    internal static int[] decode(int count, string saved)
    {
        int[] slots = new int[count];
        if (saved == null)
        {
            if (count > 0) slots[0] = PlayerAnimation.ThumbsUpGesture;
            if (count > 1) slots[1] = PlayerAnimation.PointingGesture;
            if (count > 2) slots[count - 1] = PlayerAnimation.ThinkingGesture;
            return slots;
        }

        string[] entries = saved.Split(',');
        for (int i = 0; i < Math.Min(count, entries.Length); i++)
        {
            if (int.TryParse(entries[i], out int id) && Array.IndexOf(ownedGestures, id) >= 0 &&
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
        PlayerAnimation.PointingGesture => "가리키기",
        PlayerAnimation.ThinkingGesture => "생각하기",
        _ => "미등록"
    };
}