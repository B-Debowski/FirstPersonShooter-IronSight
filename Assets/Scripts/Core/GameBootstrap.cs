using UnityEngine;

namespace IronSight.Core
{
    /// <summary>
    /// Ensures IronSight initializes automatically in any scene on play/launch
    /// without requiring manual GameObject wiring.
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InitializeGame()
        {
            GameManager.EnsureInstance();
        }
    }
}
