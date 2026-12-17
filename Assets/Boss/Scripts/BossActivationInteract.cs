using UnityEngine;
using UnityEngine.InputSystem;

public class BossActivationInteract : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private BossFightIntegration bossFight;

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 3f;

    private bool activated;

    private void Update()
    {
        if (activated || player == null || bossFight == null)
            return;

        // Player must be close enough to the sword.
        if (Vector3.Distance(player.position, transform.position)
            > interactDistance)
            return;

        // Press E to start the boss encounter.
        if (Keyboard.current == null ||
            !Keyboard.current.eKey.wasPressedThisFrame)
            return;

        activated = true;
        bossFight.BeginBossFight();
    }
}
