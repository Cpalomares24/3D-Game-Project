using UnityEngine;

// Only used in the enemy test scenes: starts the spawner as soon as you press Play.
public class EnemyTestStarter : MonoBehaviour
{
    private void Start()
    {
        FindAnyObjectByType<WaveSpawner>().StartWaves();
    }
}
