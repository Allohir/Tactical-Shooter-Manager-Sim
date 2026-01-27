using System;
using UnityEngine;

[Serializable]
public class TacticBuyPolicy
{
    [Header("Auto decision (how many players must be able to follow the plan)")]
    [Range(1, 5)] public int fullMinAffordablePlayers = 4;
    [Range(1, 5)] public int forceMinAffordablePlayers = 3;

    [Header("Per-player thresholds (credits required to be counted as 'affordable')")]
    public int fullMinCredits = 3900;
    public int forceMinCredits = 2200;

    [Header("Spend caps per call (max each player is allowed to spend)")]
    public int saveMaxSpend = 0;
    public int forceMaxSpend = 2100;
    public int fullMaxSpend = 3900;

    [Header("Optional reserve (keep at least this much after buy)")]
    public int reserveCredits = 0;

    public BuyCall defaultCall = BuyCall.Auto;
}

[CreateAssetMenu(menuName = "Match/Team Strategy Profile")]
public class TeamStrategyProfileSO : ScriptableObject
{
    public string profileName = "Default Strategy";
    public TacticBuyPolicy buyPolicy = new TacticBuyPolicy();
}