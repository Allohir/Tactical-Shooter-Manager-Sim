using UnityEngine;

public struct TeamBuyReport
{
    public BuyCall call;
    public BuyTier desiredTier;

    public float avgCreditsBefore;
    public float avgCreditsAfter;

    public int couldFollowPlan;  // сколько игроков реально могли купить желаемый tier с учётом cap+reserve
    public int didFollowPlan;    // сколько реально купили желаемый tier
}

public static class EconomySystem
{
    public static void AutoBuy(TeamRuntime team, EconomyConfigSO cfg)
    {
        for (int i = 0; i < team.players.Length; i++)
        {
            var p = team.players[i];
            var rule = PickRule(cfg, p.credits);

            p.buyTier = rule.tier;
            p.powerMul = rule.powerMul;

            // тратим фиксированно, но не уходим в минус
            p.credits = Mathf.Max(0, p.credits - rule.spend);
        }
    }

    public static TeamBuyReport RunTeamBuy(TeamRuntime team, EconomyConfigSO cfg, TacticBuyPolicy policy)
    {
        if (policy == null) policy = new TacticBuyPolicy();

        var report = new TeamBuyReport();

        report.call = DecideIGLCall(team, policy);
        report.desiredTier = report.call switch
        {
            BuyCall.Full => BuyTier.Full,
            BuyCall.Force => BuyTier.Light,
            _ => BuyTier.Eco
        };

        // Средние кредиты ДО закупки
        report.avgCreditsBefore = AverageCredits(team);

        // Сколько игроков МОГЛИ купить план (учёт cap + reserve)
        int maxSpend = report.call switch
        {
            BuyCall.Full => policy.fullMaxSpend,
            BuyCall.Force => policy.forceMaxSpend,
            _ => policy.saveMaxSpend
        };

        var desiredRule = GetRule(cfg, report.desiredTier);
        int desiredSpend = Mathf.Min(desiredRule.spend, maxSpend);

        report.couldFollowPlan = CountCouldSpend(team, desiredSpend, policy.reserveCredits);

        // Применяем закупку
        ApplyTeamBuy(team, cfg, policy, report.call);

        // Средние кредиты ПОСЛЕ закупки
        report.avgCreditsAfter = AverageCredits(team);

        // Сколько реально купили желаемый tier
        report.didFollowPlan = CountBoughtTier(team, report.desiredTier);

        return report;
    }

    private static float AverageCredits(TeamRuntime team)
    {
        float sum = 0f;
        for (int i = 0; i < team.players.Length; i++)
            sum += team.players[i].credits;
        return sum / team.players.Length;
    }

    private static int CountCouldSpend(TeamRuntime team, int spend, int reserve)
    {
        // Если spend == 0 (save) — все могут следовать плану
        if (spend <= 0) return team.players.Length;

        int c = 0;
        for (int i = 0; i < team.players.Length; i++)
        {
            int budget = Mathf.Max(0, team.players[i].credits - reserve);
            if (budget >= spend) c++;
        }
        return c;
    }

    private static int CountBoughtTier(TeamRuntime team, BuyTier tier)
    {
        int c = 0;
        for (int i = 0; i < team.players.Length; i++)
            if (team.players[i].buyTier == tier) c++;
        return c;
    }

    public static void ApplyRoundRewards(TeamRuntime teamA, TeamRuntime teamB, EconomyConfigSO cfg, int winnerTeamId, bool spikePlanted, bool defused, int attackersTeamId)
    {
        // base win/loss money with streak
        ApplyWinLoss(teamA, cfg, winnerTeamId == 0);
        ApplyWinLoss(teamB, cfg, winnerTeamId == 1);

        // MVP: бонусы за плэнт/дефуз
        if (spikePlanted)
        {
            var atk = (attackersTeamId == 0) ? teamA : teamB;
            AddToAll(atk, cfg.plantBonusAttack);
        }

        if (defused)
        {
            var def = (attackersTeamId == 0) ? teamB : teamA;
            AddToAll(def, cfg.defuseBonusDefense);
        }
    }

    private static void ApplyWinLoss(TeamRuntime team, EconomyConfigSO cfg, bool isWinner)
    {
        if (isWinner)
        {
            team.lossStreak = 0;
            AddToAll(team, cfg.winBonus);
            return;
        }

        team.lossStreak++;

        int lossBonus = GetLossBonus(cfg, team.lossStreak);
        AddToAll(team, lossBonus);
    }

