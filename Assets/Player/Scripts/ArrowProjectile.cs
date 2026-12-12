using UnityEngine;

public class ArrowProjectile : MonoBehaviour
{
    [SerializeField, Min(1f)] private float minimumSpeed = 8f;
    [SerializeField, Min(1f)] private float maximumSpeed = 40f;
    [SerializeField, Min(0.1f)] private float lifetime = 4f;

    private float damage;
    private BowView shooter;
    private Vector3 velocity;
    private Vector3 visualOffset;

    public void Launch(float shotDamage, BowView view, float charge = 1f)
    {
        damage = shotDamage;
        shooter = view;
        velocity = transform.forward * Mathf.Lerp(minimumSpeed, maximumSpeed, charge);

        // The model starts at the bow and joins the center line of the reticle.
        visualOffset = view.ArrowStart - transform.position;
        transform.position += visualOffset;
        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        // Gravity makes a lightly charged shot fall short of a full draw.
        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        Vector3 step = velocity * dt + 0.5f * Physics.gravity * dt * dt;
        velocity += Physics.gravity * dt;
        transform.forward = velocity;
        Vector3 origin = transform.position - visualOffset;

        // Check the entire frame's travel so thin walls still stop the arrow.
        if (!Physics.Raycast(origin, step, out RaycastHit hit,
            step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            visualOffset = Vector3.MoveTowards(visualOffset, Vector3.zero, step.magnitude * 0.15f);
            transform.position = origin + step + visualOffset;
            return;
        }

        Health target = hit.collider.GetComponentInParent<Health>();
        if (CanDamage(target))
        {
            target.TakeDamage(damage);
            if (shooter != null)
                shooter.ShowHit();
        }

        // Leave the arrow visible briefly, moving with whatever it hit.
        transform.position = hit.point + transform.forward * 0.05f;
        transform.SetParent(hit.transform, true);
        enabled = false;
    }

    private static bool CanDamage(Health target)
    {
        // The team also uses Health for the player and friendly objectives.
        return target != null && !target.IsDead && !target.CompareTag("Player") &&
            !target.TryGetComponent<CapturePoint>(out _) &&
            !target.TryGetComponent<DummyObjectiveDeath>(out _);
    }
}
