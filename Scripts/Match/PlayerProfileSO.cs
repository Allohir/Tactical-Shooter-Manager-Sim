using UnityEngine;

[CreateAssetMenu(menuName = "Match/Player Profile")]
public class PlayerProfileSO : ScriptableObject
{
    public string playerName = "Player";

    [Range(0, 100)] public int aim = 50;
    [Range(0, 100)] public int reaction = 50;
    [Range(0, 100)] public int gameSense = 50;
    [Range(0, 100)] public int teamwork = 50;
    [Range(0, 100)] public int clutch = 50;
}