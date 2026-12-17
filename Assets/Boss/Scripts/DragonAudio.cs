using UnityEngine;

// Plays the Cinder Wyrm's sounds. It only listens to DragonController, it never changes the fight.
[RequireComponent(typeof(DragonController))]
public class DragonAudio : MonoBehaviour
{
    [Tooltip("How close you need to be to hear it at full volume.")]
    [SerializeField] private float fullVolumeRange = 14f;

    [Header("Voice")]
    [SerializeField] private SoundSet firstRoar;
    [SerializeField] private SoundSet roar;
    [SerializeField] private SoundSet death;

    [Header("Attacks")]
    [SerializeField] private SoundSet bite;
    [SerializeField] private SoundSet tailSwipe;
    [SerializeField] private SoundSet fireCharge;
    [SerializeField] private SoundSet fireBreath;
    [SerializeField] private SoundSet fireball;
    [SerializeField] private SoundSet fireballHit;
    [SerializeField] private SoundSet burningGround;
    [SerializeField] private float burningGroundTime = 4f;

    [Header("Body")]
    [SerializeField] private SoundSet wingFlap;
    [SerializeField] private SoundSet land;
    [Tooltip("The thud when it slumps over stunned or dead.")]
    [SerializeField] private SoundSet slump;

    private DragonController dragon;
    private Animator animator;
    private AudioSource charging, breathing;
    private bool hasRoared;
    private int lastFlap = -1;

    private void Awake()
    {
        dragon = GetComponent<DragonController>();
        animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable() => dragon.OnMoment += HandleMoment;

    private void OnDisable()
    {
        dragon.OnMoment -= HandleMoment;
        Stop(ref charging);
        Stop(ref breathing);
    }

    private void Update()
    {
        if (!dragon.IsFlying || animator == null)
        {
            lastFlap = -1;
            return;
        }

        // one flap each time the Fly animation goes around
        AnimatorStateInfo fly = animator.GetCurrentAnimatorStateInfo(0);
        if (!fly.IsName("Fly"))
            return;
        int flap = Mathf.FloorToInt(fly.normalizedTime);
        if (flap != lastFlap)
        {
            lastFlap = flap;
            Play(wingFlap);
        }
    }

    private void HandleMoment(DragonController.Moment moment, Vector3 position)
    {
        switch (moment)
        {
            case DragonController.Moment.Roar:
                Play(hasRoared ? roar : firstRoar);
                hasRoared = true;
                break;
            case DragonController.Moment.Bite: Play(bite); break;
            case DragonController.Moment.TailSwipe: Play(tailSwipe); break;
            case DragonController.Moment.FireCharge:
                charging = Play(fireCharge);
                break;
            case DragonController.Moment.FireStart:
                Stop(ref charging);
                Stop(ref breathing);
                breathing = GameAudio.Loop(fireBreath, transform.position, fullVolumeRange, transform);
                break;
            case DragonController.Moment.FireStop: Stop(ref breathing); break;
            case DragonController.Moment.Fireball: Play(fireball); break;
            case DragonController.Moment.FireballHit:
                GameAudio.Play(fireballHit, position, fullVolumeRange);
                AudioSource burning = GameAudio.Loop(burningGround, position, fullVolumeRange * 0.3f);
                if (burning != null)
                    Destroy(burning.gameObject, burningGroundTime);
                break;
            case DragonController.Moment.Land: Play(land); break;
            case DragonController.Moment.Stunned:
                Stop(ref charging);
                Play(roar);
                Play(slump);
                break;
            case DragonController.Moment.Death:
                Stop(ref charging);
                Play(death);
                Play(slump);
                break;
        }
    }

    private AudioSource Play(SoundSet sound) => GameAudio.Play(sound, transform.position, fullVolumeRange, transform);

    private static void Stop(ref AudioSource source)
    {
        if (source != null)
            Destroy(source.gameObject);
        source = null;
    }
}
