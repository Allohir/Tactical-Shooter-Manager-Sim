using System;
using System.Collections.Generic;

[Serializable]
public class TeamModel
{
    public string Name;
    public List<PlayerModel> Players = new();
}