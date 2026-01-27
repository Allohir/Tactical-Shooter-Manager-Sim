using UnityEngine;

[CreateAssetMenu(menuName = "Match/Team Roster")]
public class TeamRosterSO : ScriptableObject
{
    public string teamName = "Team";
    public PlayerProfileSO[] players = new PlayerProfileSO[5];
}