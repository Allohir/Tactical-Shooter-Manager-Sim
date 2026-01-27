using UnityEngine;

public class PlayerRuntime
{
    public PlayerProfileSO profile;
    public int credits;
    public BuyTier buyTier;
    public float powerMul; // из экономики

    public PlayerRuntime(PlayerProfileSO p, int startCredits)
    {
        profile = p;
        credits = startCredits;
        buyTier = BuyTier.Eco;
        powerMul = 0.80f;
    }
}

public class TeamRuntime
{
    public string teamName;
    public PlayerRuntime[] players = new PlayerRuntime[5];
    public int lossStreak;


    public TeamRuntime(TeamRosterSO roster, int startCredits)
    {
        lossStreak = 0;
        teamName = roster.teamName;

        for (int i = 0; i < 5; i++)
        {
            var prof = roster.players[i];
            if (prof == null)
            {
                Debug.LogError($"Roster '{roster.teamName}' has null player at index {i}");
                prof = ScriptableObject.CreateInstance<PlayerProfileSO>(); // заглушка
                prof.playerName = $"P{i}";
            }

            players[i] = new PlayerRuntime(prof, startCredits);
        }
    }
}