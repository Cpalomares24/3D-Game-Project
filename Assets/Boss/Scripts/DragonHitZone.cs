using UnityEngine;

// One hittable part of the dragon (head, throat, a wing, armor...).
//
// Arrows damage the closest Health above whatever collider they hit, so each zone
// has its own Health. When it takes damage we heal it straight back and pass the
// damage on to the dragon, which decides how much it really counts for.
// That way the bow code doesn't need to know anything about weak spots.
[RequireComponent(typeof(Health))]
public class DragonHitZone : MonoBehaviour
{
    public enum Part { Armor, Head, Throat, Chest, LeftWing, RightWing }

    [SerializeField] private Part part = Part.Armor;
    [SerializeField] private DragonController dragon;

    private Health zoneHealth;
    private float lastHealth;

    public Part ZonePart => part;

    private void Awake()
    {
        zoneHealth = GetComponent<Health>();
        if (dragon == null)
            dragon = GetComponentInParent<DragonController>();
    }

    private void OnEnable()
    {
        zoneHealth.OnHealthChanged += HandleHealthChanged;
    }

    private void OnDisable()
    {
        zoneHealth.OnHealthChanged -= HandleHealthChanged;
    }

    private void Start()
    {
        lastHealth = zoneHealth.CurrentHealth;
    }

    private void HandleHealthChanged(float current, float max)
    {
        float lost = lastHealth - current;
        lastHealth = current;
        if (lost <= 0f)
            return;   // this was our own heal below

        // top the zone back up so it can never "die" on its own
        zoneHealth.Heal(lost);

        if (dragon != null)
            dragon.TakeHit(part, lost);
    }
}
