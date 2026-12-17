using UnityEngine;

// Plays the Sentinel's sounds. It only listens to BossController, it never changes the fight.
[RequireComponent(typeof(BossController))]
public class SentinelAudio : MonoBehaviour
{
    [Tooltip("How close you need to be to hear it at full volume.")]
    [SerializeField] private float fullVolumeRange = 9f;

    [SerializeField] private SoundSet awaken;
    [SerializeField] private SoundSet slam;
    [SerializeField] private SoundSet chargeWindup;
    [SerializeField] private SoundSet charge;
    [SerializeField] private SoundSet shoot;
    [SerializeField] private SoundSet phaseChange;
    [SerializeField] private SoundSet destroyed;

    private BossController boss;

    private void Awake() => boss = GetComponent<BossController>();

    private void OnEnable()
    {
        boss.OnMoment += HandleMoment;
        boss.OnPhaseChanged += HandlePhase;
        boss.OnBossDefeated += HandleDefeated;
    }

    private void OnDisable()
    {
        boss.OnMoment -= HandleMoment;
        boss.OnPhaseChanged -= HandlePhase;
        boss.OnBossDefeated -= HandleDefeated;
    }

    private void HandleMoment(BossController.Moment moment)
    {
        switch (moment)
        {
            case BossController.Moment.Awaken: Play(awaken); break;
            case BossController.Moment.SlamHit: Play(slam); break;
            case BossController.Moment.ChargeWindup: Play(chargeWindup); break;
            case BossController.Moment.Charge: Play(charge); break;
            case BossController.Moment.Shoot: Play(shoot); break;
        }
    }

    private void HandlePhase(int phase) => Play(phaseChange);
    private void HandleDefeated() => Play(destroyed);
    private void Play(SoundSet sound) => GameAudio.Play(sound, transform.position, fullVolumeRange, transform);
}
