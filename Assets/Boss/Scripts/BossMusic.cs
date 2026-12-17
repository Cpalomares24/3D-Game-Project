using UnityEngine;

// Plays the boss music while the fight is on: the intro once, then the loop until the boss dies.
// Goes on the boss, and works with any boss that implements IBoss.
public class BossMusic : MonoBehaviour
{
    [SerializeField] private AudioClip intro;
    [SerializeField] private AudioClip loop;
    [SerializeField, Range(0f, 1f)] private float volume = 0.35f;
    [SerializeField] private float fadeOutTime = 3f;

    private IBoss boss;
    private AudioSource introSource, loopSource;
    private bool started;

    private void Awake()
    {
        boss = GetComponent<IBoss>();
        introSource = AddSource(intro, false);
        loopSource = AddSource(loop, true);
    }

    private void Update()
    {
        if (!started && boss.FightStarted && !boss.IsDead)
            StartMusic();

        if (started && boss.IsDead && loopSource.volume > 0f)
        {
            float faded = Mathf.MoveTowards(loopSource.volume, 0f, volume / fadeOutTime * Time.deltaTime);
            introSource.volume = loopSource.volume = faded;
            if (faded <= 0f)
            {
                introSource.Stop();
                loopSource.Stop();
            }
        }
    }

    private void StartMusic()
    {
        started = true;
        // scheduled on the audio clock so there is no gap between the intro and the loop
        double begin = AudioSettings.dspTime + 0.1;
        introSource.PlayScheduled(begin);
        loopSource.PlayScheduled(begin + (double)intro.samples / intro.frequency);
    }

    private AudioSource AddSource(AudioClip clip, bool looping)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = clip;
        source.loop = looping;
        source.volume = volume;
        source.spatialBlend = 0f;   // same volume everywhere
        source.priority = 0;        // never cut off by sound effects
        return source;
    }
}
