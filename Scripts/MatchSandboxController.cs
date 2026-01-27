using System.Text;
using UnityEngine;
using TMPro;

public class MatchSandboxController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text teamAText;
    [SerializeField] private TMP_Text teamBText;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text logText;

    [Header("Config")]
    [SerializeField] private int seed = 12345;
    [SerializeField] private int roundsToWin = 13;
    [SerializeField] private GamePlan planA = GamePlan.Standard;
    [SerializeField] private GamePlan planB = GamePlan.Standard;

    private TeamModel teamA;
    private TeamModel teamB;
    private MatchSimulator sim;

    public void GenerateTeams()
    {
        teamA = TeamGenerator.CreateTeam("Team A", seed);
        teamB = TeamGenerator.CreateTeam("Team B", seed + 1);
        sim = new MatchSimulator(teamA, teamB, seed + 999, roundsToWin);

        logText.text = "";
        RenderTeams();
        RenderScore();
    }

    public void SimulateNextRound()
    {
        if (sim == null) return;
        if (sim.IsFinished) return;

        var (_, line) = sim.SimulateRound(planA, planB);
        logText.text += line + "\n";
        RenderScore();
    }

    public void SimulateFullMatch()
    {
        if (sim == null) return;

        while (!sim.IsFinished)
            SimulateNextRound();

        logText.text += $"MATCH END: {WinnerName()} ({sim.ScoreA}:{sim.ScoreB})\n";
    }

    public void ResetMatch()
    {
        sim = null;
        teamA = null;
        teamB = null;
        teamAText.text = "";
        teamBText.text = "";
        scoreText.text = "";
        logText.text = "";
    }

    private string WinnerName() => sim.ScoreA > sim.ScoreB ? teamA.Name : teamB.Name;

    private void RenderTeams()
    {
        teamAText.text = TeamToString(teamA);
        teamBText.text = TeamToString(teamB);
    }

    private void RenderScore()
    {
        scoreText.text =
    $"R{sim?.RoundNumber ?? 0:00}  {teamA?.Name ?? "A"} {sim?.ScoreA ?? 0}:{sim?.ScoreB ?? 0} {teamB?.Name ?? "B"}   " +
    $"Credits A/B: {sim?.CreditsA ?? 0}/{sim?.CreditsB ?? 0}";

    }

    private string TeamToString(TeamModel t)
    {
        var sb = new StringBuilder();
        sb.AppendLine(t.Name);

        foreach (var p in t.Players)
        {
            sb.AppendLine($"{p.Role,-8} {p.Name} | Aim {p.Aim} Util {p.Utility} Sense {p.GameSense} Comms {p.Comms}");
        }

        return sb.ToString();
    }
}