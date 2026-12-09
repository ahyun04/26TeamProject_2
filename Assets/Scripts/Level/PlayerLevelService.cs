using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

internal enum LevelRewardState { None, Locked, Claimable, Claimed }

[Serializable]
internal sealed class PlayerLevelData
{
    public int level = 1;                                // 현재 레벨
    public int currentExp;                               // 현재 레벨의 경험치
    public int totalExp;                                 // 누적 총 경험치
    public List<int> claimedLevels = new List<int>();    // 보상을 수령한 레벨
}

/// <summary>저장소. 지금은 PC 로컬(PlayerPrefs). 나중에 서버 저장으로 바꾸려면 이 인터페이스만 새로 구현하면 된다.</summary>
internal interface IPlayerDataStore
{
    PlayerLevelData load();
    void save(PlayerLevelData data);
}

/// <summary>PlayerPrefs 저장. 값을 임의로 고치면 검증값이 달라져 초기화된다(간단한 변조 방지).</summary>
internal sealed class PlayerPrefsDataStore : IPlayerDataStore
{
    private const string key = "TrustNoOne.PlayerLevel";
    private const string salt = "TNO-level-v1";

    public PlayerLevelData load()
    {
        string raw = PlayerPrefs.GetString(key, string.Empty);
        if (string.IsNullOrEmpty(raw)) return null;
        int split = raw.IndexOf(':');
        if (split <= 0) return null;
        string json = raw.Substring(split + 1);
        if (raw.Substring(0, split) != sign(json))
        {
            Debug.LogWarning("[PlayerLevel] 저장 데이터 검증에 실패해 초기화합니다.");
            return null;
        }
        try { return JsonUtility.FromJson<PlayerLevelData>(json); }
        catch (Exception) { return null; }
    }

    public void save(PlayerLevelData data)
    {
        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(key, sign(json) + ":" + json);
        PlayerPrefs.Save();
    }

    private static string sign(string json)
    {
        using (SHA256 sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(json + salt)), 0, 8);
    }
}

/// <summary>플레이어 레벨/경험치/보상 수령 관리. 씬이 바뀌어도 유지되는 static 서비스.</summary>
internal static class PlayerLevelService
{
    internal static event Action changed;       // 레벨/경험치/수령 상태 변경
    internal static event Action<int> leveledUp; // 레벨 상승 (새 레벨)

    private static readonly IPlayerDataStore store = new PlayerPrefsDataStore();
    private static PlayerLevelData loaded;
    private static int pendingGain;     // 아직 화면에 안 보여준 획득 경험치
    private static int pendingLevelUp;  // 아직 화면에 안 보여준 레벨업 (새 레벨, 없으면 0)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void reset() //에디터 재실행 시 정적 상태 초기화
    {
        loaded = null;
        pendingGain = 0;
        pendingLevelUp = 0;
        changed = null;
        leveledUp = null;
    }

    private static PlayerLevelData data => loaded ??= sanitize(store.load());

    private static PlayerLevelData sanitize(PlayerLevelData source)
    {
        PlayerLevelData result = source ?? new PlayerLevelData();
        result.level = Mathf.Clamp(result.level, 1, LevelTable.MaxLevel);
        result.currentExp = result.level >= LevelTable.MaxLevel ? 0 : Mathf.Max(0, result.currentExp);
        result.totalExp = Mathf.Max(0, result.totalExp);
        if (result.claimedLevels == null) result.claimedLevels = new List<int>();
        result.claimedLevels.RemoveAll(level => level > result.level || !LevelTable.tryGetReward(level, out _));
        return result;
    }

    internal static int level => data.level;
    internal static int currentExp => data.currentExp;
    internal static int totalExp => data.totalExp;
    internal static bool isMax => data.level >= LevelTable.MaxLevel;
    internal static int requiredExp => isMax ? 0 : LevelTable.requiredExperience(data.level);
    internal static float progress => isMax ? 1f : Mathf.Clamp01((float)data.currentExp / requiredExp);

    /// <summary>게임 결과 경험치 지급. 승리 150 / 패배 20. 남은 경험치는 다음 레벨로 이월된다.</summary>
    internal static int addGameResult(bool win)
    {
        int gain = win ? LevelTable.WinExperience : LevelTable.LoseExperience;
        PlayerLevelData d = data;
        d.totalExp += gain;
        pendingGain += gain;

        if (d.level < LevelTable.MaxLevel)
        {
            d.currentExp += gain;
            while (d.level < LevelTable.MaxLevel && d.currentExp >= LevelTable.requiredExperience(d.level))
            {
                d.currentExp -= LevelTable.requiredExperience(d.level);
                d.level++;
                pendingLevelUp = d.level;
                leveledUp?.Invoke(d.level);
            }
            if (d.level >= LevelTable.MaxLevel) d.currentExp = 0; // 최대 레벨은 더 오르지 않는다
        }

        persist();
        changed?.Invoke();
        return gain;
    }

    internal static LevelRewardState rewardState(int rewardLevel)
    {
        if (!LevelTable.tryGetReward(rewardLevel, out _)) return LevelRewardState.None;
        if (data.claimedLevels.Contains(rewardLevel)) return LevelRewardState.Claimed;
        return rewardLevel <= data.level ? LevelRewardState.Claimable : LevelRewardState.Locked;
    }

    /// <summary>보상 수령. 도달한 레벨의 미수령 보상만 받을 수 있고 중복 수령은 막는다.</summary>
    internal static bool tryClaim(int rewardLevel)
    {
        if (rewardState(rewardLevel) != LevelRewardState.Claimable) return false;
        data.claimedLevels.Add(rewardLevel);
        persist();
        changed?.Invoke();
        return true;
    }

    /// <summary>외형 아이템을 쓸 수 있는지. 레벨 보상이 아닌 아이템은 항상 true, 보상이면 수령한 뒤에만 true.</summary>
    internal static bool isUnlocked(int itemId)
    {
        if (!LevelTable.tryGetRewardLevel(itemId, out int rewardLevel)) return true;
        return data.claimedLevels.Contains(rewardLevel);
    }

    /// <summary>제스처를 보유했는지. 레벨 보상 제스처는 수령한 뒤에만 true, 나머지는 기본 지급.</summary>
    internal static bool isGestureUnlocked(int gestureId)
    {
        if (!LevelTable.tryGetGestureRewardLevel(gestureId, out int rewardLevel)) return true;
        return data.claimedLevels.Contains(rewardLevel);
    }

    internal static int consumePendingGain()
    {
        int value = pendingGain;
        pendingGain = 0;
        return value;
    }

    internal static int consumePendingLevelUp()
    {
        int value = pendingLevelUp;
        pendingLevelUp = 0;
        return value;
    }

    private static void persist()
    {
        try { store.save(data); }
        catch (Exception exception) { Debug.LogError($"[PlayerLevel] 저장 실패: {exception.Message}"); }
    }
}