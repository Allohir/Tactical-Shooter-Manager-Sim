using UnityEngine;
using TMPro;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

public class MatchFlowController : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private RoundDirector roundDirector;
    [SerializeField] private MatchHUD hud;

    [Header("Tactics (same map)")]
    [SerializeField] private TacticDefinition attackTactic;   // side=Attack
    [SerializeField] private TacticDefinition defenseTactic;  // side=Defense

    [Header("Match Rules")]
    [SerializeField] private int roundsToWin = 13;
    [SerializeField] private int halftimeAfterRounds = 12;
    [SerializeField] private float interRoundDelay = 2.5f;

    [Header("UI")]
    [SerializeField] private TMP_Text matchScoreText;   // "A 0 : 0 B"
    [SerializeField] private TMP_Text halfText;         // "Half 1" / "Half 2"

    [SerializeField] private EconomyConfigSO economy;
    [SerializeField] private TeamRosterSO rosterA;
    [SerializeField] private TeamRosterSO rosterB;

    private TeamRuntime teamAState;
    private TeamRuntime teamBState;
    private TeamStrategyProfileSO strategyA;
    private TeamStrategyProfileSO strategyB;

    private int scoreA, scoreB;
    private int roundNumber; // 1..N
    private bool half2;      // false = half1, true = half2
    private bool matchRunning;
    private float nextRoundAt;

    private Dictionary<string, int> reasonCounts = new Dictionary<string, int>();
    private bool matchEnded;

    private void Awake()
    {
        if (roundDirector != null)
            roundDirector.OnRoundEnded += HandleRoundEnded;
    }

    private void OnDestroy()
    {
        if (roundDirector != null)
            roundDirector.OnRoundEnded -= HandleRoundEnded;
    }

    public void StartMatch()
    {
        reasonCounts.Clear();
        matchEnded = false;

        teamAState = new TeamRuntime(rosterA, economy.startingCredits);
        teamBState = new TeamRuntime(rosterB, economy.startingCredits);
        scoreA = 0;
        scoreB = 0;
        roundNumber = 0;
        half2 = false;
        matchRunning = true;

        UpdateUI();
        ScheduleNextRound(0f); // сразу старт
    }

    private void Update()
    {
        if (!matchRunning) return;

        if (Time.time >= nextRoundAt && roundDirector != null)
        {
            // Защита от повторного старта: ставим далеко вперёд
            nextRoundAt = float.MaxValue;
            StartNextRound();
        }
    }

    private void StartNextRound()
    {
        if (!matchRunning) return;

        // Проверка конца матча
        if (scoreA >= roundsToWin || scoreB >= roundsToWin)
        {
            EndMatch();
            return;
        }

        // Переход во 2 половину
        if (!half2 && roundNumber == halftimeAfterRounds)
        {
            half2 = true;
            UpdateUI();
        }

        roundNumber++;

        // Half 1: A=ATK, B=DEF => defendersTeamId = 1
        // Half 2: A=DEF, B=ATK => defendersTeamId = 0
        int defendersId = half2 ? 0 : 1;

        TacticDefinition teamA = half2 ? defenseTactic : attackTactic;
        TacticDefinition teamB = half2 ? attackTactic : defenseTactic;

        int seed = 10000 + roundNumber; // детерминированность

        var policyA = (teamA.strategyProfile != null) ? teamA.strategyProfile.buyPolicy : teamA.buyPolicyFallback;
        var policyB = (teamB.strategyProfile != null) ? teamB.strategyProfile.buyPolicy : teamB.buyPolicyFallback;

        TeamBuyReport reportA = EconomySystem.RunTeamBuy(teamAState, economy, policyA);
        TeamBuyReport reportB = EconomySystem.RunTeamBuy(teamBState, economy, policyB);

        roundDirector.SetRoundRoster(teamAState.players, teamBState.players);

        if (hud != null)
            hud.SetBuyInfo(teamAState.teamName, reportA, teamBState.teamName, reportB);


        // Передаём в RoundDirector для дуэлей
        roundDirector.SetRoundRoster(teamAState.players, teamBState.players);

        roundDirector.BeginRound(teamA, teamB, defendersId, seed);
        UpdateUI();
    }

    private void HandleRoundEnded(int winnerTeamId, string reason, float timeLeft)
    {
        // winnerTeamId: 0 = Team A (как в RoundDirector), 1 = Team B
        // В Half2 роли сторон меняются, но TeamId остаётся тем же, так что счёт считаем напрямую.
        if (winnerTeamId == 0) scoreA++;
        else scoreB++;

        UpdateUI();

        // Конец матча?
        if (scoreA >= roundsToWin || scoreB >= roundsToWin)
        {
            EndMatch();
            return;
        }

        EconomySystem.ApplyRoundRewards(teamAState, teamBState, economy, winnerTeamId, roundDirector.SpikePlanted, reason == "DEFUSED", roundDirector.AttackersTeamId);
        if (!string.IsNullOrEmpty(reason))
        {
            if (!reasonCounts.ContainsKey(reason)) reasonCounts[reason] = 0;
            reasonCounts[reason]++;
        }

        ScheduleNextRound(interRoundDelay);
    }

    private void ScheduleNextRound(float delay)
    {
        nextRoundAt = Time.time + Mathf.Max(0f, delay);
    }

    private void EndMatch()
    {
        if (matchEnded) return;
        matchEnded = true;

        matchRunning = false;

        int winnerTeamId = (scoreA > scoreB) ? 0 : 1;

        var gs = GameStateManager.I;
        if (gs != null)
        {
            var summary = new MatchSummary
            {
                mapId = (attackTactic != null && attackTactic.map != null) ? attackTactic.map.mapId : "(unknown)",
                teamAName = teamAState != null ? teamAState.teamName : "Team A",
                teamBName = teamBState != null ? teamBState.teamName : "Team B",
                scoreA = scoreA,
                scoreB = scoreB,
                winnerTeamId = winnerTeamId,
                roundsPlayed = scoreA + scoreB
            };

            foreach (var kv in reasonCounts)
                summary.reasons.Add(new ReasonCount { reason = kv.Key, count = kv.Value });

            gs.lastMatch = summary;
        }

        SceneManager.LoadScene(SceneRoutes.MatchResult);
    }

    private void UpdateUI()
    {
        if (matchScoreText != null)
            matchScoreText.text = $"A {scoreA} : {scoreB} B";

        if (halfText != null)
            halfText.text = half2 ? "Half 2" : "Half 1";
    }

    public void SetContentFromSetup(
    TacticDefinition atk,
    TacticDefinition def,
    TeamRosterSO rosterA,
    TeamRosterSO rosterB,
    TeamStrategyProfileSO stratA,
    TeamStrategyProfileSO stratB,
    EconomyConfigSO economy)
    {
        this.attackTactic = atk;
        this.defenseTactic = def;

        this.rosterA = rosterA;
        this.rosterB = rosterB;

        this.strategyA = stratA;
        this.strategyB = stratB;

        this.economy = economy;
    }
}