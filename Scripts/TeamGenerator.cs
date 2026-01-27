using System;
using System.Collections.Generic;
using UnityEngine;

public static class TeamGenerator
{
    private static readonly string[] FirstNames = { "Alex", "Niko", "Mira", "Vlad", "Ira", "Leo", "Dina", "Mark", "Sasha", "Luka" };
    private static readonly string[] NickParts = { "Fox", "Nova", "Ghost", "Pulse", "Rift", "Viper", "Kite", "Rook", "Echo", "Frost" };

    public static TeamModel CreateTeam(string teamName, int seed)
    {
        var rng = new System.Random(seed);
        var team = new TeamModel { Name = teamName };

        // базовый набор ролей 5v5
        var roles = new List<Role> { Role.Entry, Role.Support, Role.Control, Role.Anchor, Role.Flex };

        for (int i = 0; i < 5; i++)
        {
            var role = roles[i];
            team.Players.Add(CreatePlayer(rng, role));
        }

        return team;
    }

    private static PlayerModel CreatePlayer(System.Random rng, Role role)
    {
        int Stat(int baseValue, int spread) => Mathf.Clamp(baseValue + rng.Next(-spread, spread + 1), 0, 100);

        // роль влияет на приоритеты (грубо, но уже ощущается)
        int aimBase = role == Role.Entry ? 72 : role == Role.Anchor ? 62 : 66;
        int utilBase = role == Role.Control ? 74 : role == Role.Support ? 70 : 62;
        int senseBase = role == Role.Anchor ? 74 : role == Role.Flex ? 70 : 64;
        int commsBase = role == Role.Support ? 74 : 66;
        int discBase = role == Role.Anchor ? 74 : 66;
        int clutchBase = role == Role.Flex ? 72 : 64;

        return new PlayerModel
        {
            Name = $"{FirstNames[rng.Next(FirstNames.Length)]} \"{NickParts[rng.Next(NickParts.Length)]}\"",
            Role = role,

            Aim = Stat(aimBase, 10),
            Utility = Stat(utilBase, 10),
            GameSense = Stat(senseBase, 10),
            Comms = Stat(commsBase, 10),
            Discipline = Stat(discBase, 10),
            Clutch = Stat(clutchBase, 10),

            Form = rng.Next(-5, 6),
            Fatigue = rng.Next(0, 21),
            Morale = rng.Next(55, 86)
        };
    }
}