using UnityEngine;

public enum BuyTier { Eco, Light, Full }

[System.Serializable]
public class BuyTierRule
{
    public BuyTier tier;
    public int minCredits;         // порог
    public int spend;              // сколько тратим (фикс)
    public float powerMul = 1.0f;  // множитель силы в дуэлях
}

[CreateAssetMenu(menuName = "Match/Economy Config")]
public class EconomyConfigSO : ScriptableObject
{
    [Header("Team Buy (IGL)")]
    public BuyCall defaultCall = BuyCall.Auto;

    [Header("Loss streak")]
    public int[] lossStreakBonuses = new int[] { 1900, 2400, 2900, 3400 };
    // 1 луз подряд -> 1900, 2 -> 2400, 3 -> 2900, 4+ -> 3400


    // Сколько игроков должно быть “в состоянии купить” tier, чтобы IGL выбрал его в Auto
    [Range(1, 5)] public int fullMinAffordablePlayers = 4;
    [Range(1, 5)] public int forceMinAffordablePlayers = 3;

    public int startingCredits = 800;

    public int winBonus = 3000;
    public int lossBonus = 1900;          // MVP: фикс. Потом сделаем эскалацию.
    public int plantBonusAttack = 300;    // MVP
    public int defuseBonusDefense = 300;  // MVP

    public BuyTierRule[] rules = new BuyTierRule[]
    {
        new BuyTierRule{ tier=BuyTier.Eco,   minCredits=0,    spend=0,    powerMul=0.80f },
        new BuyTierRule{ tier=BuyTier.Light, minCredits=2200, spend=2100, powerMul=0.95f },
        new BuyTierRule{ tier=BuyTier.Full,  minCredits=3900, spend=3900, powerMul=1.10f },
    };
}