#if UNITY_WEBGL && DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using UnityEngine;

public sealed partial class EmberArena
{
    [Serializable]
    private sealed class BrowserStatus
    {
        public string phase;
        public int wave;
        public int group;
        public int health;
        public int enemies;
        public int defeated;
        public float fightSeconds;
        public float elapsedSeconds;
        public float x;
        public float y;
        public float dangerX;
        public float dangerY;
        public float dangerRadius;
    }

    [DllImport("__Internal")]
    private static extern void EmberPlaytestStatus(string json);

    private float nextReport;

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextReport)
            return;
        nextReport = Time.unscaledTime + 0.1f;

        var status = new BrowserStatus
        {
            phase = phase.ToString(), wave = wave + 1, group = nextPack,
            health = health, enemies = enemies.Count, defeated = defeatedEnemies,
            fightSeconds = activeFightSeconds, elapsedSeconds = fightSeconds, x = player.x, y = player.y
        };
        float nearest = float.PositiveInfinity;
        foreach (Enemy enemy in enemies)
        {
            if (enemy.Windup <= 0 || (enemy.Kind != EnemyKind.Stalker && enemy.Kind != EnemyKind.Runner))
                continue;
            float radius = MeleeRadius(enemy);
            float distance = (player - enemy.Position).sqrMagnitude;
            if (distance <= radius * radius && distance < nearest)
            {
                nearest = distance;
                status.dangerX = enemy.Position.x;
                status.dangerY = enemy.Position.y;
                status.dangerRadius = radius;
            }
        }
        EmberPlaytestStatus(JsonUtility.ToJson(status));
    }
}
#endif
