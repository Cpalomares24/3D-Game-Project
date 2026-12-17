using UnityEngine;

// Only used in the WhelpTest scene: starts the spawner as soon as you press Play.
public class WhelpTestStarter : MonoBehaviour
{
    private void Start()
    {
        FindAnyObjectByType<WaveSpawner>().StartWaves();
    }
}
