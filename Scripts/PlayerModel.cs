using System;

[Serializable]
public class PlayerModel
{
    public string Name;
    public Role Role;

    // 0..100
    public int Aim;
    public int Utility;
    public int GameSense;
    public int Comms;
    public int Discipline;
    public int Clutch;

    // состояние
    public int Form;     // -10..+10
    public int Fatigue;  // 0..100
    public int Morale;   // 0..100
}