using System;

// What every boss has in common, so game flow and UI can treat any boss the same way.
public interface IBoss
{
    Health Health { get; }
    bool IsDead { get; }
    bool FightStarted { get; }
    int Phase { get; }

    event Action OnBossDefeated;
    event Action<int> OnPhaseChanged;

    void StartFight();
}
