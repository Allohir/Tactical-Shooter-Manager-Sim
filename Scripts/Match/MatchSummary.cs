using System;
using System.Collections.Generic;

[Serializable]
public class ReasonCount
{
    public string reason;
    public int count;
}

[Serializable]
public class MatchSummary
{
    public string mapId;

    public string teamAName;
    public string teamBName;

    public int scoreA;
    public int scoreB;

    public int winnerTeamId; // 0=A, 1=B
    public int roundsPlayed;

    public List<ReasonCount> reasons = new List<ReasonCount>();
}