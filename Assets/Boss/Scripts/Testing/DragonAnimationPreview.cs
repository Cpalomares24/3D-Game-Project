using UnityEngine;
using UnityEngine.InputSystem;

// Lets us flip through the dragon's animations in Play mode.
// Space = next animation, 1-9 = jump straight to one.
[RequireComponent(typeof(Animator))]
public class DragonAnimationPreview : MonoBehaviour
{
    [SerializeField] private string[] clips =
        { "Idle", "Walk", "Bite", "TailSwipe", "FireBreath", "Roar", "Fly", "Hit", "Death" };
    [Tooltip("Go to the next animation on its own after this many seconds. 0 = only on key press.")]
    [SerializeField] private float autoAdvance = 0f;

    private Animator animator;
    private int current;
    private float timer;
    private GUIStyle style;

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    private void Start()
    {
        Play(0);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame)
                Play(current + 1);

            for (int i = 0; i < clips.Length && i < 9; i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                    Play(i);
            }
        }

        if (autoAdvance > 0f)
        {
            timer += Time.deltaTime;
            if (timer >= autoAdvance)
                Play(current + 1);
        }
    }

    private void Play(int index)
    {
        current = (index + clips.Length) % clips.Length;
        timer = 0f;
        animator.CrossFadeInFixedTime(clips[current], 0.2f);
    }

    private void OnGUI()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 22 };
            style.normal.textColor = Color.white;
        }

        GUI.Label(new Rect(16, 12, 800, 32), $"{current + 1}. {clips[current]}", style);
        GUI.Label(new Rect(16, 42, 800, 32), "Space = next    1-9 = pick", style);
    }
}
