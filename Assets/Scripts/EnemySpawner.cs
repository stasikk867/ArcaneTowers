
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [Header("Enemy Settings")]
    public GameObject enemyPrefab;
    public Transform spawnPoint;

    [Header("Spawn Settings")]
    public float spawnInterval = 5f;
    public int maxEnemies = 5;

    private float nextSpawnTime;
    private int spawnedEnemies = 0;

    private void Update()
    {
        if (spawnedEnemies >= maxEnemies)
            return;

        if (Time.time >= nextSpawnTime)
        {
            SpawnEnemy();
            nextSpawnTime = Time.time + spawnInterval;
        }
    }

    private void SpawnEnemy()
    {
        if (enemyPrefab == null || spawnPoint == null)
        {
            Debug.LogWarning(
                "EnemySpawner: не всі поля підключені!"
            );
            return;
        }

        Instantiate(
            enemyPrefab,
            spawnPoint.position,
            spawnPoint.rotation
        );

        spawnedEnemies++;

        Debug.Log(
            "Створено ворожого воїна: " +
            spawnedEnemies + " / " + maxEnemies
        );
    }
}
