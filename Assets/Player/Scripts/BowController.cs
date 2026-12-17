using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Mount this equipment prefab under the player's first-person camera.
[RequireComponent(typeof(BowView))]
public class BowController : MonoBehaviour
{
    [SerializeField] private ArrowProjectile arrowPrefab;
    [SerializeField, Min(0f)] private float minimumDamage = 15f;
    [SerializeField, Min(0f)] private float maximumDamage = 40f;
    [SerializeField, Min(0.01f)] private float chargeTime = 1f;
    [SerializeField, Min(0f)] private float cooldown = 0.4f;
    [SerializeField, Range(0f, 30f)] private float zoomDegrees = 15f;
    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip drawSound;
    [SerializeField] private AudioClip[] releaseSounds;

    private Camera playerCamera;
    private PlayerLook look;
    private BowView view;
    private PlayerUpgradeReceiver upgradeReceiver; // (Evan insert)
    private float normalFov;
    private float drawStarted;
    private float nextShot;
    private bool drawing;
    private float? bufferedCharge;
    private float AdjustedChargeTime
    {
        get
        {
            PlayerUpgradeReceiver upgrades = GetUpgradeReceiver();

            float multiplier = upgrades != null
                ? upgrades.FireRateMultiplier
                : 1f;

            return chargeTime / Mathf.Max(1f, multiplier);
        }
    }

    // Faster fire-rate upgrades also make the bow draw faster.
    public float Charge => drawing
        ? Mathf.Clamp01((Time.time - drawStarted) / AdjustedChargeTime)
        : 0f;


    private void Awake()
    {
        playerCamera = GetComponentInParent<Camera>();
        look = GetComponentInParent<PlayerLook>();
        view = GetComponent<BowView>();
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
    }

    private void OnEnable()
    {
        if (playerCamera == null || look == null || arrowPrefab == null)
        {
            Debug.LogWarning("The longbow needs a player camera, PlayerLook and an arrow prefab.", this);
            enabled = false;
            return;
        }

        normalFov = playerCamera.fieldOfView;
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (!look.HasControl || mouse == null || Time.timeScale == 0f)
        {
            ResetBow();
            return;
        }

        float zoom = mouse.rightButton.isPressed ? zoomDegrees : 0f;
        playerCamera.fieldOfView = Mathf.MoveTowards(playerCamera.fieldOfView,
            Mathf.Max(1f, normalFov - zoom), 100f * Time.deltaTime);

        // Allow the next draw during recovery, with room for one follow-up.
        if (mouse.leftButton.wasPressedThisFrame && !drawing && !bufferedCharge.HasValue)
        {
            drawStarted = Time.time;
            drawing = true;
            PlaySound(drawSound);
        }

        if (drawing && mouse.leftButton.wasReleasedThisFrame)
        {
            // Waiting for the cooldown must not add power to a quick tap.
            bufferedCharge = Charge;
            drawing = false;
        }

        if (bufferedCharge.HasValue && Time.time >= nextShot)
        {
            Shoot(bufferedCharge.Value);
            bufferedCharge = null;

            // A new press may already be held when the queued shot goes out.
            if (mouse.leftButton.isPressed)
            {
                drawStarted = Time.time;
                drawing = true;
            }
        }

        view.ShowDraw(drawing, Charge, drawing || Time.time >= nextShot);
    }

    // (Evan insert) Finds the upgrade receiver on player object.
    // The receiver may not exist when the bow first starts,
    // so it is searched for when the bow fires. (shouldn't affect gameplay in real time_
    private PlayerUpgradeReceiver GetUpgradeReceiver()
    {
        if (upgradeReceiver == null)
        {
            upgradeReceiver =
                GetComponentInParent<PlayerUpgradeReceiver>();
        }

        return upgradeReceiver;
    }
    private void Shoot(float charge)
    {
        Transform aim = playerCamera.transform;
        float damage = Mathf.Lerp(minimumDamage, maximumDamage, charge);
        ArrowProjectile arrow = Instantiate(arrowPrefab, aim.position, aim.rotation);
        arrow.Launch(damage, view, charge);
        PlayRandomSound(releaseSounds);

        // (Evan insert) 
        // Begin with the normal bow cooldown.
        float adjustedCooldown = cooldown;

        // Check whether the player has earned a fire-rate upgrade.
        PlayerUpgradeReceiver upgrades =
            GetUpgradeReceiver();

        if (upgrades != null)
        {
            // Fire-rate upgrade with lower cooldown.
            adjustedCooldown =
                upgrades.GetAdjustedFireCooldown(cooldown);
        }

        nextShot = Time.time + adjustedCooldown;
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    private void PlayRandomSound(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0)
        {
            return;
        }

        int randomIndex = UnityEngine.Random.Range(0, clips.Length);
        PlaySound(clips[randomIndex]);
    }

    private void ResetBow()
    {
        drawing = false;
        bufferedCharge = null;
        if (playerCamera != null && normalFov > 0f)
            playerCamera.fieldOfView = normalFov;
        if (view != null)
            view.ShowDraw(false, 0f, Time.time >= nextShot);
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            ResetBow();
    }

    private void OnDisable()
    {
        ResetBow();
    }
}
