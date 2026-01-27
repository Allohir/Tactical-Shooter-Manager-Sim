using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MatchResultController : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text detailsText;

    private void Start()
    {
        var gs = GameStateManager.I;
        var m = gs != null ? gs.lastMatch : null;

        if (m == null)
        {
            if (titleText) titleText.text = "Match Result";
            if (scoreText) scoreText.text = "No data";
            if (detailsText) detailsText.text = "Start a match from MatchSetup.";
            return;
        }

        string winnerName = (m.winnerTeamId == 0) ? m.teamAName : m.teamBName;

        if (titleText) titleText.text = $"Winner: {winnerName}";
        if (scoreText) scoreText.text = $"{m.teamAName} {m.scoreA} : {m.scoreB} {m.teamBName}";

        if (detailsText)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Map: {m.mapId}");
            sb.AppendLine($"Rounds: {m.roundsPlayed}");
            sb.AppendLine();
            sb.AppendLine("Win reasons:");

            if (m.reasons != null && m.reasons.Count > 0)
            {
                for (int i = 0; i < m.reasons.Count; i++)
                    sb.AppendLine($"- {m.reasons[i].reason}: {m.reasons[i].count}");
            }
            else
            {
                sb.AppendLine("- (none)");
            }

            detailsText.text = sb.ToString();
        }
    }

    public void Rematch()
    {
        // использует тот же сетап из GameStateManager
        SceneManager.LoadScene(SceneRoutes.MatchView);
    }

    public void BackToSetup()
    {
        SceneManager.LoadScene(SceneRoutes.MatchSetup);
    }
}