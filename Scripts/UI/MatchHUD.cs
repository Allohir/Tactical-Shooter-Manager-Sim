using TMPro;
using UnityEngine;

public class MatchHUD : MonoBehaviour
{
    [SerializeField] private TMP_Text teamABuyText;
    [SerializeField] private TMP_Text teamBBuyText;

    public void SetBuyInfo(string teamAName, TeamBuyReport a, string teamBName, TeamBuyReport b)
    {
        if (teamABuyText != null)
            teamABuyText.text = Format(teamAName, a);

        if (teamBBuyText != null)
            teamBBuyText.text = Format(teamBName, b);
    }

    private string Format(string name, TeamBuyReport r)
    {
        // Пример: "A | CALL: FULL | Avg: 4100→200 | Plan: 4/5"
        return $"{name} | CALL: {r.call.ToString().ToUpper()} | Avg: {Mathf.RoundToInt(r.avgCreditsBefore)}→{Mathf.RoundToInt(r.avgCreditsAfter)} | Plan: {r.didFollowPlan}/5";
    }
}