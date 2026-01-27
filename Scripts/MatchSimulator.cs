using System;
using UnityEngine;

public enum GamePlan
{
    Standard, Aggressive, DefaultHeavy
}

public class MatchSimulator
{
    public TeamModel A { get; }
    public TeamModel B { get; }

    public int ScoreA { get; private set; }
    public int ScoreB { get; private set; }

    public int RoundNumber { get; private set; } // 1..N

    public int CreditsA => creditsA;
    public int CreditsB => creditsB;

    private readonly System.Random rng;
    private readonly int roundsToWin;

    private int creditsA;
    private int creditsB;

    private int lossStreakA;
    private int lossStreakB;

    public MatchSimulator(TeamModel a, TeamModel b, int seed, int roundsToWin = 13)
    {
        A = a;
        B = b;
        rng = new System.Random(seed);
        this.roundsToWin = roundsToWin;

        // стартовые кредиты (как “пистолетный” раунд, упрощённо)
        creditsA = 800;
        creditsB = 800;

        lossStreakA = 0;
        lossStreakB = 0;

        RoundNumber = 0;
    }

    public bool IsFinished => ScoreA >= roundsToWin || ScoreB >= roundsToWin;

    public (string winner, string logLine) SimulateRound(GamePlan planA, GamePlan planB)
    {
        if (IsFinished)
            return ("", "Match already finished.");

        RoundNumber++;

        // стороны
        bool firstHalf = RoundNumber <= 12;
        Side sideA = firstHalf ? Side.Attack : Side.Defense;
        Side sideB = firstHalf ? Side.Defense : Side.Attack;

        // закуп (авто)
        BuyType buyA = DecideBuy(creditsA);
        BuyType buyB = DecideBuy(creditsB);

        int spendA = SpendForBuy(buyA, creditsA);
        int spendB = SpendForBuy(buyB, creditsB);
        creditsA -= spendA;
        creditsB -= spendB;

        // сила раунда
        float powerA = TeamPower(A, planA) * BuyMultiplier(buyA) * SideMultiplier(sideA);
        float powerB = TeamPower(B, planB) * BuyMultiplier(buyB) * SideMultiplier(sideB);

        // контролируемая случайность
        powerA *= (float)(0.9 + rng.NextDouble() * 0.2);
        powerB *= (float)(0.9 + rng.NextDouble() * 0.2);

        bool aWins = powerA >= powerB;
        if (aWins) ScoreA++; else ScoreB++;

        // экономика после раунда
        ApplyRoundRewards(aWins);

        // лог
        string line = BuildRoundLog(
            round: RoundNumber,
            aWins: aWins,
            sideA: sideA, sideB: sideB,
            buyA: buyA, buyB: buyB,
            powerA: powerA, powerB: powerB,
            planA: planA, planB: planB
        );

        return (aWins ? A.Name : B.Name, line);
    }

    private void ApplyRoundRewards(bool aWins)
    {
        const int winReward = 3000;
        const int baseLoss = 1900;

        if (aWins)
        {
            creditsA += winReward;
            creditsB += baseLoss + LossBonus(lossStreakB);
            lossStreakA = 0;
            lossStreakB++;
        }
        else
        {
            creditsB += winReward;
            creditsA += baseLoss + LossBonus(lossStreakA);
            lossStreakB = 0;
            lossStreakA++;
        }

        creditsA = Mathf.Clamp(creditsA, 0, 9000);
        creditsB = Mathf.Clamp(creditsB, 0, 9000);
    }

    private int LossBonus(int streak)
    {
        // простая эскалация (упрощённо)
        // 0->0, 1->300, 2->600, 3+->900
        int s = Mathf.Clamp(streak, 0, 3);
        return s * 300;
    }

    private BuyType DecideBuy(int credits)
    {
        if (credits >= 3900) return BuyType.Full;
        if (credits >= 2400) return BuyType.Force;
        return BuyType.Eco;
    }

    private int SpendForBuy(BuyType buy, int credits)
    {
        int cost = buy switch
        {
            BuyType.Full => 3900,
            BuyType.Force => 2600,
            _ => 800
        };

        // если не хватает — тратим всё (чтобы не уходить в минус)
        return Mathf.Min(cost, credits);
    }

    private float BuyMultiplier(BuyType buy) => buy switch
    {
        BuyType.Full => 1.12f,
        BuyType.Force => 1.03f,
        _ => 0.90f
    };

    private float SideMultiplier(Side side)
    {
        // можно потом завязать на карту/мету; пока чуть-чуть разнообразия
        return side == Side.Attack ? 1.00f : 1.00f;
    }

    private float TeamPower(TeamModel t, GamePlan plan)
    {
        float sum = 0f;

        foreach (var p in t.Players)
        {
            float baseSkill =
                0.30f * p.Aim +
                0.18f * p.Utility +
                0.18f * p.GameSense +
                0.14f * p.Comms +
                0.12f * p.Discipline +
                0.08f * p.Clutch;

            float formMul = 1f + (p.Form / 50f);
            float fatigueMul = 1f - (p.Fatigue / 200f);
            float moraleMul = 0.85f + (p.Morale / 200f);

            float planMul = plan switch
            {
                GamePlan.Aggressive => (p.Role == Role.Entry ? 1.08f : 0.98f),
                GamePlan.DefaultHeavy => (p.Role == Role.Control || p.Role == Role.Anchor ? 1.06f : 0.99f),
                _ => 1.0f
            };

            sum += baseSkill * formMul * fatigueMul * moraleMul * planMul;
        }

        float avgComms = 0f, avgDisc = 0f;
        foreach (var p in t.Players) { avgComms += p.Comms; avgDisc += p.Discipline; }
        avgComms /= t.Players.Count; avgDisc /= t.Players.Count;

        float synergyMul = 0.90f + (avgComms + avgDisc) / 400f;
        return sum * synergyMul;
    }

    private string BuildRoundLog(
        int round, bool aWins,
        Side sideA, Side sideB,
        BuyType buyA, BuyType buyB,
        float powerA, float powerB,
        GamePlan planA, GamePlan planB)
    {
        string winner = aWins ? A.Name : B.Name;

        // “событие” зависит от близости сил
        float ratio = Mathf.Min(powerA, powerB) / Mathf.Max(powerA, powerB);
        string keyEvent =
            ratio >= 0.97f ? "Clutch round." :
            ratio >= 0.92f ? "Close execute." :
            "Clean conversion.";

        string aTag = $"{A.Name}({ShortSide(sideA)})";
        string bTag = $"{B.Name}({ShortSide(sideB)})";

        return $"R{round:00} | {aTag} {buyA} vs {bTag} {buyB} | W: {winner} | {keyEvent} | Eco: {CreditsA}/{CreditsB}";
    }

    private string ShortSide(Side s) => s == Side.Attack ? "ATK" : "DEF";
}