    private static int GetLossBonus(EconomyConfigSO cfg, int lossStreak)
    {
        if (cfg.lossStreakBonuses == null || cfg.lossStreakBonuses.Length == 0)
            return 1900;

        int idx = Mathf.Clamp(lossStreak - 1, 0, cfg.lossStreakBonuses.Length - 1);
        return cfg.lossStreakBonuses[idx];
    }

    private static void AddToAll(TeamRuntime team, int amount)
    {
        for (int i = 0; i < team.players.Length; i++)
            team.players[i].credits += amount;
    }

    private static void GiveBase(TeamRuntime team, EconomyConfigSO cfg, bool isWinner)
    {
        int add = isWinner ? cfg.winBonus : cfg.lossBonus;
        AddToAll(team, add);
    }

    private static BuyTierRule PickRule(EconomyConfigSO cfg, int credits)
    {
        // правила должны быть отсортированы по minCredits по возрастанию (как в примере)
        BuyTierRule best = cfg.rules[0];
        for (int i = 0; i < cfg.rules.Length; i++)
            if (credits >= cfg.rules[i].minCredits) best = cfg.rules[i];
        return best;
    }

    public static BuyCall DecideIGLCall(TeamRuntime team, TacticBuyPolicy policy)
    {
        if (policy == null) return BuyCall.Auto;
        if (policy.defaultCall != BuyCall.Auto) return policy.defaultCall;

        int canFull = CountAffordable(team, policy.fullMinCredits);
        if (canFull >= policy.fullMinAffordablePlayers) return BuyCall.Full;

        int canForce = CountAffordable(team, policy.forceMinCredits);
        if (canForce >= policy.forceMinAffordablePlayers) return BuyCall.Force;

        return BuyCall.Save;
    }

    public static void ApplyTeamBuy(TeamRuntime team, EconomyConfigSO cfg, TacticBuyPolicy policy, BuyCall call)
    {
        // Какая цель команды + какие лимиты трат
        int maxSpend = call switch
        {
            BuyCall.Full => policy.fullMaxSpend,
            BuyCall.Force => policy.forceMaxSpend,
            _ => policy.saveMaxSpend
        };

        // Находим лучший доступный тир в пределах maxSpend
        // (используем cfg.rules как “каталог вариантов”: Eco/Light/Full)
        for (int i = 0; i < team.players.Length; i++)
        {
            var p = team.players[i];

            BuyTierRule best = PickBestRuleUnderCap(cfg, p.credits, maxSpend, policy.reserveCredits);

            p.buyTier = best.tier;
            p.powerMul = best.powerMul;

            int spend = Mathf.Min(best.spend, maxSpend);
            // резерв: не позволяем тратить так, чтобы уйти ниже reserveCredits
            int allowedSpend = Mathf.Max(0, p.credits - policy.reserveCredits);
            spend = Mathf.Min(spend, allowedSpend);

            p.credits = Mathf.Max(0, p.credits - spend);
        }
    }

    private static int CountAffordable(TeamRuntime team, int minCredits)
    {
        int c = 0;
        for (int i = 0; i < team.players.Length; i++)
            if (team.players[i].credits >= minCredits) c++;
        return c;
    }

    private static BuyTierRule GetRule(EconomyConfigSO cfg, BuyTier tier)
    {
        for (int i = 0; i < cfg.rules.Length; i++)
            if (cfg.rules[i].tier == tier) return cfg.rules[i];

        Debug.LogError($"EconomyConfig: missing rule for tier {tier}");
        return cfg.rules[0];
    }

    private static BuyTierRule PickBestRuleUnderCap(EconomyConfigSO cfg, int credits, int maxSpend, int reserve)
    {
        // выбираем самый “дорогой” rule, который:
        // 1) spend <= maxSpend
        // 2) spend <= credits - reserve
        // 3) доступен по credits
        int budget = Mathf.Max(0, credits - reserve);

        BuyTierRule best = cfg.rules[0];
        for (int i = 0; i < cfg.rules.Length; i++)
        {
            var r = cfg.rules[i];
            if (r.spend <= maxSpend && r.spend <= budget)
            {
                // предполагаем, что Full spend > Light spend > Eco spend
                if (r.spend >= best.spend) best = r;
            }
        }
        return best;
    }
}